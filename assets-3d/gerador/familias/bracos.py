"""Isolados de braço e ombro, crossover e face pull."""
import math

from mathutils import Vector

import equipamentos as eq
from corda import Corda
from movimento import LADOS, Movimento, Ritmo, girar_z, misturar, no_plano


def neutro(graus):
    """Eixo da pegada com o polegar para cima, para um antebraço no plano YZ."""
    a = math.radians(graus)
    return Vector((0, math.cos(a), -math.sin(a)))


def para_o_lado(direcao, sinal, quanto):
    return Vector((sinal * quanto, direcao.y, direcao.z))


class EmPe(Movimento):
    """Em pé, joelhos soltos; só os braços se mexem."""
    inclinacao = 0

    def montar(self, **opcoes):
        self.inclinar(self.inclinacao, bacia=0.8)
        self.em_pe(5, 7)
        self.equipar(**opcoes)


class ElevacaoLateral(EmPe):
    azimute, elevacao = -112, 24
    inclinacao = -4

    def equipar(self):
        self.halteres = self.moveis = [eq.halter(0.048) for _ in LADOS]

    def posicionar(self, fase):
        self.escapulas(sobe=8 * fase)
        # O cotovelo fica um pouco dobrado e, em cima, mais alto que a mão.
        a, b = math.radians(misturar(17, 86, fase)), math.radians(misturar(4, 66, fase))
        frente = misturar(0.05, 0.12, fase)
        erros = []
        for (lado, sinal), halter in zip(LADOS, self.halteres):
            braco = (sinal * math.sin(a), -frente * 0.6, -math.cos(a))
            antebraco = (sinal * math.sin(b), -misturar(0.30, 0.42, fase), -math.cos(b))
            erro, contato, eixo = self.por_angulos(lado, sinal, braco, antebraco, (0, 1, 0), eq.RAIO_HALTER)
            self.acompanhar(halter, contato, eixo)
            erros.append(erro)
        return max(erros)


class Rosca(EmPe):
    """`pegada`: martelo (halteres) ou polia (barra reta, palma para cima)."""
    azimute = -125

    def equipar(self, pegada):
        self.martelo = pegada == "martelo"
        if self.martelo:
            self.halteres = self.moveis = [eq.halter(0.048) for _ in LADOS]
            self.angulos, self.fora = (8, 122), (0.20, 0.10)
        else:
            self.torre = eq.Torre(-0.95, 0.16)
            self.barra = eq.puxador_reto(0.27)
            self.moveis, self.fixos = [self.barra, *self.torre.moveis], [self.torre.estrutura]
            self.angulos, self.fora = (24, 128), (0.12, 0.06)
            self.azimute = -150
            self.azimute_frente = -125

    def posicionar(self, fase):
        self.soltar_bracos()
        g = misturar(*self.angulos, fase)
        braco = no_plano(misturar(4, 9, fase))
        resultados = []
        for lado, sinal in LADOS:
            eixo = neutro(g) if self.martelo else Vector((-sinal, 0, 0))
            resultados.append(self.por_angulos(lado, sinal, para_o_lado(braco, sinal, self.fora[0]),
                                               para_o_lado(no_plano(g), sinal, self.fora[1]), eixo, eq.RAIO_HALTER))
        if self.martelo:
            for halter, (_, contato, eixo) in zip(self.halteres, resultados):
                self.acompanhar(halter, contato, eixo)
        else:
            self.barra.location = (resultados[0][1] + resultados[1][1]) / 2
            self.torre.puxar(self.barra.location)
        return max(r[0] for r in resultados)


class TricepsPolia(EmPe):
    """Cotovelo colado ao corpo; só o antebraço desce."""
    inclinacao = -9
    azimute, azimute_frente = -150, -125

    def equipar(self, com_corda):
        self.torre = eq.Torre(-0.80, 2.05)
        self.fixos = [self.torre.estrutura]
        self.corda = Corda(self.torre) if com_corda else None
        if com_corda:
            self.moveis = self.corda.moveis
        else:
            self.barra = eq.puxador_reto(0.24)
            self.moveis = [self.barra, *self.torre.moveis]

    def posicionar(self, fase):
        self.soltar_bracos()
        g = misturar(112, 17, fase)
        braco = no_plano(10)
        dentro = misturar(-0.36, 0.04, fase) if self.corda else -0.12
        resultados = []
        for lado, sinal in LADOS:
            eixo = neutro(g) if self.corda else Vector((sinal, 0, 0))
            resultados.append(self.por_angulos(lado, sinal, para_o_lado(braco, sinal, 0.10),
                                               para_o_lado(no_plano(g), sinal, dentro), eixo, eq.RAIO_BARRA))
        if self.corda:
            self.corda.mover([r[1] for r in resultados], [r[2] for r in resultados])
        else:
            self.barra.location = (resultados[0][1] + resultados[1][1]) / 2
            self.torre.puxar(self.barra.location)
        return max(r[0] for r in resultados)


class TricepsFrances(Movimento):
    """Sentado, braços para cima; o halter desce atrás da cabeça."""
    azimute = -150

    def montar(self):
        self.sentar(0.46, 2, x_pe=0.22)
        q = self.quadril()
        self.fixos = [eq.almofada((0, q.y - 0.05, 0.46), (0, 1, 0), (0, 0, 1), 0.30, 0.60),
                      eq.viga((0, q.y - 0.25, 0.36), (0, q.y + 0.15, 0.36))]
        for y in (q.y - 0.25, q.y + 0.15):
            self.fixos += [eq.viga((0, y, 0.03), (0, y, 0.36)), eq.viga((-0.2, y, 0.02), (0.2, y, 0.02), 0.04, 0.07)]
        self.halteres = self.moveis = [eq.halter(0.045) for _ in LADOS]

    def posicionar(self, fase):
        self.escapulas(sobe=16)
        braco, g = no_plano(172), misturar(292, 188, fase)
        erros = []
        for (lado, sinal), halter in zip(LADOS, self.halteres):
            erro, contato, eixo = self.por_angulos(lado, sinal, para_o_lado(braco, sinal, 0.10),
                                                   para_o_lado(no_plano(g), sinal, -0.04), neutro(g), eq.RAIO_HALTER)
            self.acompanhar(halter, contato, eixo)
            erros.append(erro)
        return max(erros)


DOBRA_DO_ABRACO = 28  # graus de flexão do cotovelo, iguais do começo ao fim


def abraco(sinal, abertura, altura_braco, altura_antebraco):
    """Direções do braço e do antebraço com o cotovelo travado, apontado para fora e para trás."""
    def direcao(lateral, altura):
        a, h = math.radians(lateral), math.radians(altura)
        return Vector((sinal * math.sin(a) * math.cos(h), -math.cos(a) * math.cos(h), math.sin(h)))
    return direcao(abertura, altura_braco), direcao(abertura - DOBRA_DO_ABRACO, altura_antebraco)


class Crossover(EmPe):
    """Abraço com o cotovelo travado em leve flexão."""
    inclinacao = -12
    ABERTURA = (90, 0)  # do braço: 90 para o lado, 0 para a frente
    azimute, elevacao = -112, 8
    margem = 1.25

    def equipar(self):
        self.torres = [eq.Torre(0.45, 2.0, -1, sinal * 1.05) for _, sinal in LADOS]
        self.pegadores = [eq.pegador() for _ in LADOS]
        self.fixos = [t.estrutura for t in self.torres] + [eq.viga((-1.27, 0.45, 2.28), (1.27, 0.45, 2.28))]
        self.moveis = self.pegadores + [m for t in self.torres for m in t.moveis]

    def posicionar(self, fase):
        self.escapulas(fecha=misturar(12, -8, fase))
        erros = []
        for (lado, sinal), torre, pegador in zip(LADOS, self.torres, self.pegadores):
            braco, antebraco = abraco(sinal, misturar(*self.ABERTURA, fase), misturar(-4, -40, fase), misturar(4, -36, fase))
            erro, contato, eixo = self.por_angulos(lado, sinal, braco, antebraco, (0, misturar(0, 0.7, fase), -1), eq.RAIO_BARRA)
            erros.append(erro)
            self.acompanhar(pegador, contato, eixo)
            torre.puxar(contato - eixo * 0.06)
        return max(erros)


class FacePull(EmPe):
    """Puxa a corda na direção do rosto, com os cotovelos altos e abertos."""
    inclinacao = 5
    azimute, azimute_frente = 152, -130

    def equipar(self):
        self.torre = eq.Torre(-1.55, 1.72)
        self.corda = Corda(self.torre, 0.18)
        self.moveis, self.fixos = self.corda.moveis, [self.torre.estrutura]
        self.soltar_bracos()
        o, rosto = self.ombro(), float(self.trecho(1.58, 1.72, 0.08)[:, 1].min())
        self.fim = Vector((0.24, rosto - 0.03, o.z + 0.17))
        frente = self.buscar_extensao(lambda d: self._estender(o, d), 0.4, 0.75, 165)
        self._estender(o, frente)

    def _estender(self, ombro, distancia):
        self.inicio = Vector((0.12, ombro.y - distancia, ombro.z + 0.08))
        self._maos(0)

    def _maos(self, fase):
        self.escapulas(sobe=4, fecha=misturar(-8, 16, fase))
        contatos, eixos, erros = [], [], []
        for lado, sinal in LADOS:
            contato = self.inicio.lerp(self.fim, fase)
            contato.x *= sinal
            eixo = Vector((sinal, 0.25 * fase, 0.1)).normalized()
            polo = Vector((sinal, 0.5 * fase, misturar(-0.3, 0.15, fase)))
            erros.append(self.segurar_eixo(lado, sinal, contato, eixo, polo, eq.RAIO_CORDA, 0.8))
            contatos.append(contato)
            eixos.append(eixo)
        return contatos, eixos, max(erros)

    def posicionar(self, fase):
        contatos, eixos, erro = self._maos(fase)
        self.corda.mover(contatos, eixos)
        return erro


class PeckDeck(Movimento):
    """Sentado; os dois braços da máquina fecham na frente do peito, com o cotovelo pouco dobrado."""
    azimute, elevacao = -115, 12
    margem = 1.2
    ASSENTO, ALTURA_EIXO = 0.46, 1.72
    ALTURAS = (-14, -4)  # braço e antebraço abaixo da horizontal: cotovelo e mão pouco abaixo do ombro
    ABERTURA = (90, 3)  # do braço: 90 para o lado, 0 para a frente

    def montar(self):
        self.sentar(self.ASSENTO, 6, bacia=1.0, x_pe=0.24, avanco_pe=0.44)
        encosto = self.encosto(-0.02, 0.66, 0.30)
        q = self.quadril()
        meio, _, n = self.costas
        atras = meio.y + 0.30
        self._achar_eixo()
        self.bracos = [self._braco() for _ in LADOS]
        for braco, (_, sinal) in zip(self.bracos, LADOS):
            braco.location = (sinal * self.eixo.x, self.eixo.y, self.ALTURA_EIXO)
        torre = eq.Torre(atras, 2.0, -1)
        eq.apagar(torre.cabo.objeto)
        self.pilha = torre.pilha
        self.moveis = [*self.bracos, self.pilha]
        x = self.eixo.x
        self.fixos = [encosto, torre.estrutura, eq.almofada((0, q.y - 0.10, self.ASSENTO), (0, 1, 0), (0, 0, 1), 0.36, 0.40),
                      eq.viga((0, q.y - 0.12, 0.04), (0, q.y - 0.12, self.ASSENTO - 0.06)), eq.viga((0, q.y - 0.16, 0.05), (0, atras, 0.05)),
                      eq.viga((-0.22, q.y - 0.12, 0.02), (0.22, q.y - 0.12, 0.02), 0.04, 0.07), eq.viga(meio - n * 0.05, (0, atras, meio.z), 0.05, 0.05),
                      eq.viga((-0.22, atras, meio.z), (0.22, atras, meio.z), 0.05, 0.05),
                      eq.viga((-x - 0.04, self.eixo.y, self.ALTURA_EIXO + 0.07), (x + 0.04, self.eixo.y, self.ALTURA_EIXO + 0.07))]
        self.fixos += [eq.viga((s * x, self.eixo.y, self.ALTURA_EIXO + 0.07), (s * x, atras, self.ALTURA_EIXO + 0.07)) for s in (-1, 1)]

    def _achar_eixo(self):
        """Eixo e raio da máquina que deixam o cotovelo travado: o círculo por onde a mão passa."""
        pontos = []
        for fase in (0, 0.5, 1):
            self.escapulas(fecha=misturar(12, -8, fase))
            braco, antebraco = abraco(1, misturar(*self.ABERTURA, fase), *self.ALTURAS)
            pontos.append(self.por_angulos("L", 1, braco, antebraco, (0, 0, -1), eq.RAIO_BARRA)[1])
        p, q, r = (Vector((v.x, v.y)) for v in pontos)
        d = 2 * (p.x * (q.y - r.y) + q.x * (r.y - p.y) + r.x * (p.y - q.y))
        x = (p.length_squared * (q.y - r.y) + q.length_squared * (r.y - p.y) + r.length_squared * (p.y - q.y)) / d
        y = (p.length_squared * (r.x - q.x) + q.length_squared * (p.x - r.x) + r.length_squared * (q.x - p.x)) / d
        self.eixo = Vector((x, y, sum(v.z for v in pontos) / 3))
        self.raio_do_braco = (p - Vector((x, y))).length
        self.giro = [math.degrees(math.atan2(v.x - x, y - v.y)) for v in (p, r)]

    def _braco(self):
        """Montado apontando para a frente, com a origem no eixo de giro."""
        r, desce = self.raio_do_braco, self.eixo.z - self.ALTURA_EIXO
        return eq.movel(eq.juntar("Braco", [
            eq.tubo((0, 0, -0.05), (0, 0, 0.06), 0.035), eq.viga((0, 0, 0), (0, -r, 0), 0.045, 0.045),
            eq.tubo((0, -r, 0.01), (0, -r, desce + 0.10), 0.016), eq.tubo((0, -r, desce + 0.10), (0, -r, desce - 0.09), eq.RAIO_BARRA)]))

    def posicionar(self, fase):
        self.escapulas(fecha=misturar(12, -8, fase))
        abertura = misturar(*self.ABERTURA, fase)
        lateral = misturar(*self.giro, fase)
        a = math.radians(lateral)
        erros = []
        for (lado, sinal), braco in zip(LADOS, self.bracos):
            braco.rotation_quaternion = girar_z(sinal * lateral)
            contato = Vector((sinal * (self.eixo.x + self.raio_do_braco * math.sin(a)),
                              self.eixo.y - self.raio_do_braco * math.cos(a), self.eixo.z))
            parte, resto = abraco(sinal, abertura, *self.ALTURAS)
            erros.append(self.segurar_eixo(lado, sinal, contato, (0, 0, -1), parte - resto, eq.RAIO_BARRA, 0.8))
        self.pilha.location.z = 0.30 * fase
        return max(erros)


ISOLADO = Ritmo(ida=1.1, pausa=0.25, volta=1.7, espera=0.25)

EXERCICIOS = {
    "elevacao_lateral": (ElevacaoLateral, ISOLADO, {}),
    "rosca_martelo": (Rosca, ISOLADO, {"pegada": "martelo"}),
    "rosca_polia": (Rosca, ISOLADO, {"pegada": "polia"}),
    "triceps_polia_corda": (TricepsPolia, ISOLADO, {"com_corda": True}),
    "triceps_escolha": (TricepsPolia, ISOLADO, {"com_corda": False}),
    "triceps_frances": (TricepsFrances, ISOLADO, {}),
    "crossover": (Crossover, ISOLADO, {}),
    "peck_deck": (PeckDeck, ISOLADO, {}),
    "face_pull": (FacePull, ISOLADO, {}),
}
