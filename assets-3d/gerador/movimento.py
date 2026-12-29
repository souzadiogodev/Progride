"""Base dos exercícios: ritmo, postura, mãos, pernas, câmeras e medidas de conferência."""
import math
from dataclasses import dataclass

import numpy as np
from mathutils import Matrix, Quaternion, Vector

from pele import Pele

LADOS = (("L", 1), ("R", -1))
PUNHO_ATE_BARRA = 0.078
ESPESSURA_PALMA = 0.016
# Volta do polegar na barra: (deslocamento para o lado do indicador, ângulo, folga)
VOLTA_POLEGAR = ((0.050, -48, 1.25), (0.046, 2, 1.1), (0.034, 77, 1.0))
AJUSTES_DO_OMBRO = 4
AFUNDAR = 0.008  # quanto o corpo entra no estofado

MEIO_SENSOR = 18  # milímetros
FORA_DO_QUADRO = ("Placas", "Cabo", "Pilha", "Alavanca", "Carrinho", "Apoio")  # o tamanho da máquina não conta

COLUNA = ("spine05", "spine04", "spine03", "spine02", "spine01")
PESCOCO = ("neck01", "neck02", "neck03", "head")
GLUTEOS, COSTAS, CABECA = (0.78, 1.0), (1.25, 1.42), (1.56, 1.80)  # alturas em pé

CIMA, FRENTE, TRAS = Vector((0, 0, 1)), Vector((0, -1, 0)), Vector((0, 1, 0))


@dataclass(frozen=True)
class Ritmo:
    """Segundos de cada trecho. A fase vai de 0 (início) a 1 (fim da ida) e volta."""
    ida: float
    pausa: float
    volta: float
    espera: float

    def duracao(self):
        return self.ida + self.pausa + self.volta + self.espera

    def fase(self, segundo):
        if segundo < self.ida:
            return (1 - math.cos(math.pi * segundo / self.ida)) / 2
        segundo -= self.ida + self.pausa
        if segundo < 0:
            return 1.0
        if segundo < self.volta:
            return (1 + math.cos(math.pi * segundo / self.volta)) / 2
        return 0.0


def girar_x(graus):
    return Quaternion((1, 0, 0), math.radians(graus))


def girar_y(graus):
    return Quaternion((0, 1, 0), math.radians(graus))


def girar_z(graus):
    return Quaternion((0, 0, 1), math.radians(graus))


def misturar(a, b, fase):
    return a + (b - a) * fase


def no_plano(graus):
    """Direção no plano YZ: 0 = para baixo, 90 = para a frente, 180 = para cima."""
    a = math.radians(graus)
    return Vector((0, -math.sin(a), -math.cos(a)))


class Movimento:
    """A subclasse define `montar(**opcoes)` e `posicionar(fase)`, que devolve o erro das mãos."""

    azimute, elevacao = -120, 10
    azimute_frente = -90
    margem = 1.10  # folga em volta da figura; as máquinas pedem mais
    foco_mao = None

    def __init__(self, malha, pose, ritmo, **opcoes):
        self.pose, self.ritmo = pose, ritmo
        self.pele = Pele(malha, pose)
        self.moveis, self.fixos = [], []
        self.menor_folga = None
        self.pontos_da_cena = []
        self.maior_giro, self.giros = (0.0, "", 0), None
        pose.calcular()
        self.montar(**opcoes)
        pose.pegadas.clear()  # as buscas da montagem passam por poses que não entram na animação

    def montar(self):
        """Monta a postura e os equipamentos."""

    def objetos(self):
        return self.moveis + self.fixos

    def quadro(self, numero, segundo):
        fase = self.ritmo.fase(segundo)
        erro = self.posicionar(fase)
        for objeto in self.moveis:
            for canal in ("location", "rotation_quaternion", "scale"):
                objeto.keyframe_insert(canal, frame=numero)
        self.pose.gravar(numero)
        self._medir_giro(numero)
        if fase in (0.0, 1.0):
            self._guardar_pontos()
            folga = "" if self.menor_folga is None else f", menor folga {self.menor_folga * 100:.1f} cm"
            print(f"MEDIDA fase {fase:.0f}: cotovelo {self.cotovelo('L'):.0f}/{self.cotovelo('R'):.0f}°, "
                  f"joelho {self.joelho('L'):.0f}/{self.joelho('R'):.0f}°{folga}")
        return erro

    # --- postura

    def inclinar(self, graus, bacia=1.0, pescoco=0.5):
        """Tronco reto inclinado: positivo para trás, negativo para a frente."""
        p = self.pose
        p.rotacoes["root"] = girar_x(-graus * bacia)
        for i, osso in enumerate(COLUNA):
            p.rotacoes[osso] = girar_x(-graus * misturar(bacia, 1.0, min(1, (i + 1) / 3)))
        for i, osso in enumerate(PESCOCO):
            p.rotacoes[osso] = girar_x(-graus * misturar(1.0, pescoco, (i + 1) / len(PESCOCO)))
        p.calcular()

    def soltar_bracos(self, *lados):
        """Esquece a mão anterior: sem isso o ombro usaria a pose do quadro passado."""
        for lado in lados or ("L", "R"):
            for osso in ("shoulder01", "upperarm01"):
                self.pose.rotacoes.pop(f"{osso}.{lado}", None)
        self.pose.calcular()

    def em_pe(self, canela, coxa, x=0.15, abertura=10, polo=(0.2, -1, 0)):
        """Pés no chão; canela inclinada para a frente e coxa para trás, em graus."""
        i = self.pose.inicio0
        perna = (i["foot.L"] - i["lowerleg01.L"]).length
        femur = (i["lowerleg01.L"] - i["upperleg01.L"]).length
        c, q = math.radians(canela), math.radians(coxa)
        self.quadril_em(self.tornozelo0().y - perna * math.sin(c) + femur * math.sin(q),
                        self.tornozelo0().z + perna * math.cos(c) + femur * math.cos(q))
        self.pes(x, self.tornozelo0().y, abertura=abertura, polo=polo)

    def eixos_do_tronco(self):
        """(em direção à cabeça, para a frente do peito)."""
        giro = self.pose.rotacao("spine02")
        return giro @ CIMA, giro @ FRENTE

    def escapulas(self, sobe=0.0, fecha=0.0):
        for lado, sinal in LADOS:
            for osso in ("shoulder01", "upperarm01"):
                self.pose.rotacoes.pop(f"{osso}.{lado}", None)  # senão o ombro usa a pose anterior
            self.pose.rotacoes[f"clavicle.{lado}"] = (
                self.pose.rotacoes.get("spine01", Quaternion()) @ girar_y(-sobe * sinal) @ girar_z(fecha * sinal))
        self.pose.calcular()

    def quadril_em(self, y, z):
        """Leva o ponto médio das articulações do quadril a (y, z)."""
        p = self.pose
        meio = (p.inicio("upperleg01.L") + p.inicio("upperleg01.R")) / 2
        p.deslocamento += Vector((0, y - meio.y, z - meio.z))
        p.calcular()

    def quadril(self, lado="L"):
        return self.pose.inicio(f"upperleg01.{lado}")

    def ombro(self, lado="L"):
        return self.pose.inicio(f"upperarm01.{lado}")

    def tornozelo0(self):
        return self.pose.inicio0["foot.L"]

    def pes(self, x, y, z=None, abertura=8, polo=(0.2, -1, 0), giro=0):
        """Dois pés simétricos. `giro` em graus: positivo levanta o calcanhar."""
        z = self.tornozelo0().z if z is None else z
        for lado, sinal in LADOS:
            self.pose.perna(lado, Vector((sinal * x, y, z)), Vector((sinal * polo[0], polo[1], polo[2])),
                            girar_x(giro) @ girar_z(abertura * sinal))

    def pernas_por_direcao(self, coxa, canela, giro_pe):
        """Pernas dadas pela direção da coxa e da canela (vetores do lado esquerdo). Devolve os joelhos."""
        p, joelhos = self.pose, []
        for lado, sinal in LADOS:
            q0, j0, t0 = (p.inicio0[f"{n}.{lado}"] for n in ("upperleg01", "lowerleg01", "foot"))
            dc, dk = (Vector((v.x * sinal, v.y, v.z)).normalized() for v in (Vector(coxa), Vector(canela)))
            quadril = self.quadril(lado)
            joelho = quadril + dc * (j0 - q0).length
            tornozelo = joelho + dk * (t0 - j0).length
            polo = joelho - (quadril + tornozelo) / 2
            if polo.length < 0.01:
                polo = Vector((0, -1, 0.3))
            p.perna(lado, tornozelo, polo, girar_x(giro_pe))
            joelhos.append(joelho)
        return joelhos

    def sentar(self, altura, inclinacao=0, y=0.0, bacia=0.4, pescoco=0.4, x_pe=0.18, avanco_pe=0.40):
        """Senta num assento horizontal, com os pés no chão."""
        self.inclinar(inclinacao, bacia, pescoco)
        for _ in range(3):  # sentado, o glúteo muda de forma: mede, ajusta e mede de novo
            self.quadril_em(y, self.quadril().z)
            self.pes(x_pe, y - avanco_pe, polo=(0.1, -1, 1))
            self.pose.deslocamento.z += altura - AFUNDAR - self.apoio(GLUTEOS, CIMA)
            self.pose.calcular()
        self.pes(x_pe, y - avanco_pe, polo=(0.1, -1, 1))

    # --- superfície do corpo

    def trecho(self, de, ate, largura=0.14):
        """Pontos da pele que, em pé, ficam entre duas alturas."""
        r = self.pele.repouso
        return self.pele.posicoes()[(r[:, 2] > de) & (r[:, 2] < ate) & (abs(r[:, 0]) < largura)]

    def apoio(self, trecho, normal, largura=0.14):
        """Distância, ao longo da normal, do ponto do corpo que toca o estofado."""
        return float((self.trecho(*trecho, largura) @ list(normal)).min())

    def encosto(self, inicio, fim, largura=0.30, trecho=COSTAS):
        """Almofada que toca as costas. `inicio` e `fim`: metros do quadril em direção à cabeça."""
        import equipamentos as eq
        u = self.pose.rotacao("spine02") @ CIMA
        n = u.cross(Vector((1, 0, 0)))
        n = n if n.dot(self.pose.rotacao("spine02") @ FRENTE) > 0 else -n
        q = self.quadril()
        meio = Vector((0, q.y, q.z)) + u * (inicio + fim) / 2
        superficie = meio + n * (self.apoio(trecho, n) + AFUNDAR - meio.dot(n))
        self.costas = (superficie, u, n)
        return eq.almofada(superficie, u, n, largura, fim - inicio)

    def folga_da_barra(self, barra, raio, de, ate, largura=0.14):
        """Menor distância entre a superfície da barra (no eixo X) e um trecho do corpo."""
        pontos = self.trecho(de, ate, largura)
        folga = ((pontos[:, 1] - barra.y) ** 2 + (pontos[:, 2] - barra.z) ** 2).min() ** 0.5 - raio
        self.menor_folga = folga if self.menor_folga is None else min(self.menor_folga, folga)
        return folga

    # --- mãos

    def segurar(self, lado, sinal, contato, direcao, eixo, polo, raio):
        """Põe a mão na barra. `eixo` vai do indicador ao mínimo; `direcao`, do punho aos dedos."""
        p = self.pose
        palma = eixo.cross(direcao) * sinal
        punho = contato - direcao * PUNHO_ATE_BARRA - palma * (raio + ESPESSURA_PALMA)
        erro = p.braco(lado, punho, polo, p.rotacao_mao(lado, direcao, eixo))

        def fechar():
            p.fechar_dedos(lado, contato, eixo, raio)
            p.polegar(lado, [
                contato - eixo * x + (palma * math.cos(math.radians(a)) + direcao * math.sin(math.radians(a)))
                * (raio + 0.011) * folga for x, a, folga in VOLTA_POLEGAR])

        p.segurar(lado, fechar)
        return erro

    def segurar_eixo(self, lado, sinal, contato, eixo, polo, raio, alinhar=1.0):
        """Segura uma barra com o punho em linha com o antebraço (`alinhar` = 1) sem girar a pegada."""
        eixo = Vector(eixo).normalized()
        direcao = contato - self.ombro(lado)
        for _ in range(4):
            direcao = (direcao - eixo * direcao.dot(eixo)).normalized()
            palma = eixo.cross(direcao) * sinal
            punho = contato - direcao * PUNHO_ATE_BARRA - palma * (raio + ESPESSURA_PALMA)
            self.pose.braco(lado, punho, polo, self.pose.rotacao_mao(lado, direcao, eixo))
            antebraco = self.segmentos(lado)[1].normalized()
            direcao = direcao.lerp(antebraco, alinhar)
        direcao = (direcao - eixo * direcao.dot(eixo)).normalized()
        return self.segurar(lado, sinal, contato, direcao, eixo, polo, raio)

    def segurar_no_punho(self, lado, sinal, punho, direcao, palma, polo, raio):
        """Põe o punho num ponto e devolve (erro, contato, eixo) para o equipamento acompanhar a mão."""
        direcao, palma = Vector(direcao).normalized(), Vector(palma)
        palma = (palma - direcao * palma.dot(direcao)).normalized()
        eixo = direcao.cross(palma) * sinal
        contato = punho + direcao * PUNHO_ATE_BARRA + palma * (raio + ESPESSURA_PALMA)
        return self.segurar(lado, sinal, contato, direcao, eixo, polo, raio), contato, eixo

    def por_angulos(self, lado, sinal, braco, antebraco, eixo, raio):
        """Mão definida pela direção do braço e do antebraço. Devolve (erro, contato, eixo)."""
        a, b = self.comprimentos_braco()
        self.soltar_bracos(lado)
        braco, antebraco = Vector(braco).normalized(), Vector(antebraco).normalized()
        palma = Vector(eixo).cross(antebraco) * sinal
        for _ in range(AJUSTES_DO_OMBRO):  # o ombro sai do lugar quando o braço sobe
            ombro = self.ombro(lado)
            cotovelo = ombro + braco * a
            punho = cotovelo + antebraco * b
            resultado = self.segurar_no_punho(lado, sinal, punho, antebraco, palma, cotovelo - (ombro + punho) / 2, raio)
        return resultado

    def mao_aberta(self, lado, punho, direcao, eixo, polo):
        """Mão espalmada, sem segurar nada."""
        return self.pose.braco(lado, punho, polo, self.pose.rotacao_mao(lado, Vector(direcao), Vector(eixo)))

    def alcance(self, cotovelo):
        """Distância ombro–punho com o cotovelo nesse ângulo."""
        i = self.pose.inicio0
        a = (i["lowerarm01.L"] - i["upperarm01.L"]).length
        b = (i["wrist.L"] - i["lowerarm01.L"]).length
        return math.sqrt(a * a + b * b - 2 * a * b * math.cos(math.radians(cotovelo)))

    def comprimentos_braco(self):
        i = self.pose.inicio0
        return (i["lowerarm01.L"] - i["upperarm01.L"]).length, (i["wrist.L"] - i["lowerarm01.L"]).length

    @staticmethod
    def polo_do_cotovelo(sinal, abertura):
        """Cotovelo para baixo; a abertura vai de 0 (à frente) a 90 graus (para o lado)."""
        a = math.radians(abertura)
        return Vector((sinal * math.sin(a), -math.cos(a), -1))

    def abertura_mais_vertical(self, mover_mao):
        """Abertura do cotovelo que deixa o antebraço mais vertical. `mover_mao(abertura)` faz a pose."""
        def inclinacao(abertura):
            mover_mao(abertura)
            return self.segmentos()[1].xy.length
        return min(range(0, 91, 3), key=inclinacao)

    def buscar_extensao(self, mover, baixa, alta, angulo, lado="L"):
        """Maior valor em que o cotovelo ainda não passa do ângulo. `mover(valor)` faz a pose."""
        for _ in range(12):
            meio = (baixa + alta) / 2
            mover(meio)
            if self.cotovelo(lado) < angulo:
                baixa = meio
            else:
                alta = meio
        return baixa

    def maos_paradas(self, x, y, z, polo=(0.4, 0.6, 0), para_cima=False):
        """Mãos em pegadores no sentido Y, com as palmas para dentro.

        Com a mão para baixo o indicador fica na frente; com a mão para cima (`para_cima`), atrás.
        """
        erros = []
        for lado, sinal in LADOS:
            contato = Vector((sinal * x, y, z))
            erros.append(self.segurar_eixo(lado, sinal, contato, (0, -1 if para_cima else 1, 0),
                                           Vector((sinal * polo[0], polo[1], polo[2])), 0.015))
        return max(erros)

    @staticmethod
    def acompanhar(objeto, contato, eixo):
        """Prende um equipamento feito no eixo X à mão."""
        objeto.location = contato
        objeto.rotation_quaternion = Vector((1, 0, 0)).rotation_difference(eixo)

    # --- medidas

    def _medir_giro(self, numero):
        """Maior giro de um osso entre dois quadros: um salto aqui é tranco no vídeo."""
        giros = {n: self.pose.rotacao(n) for n in self.pose.repouso}
        if self.giros:
            graus = {n: math.degrees(self.giros[n].rotation_difference(q).angle) for n, q in giros.items()}
            graus = {n: min(g, 360 - g) for n, g in graus.items()}
            osso = max(graus, key=graus.get)
            self.maior_giro = max(self.maior_giro, (graus[osso], osso, numero))
        self.giros = giros

    def segmentos(self, lado="L"):
        ombro, cotovelo, punho = (self.pose.inicio(f"{n}.{lado}") for n in ("upperarm01", "lowerarm01", "wrist"))
        return cotovelo - ombro, punho - cotovelo

    def cotovelo(self, lado="L"):
        braco, antebraco = self.segmentos(lado)
        return 180 - math.degrees(braco.angle(antebraco))

    def joelho(self, lado="L"):
        q, j, t = (self.pose.inicio(f"{n}.{lado}") for n in ("upperleg01", "lowerleg01", "foot"))
        return 180 - math.degrees((j - q).angle(t - j))

    # --- câmeras

    def _guardar_pontos(self):
        """Corpo e carga no início e no fim: é o que a câmera precisa mostrar."""
        self.pontos_da_cena.append(self.pele.posicoes()[::7])
        for objeto in self.moveis:
            if not objeto.name.startswith(FORA_DO_QUADRO):
                matriz = Matrix.LocRotScale(objeto.location, objeto.rotation_quaternion, objeto.scale)
                self.pontos_da_cena.append(np.array([matriz @ Vector(c) for c in objeto.bound_box]))

    @staticmethod
    def _direcao(azimute, elevacao):
        a, e = math.radians(azimute), math.radians(elevacao)
        return Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))

    def _camera(self, azimute, elevacao, distancia, foco, lente=50):
        return tuple(foco + self._direcao(azimute, elevacao) * distancia), foco, lente

    def _enquadrar(self, azimute, elevacao, lente=50):
        """Menor distância em que tudo cabe na imagem quadrada, com uma margem."""
        para_tras = self._direcao(azimute, elevacao)
        direita = CIMA.cross(para_tras).normalized()
        acima = para_tras.cross(direita)
        pontos = np.concatenate(self.pontos_da_cena)
        x, y, z = (pontos @ list(v) for v in (direita, acima, para_tras))
        abertura = MEIO_SENSOR / lente / self.margem
        foco = Vector(((x.max() + x.min()) / 2, (y.max() + y.min()) / 2, (z.max() + z.min()) / 2))
        for _ in range(6):  # a perspectiva desloca o centro: ajusta e mede de novo
            dist = max((np.abs(x - foco.x) / abertura + z - foco.z).max(), (np.abs(y - foco.y) / abertura + z - foco.z).max())
            for eixo, valores in ((0, x), (1, y)):
                tela = (valores - foco[eixo]) / (dist - (z - foco.z))
                foco[eixo] += (tela.max() + tela.min()) / 2 * dist
        centro = direita * foco.x + acima * foco.y + para_tras * foco.z
        return self._camera(azimute, elevacao, float(dist), centro, lente)

    def cameras(self):
        mao = self.foco_mao or self.pose.inicio("wrist.L")
        return {
            "principal": self._enquadrar(self.azimute, self.elevacao),
            "frente": self._enquadrar(self.azimute_frente, 6),
            "lado": self._enquadrar(180, 4),
            "costas": self._enquadrar(70, 10),
            "pegada": self._camera(-62, 22, 1.3, mao, 45),
        }
