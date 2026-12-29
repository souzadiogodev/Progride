"""Supino reto com barra: do braço estendido até o peito, sem travar o cotovelo."""
import math

from mathutils import Vector

import equipamentos as eq
from movimento import LADOS, Movimento, Ritmo, girar_x, girar_y, girar_z

RITMO = Ritmo(ida=1.7, pausa=0.2, volta=1.1, espera=0.3)

ALTURA_BANCO = 0.45
MEIA_PEGADA = 0.365
EXTENSAO_PUNHO = math.radians(28)
# Posição da barra em relação ao ombro, na direção da cabeça (metros)
BARRA_NO_PEITO = -0.145  # a altura é medida no peito
BARRA_NO_TOPO = -0.015  # a altura sai do ângulo do cotovelo
COTOVELO_NO_TOPO = 165  # graus; quase estendido, sem travar
FOLGA_PEITO = 0.004

# Inclinação de cada trecho em graus: positivo sobe em direção à cabeça. Forma o arco da lombar.
ARCO = {"root": 9, "spine05": 9, "spine04": 6, "spine03": 1}
ARCO_PEITO = ("spine02", "spine01")
PESCOCO = ("neck01", "neck02", "neck03", "head")
RETRACAO_ESCAPULA = 9  # graus
AFUNDAR_NO_ESTOFADO = 0.008
GLUTEOS, LOMBAR, COSTAS, CABECA = (0.80, 1.00), (1.06, 1.14), (1.25, 1.42), (1.56, 1.80)


def deitado(inclinacao=0.0):
    return girar_x(inclinacao - 90)


class Animacao(Movimento):
    def __init__(self, malha, pose):
        super().__init__(malha, pose, RITMO)
        self._deitar_no_banco()
        self.ombro = pose.inicio("upperarm01.L")
        self.peito = self._altura_do_peito(self.ombro.y + BARRA_NO_PEITO) + eq.RAIO_BARRA + FOLGA_PEITO
        self.barra = eq.barra_com_anilhas()
        banco = eq.banco_supino(ALTURA_BANCO, pose.inicio("root").y - 0.10,
                                pose.inicio("head").y + 0.24, self.ombro.y + 0.30)
        self.moveis, self.fixos = [self.barra], [banco]
        self._apoiar_pes()
        self.abertura = self._abertura_do_cotovelo()
        self.altura_topo = self._altura_do_topo()
        pose.pegadas.clear()  # as buscas acima passam por poses que não entram na animação

    def _apoio(self, trecho):
        return self.trecho(*trecho)[:, 2].min()

    def _inclinar(self, ossos, graus):
        for osso in ossos:
            self.pose.rotacoes[osso] = deitado(graus)
        self.pose.calcular()

    def _encostar(self, ossos, faixa, trecho, altura):
        def distancia(graus):
            self._inclinar(ossos, graus)
            return abs(self._apoio(trecho) - altura)
        self._inclinar(ossos, min(faixa, key=distancia))

    def _deitar_no_banco(self):
        """Glúteos, costas e cabeça apoiados; a lombar fica em arco, sem tocar o banco."""
        p = self.pose
        p.deslocamento = -p.inicio0["root"]
        for osso, graus in ARCO.items():
            p.rotacoes[osso] = deitado(graus)
        self._inclinar(ARCO_PEITO, 0)
        gluteos = self._apoio(GLUTEOS)
        self._encostar(ARCO_PEITO, range(-30, 6), COSTAS, gluteos)
        self._encostar(PESCOCO, range(-25, 26), CABECA, gluteos)
        for lado, sinal in LADOS:
            p.rotacoes[f"clavicle.{lado}"] = girar_y(RETRACAO_ESCAPULA * sinal) @ p.rotacao("spine01")
        p.deslocamento.z += ALTURA_BANCO - AFUNDAR_NO_ESTOFADO - gluteos
        p.calcular()
        folgas = {n: (self._apoio(t) - ALTURA_BANCO) * 100 for n, t in (
            ("gluteos", GLUTEOS), ("lombar", LOMBAR), ("costas", COSTAS), ("cabeca", CABECA))}
        print("MEDIDA folga ao banco (cm): " + ", ".join(f"{n} {v:.1f}" for n, v in folgas.items()))

    def _apoiar_pes(self):
        p = self.pose
        for lado, sinal in LADOS:
            quadril = p.inicio(f"upperleg01.{lado}")
            alvo = Vector((sinal * 0.31, quadril.y - 0.36, p.inicio0[f"foot.{lado}"].z))
            p.perna(lado, alvo, Vector((sinal * 0.25, -0.6, 1)), girar_z(14 * sinal))

    def _altura_do_peito(self, y):
        pontos = self.trecho(1.1, 1.5, 0.16)
        return pontos[abs(pontos[:, 1] - y) < 0.03, 2].max()

    def _abertura_do_cotovelo(self):
        """Direção do cotovelo que deixa o antebraço mais vertical com a barra no peito."""
        self.altura_topo = 0.0
        barra = self._posicao_barra(1)

        def mover(abertura):
            self.abertura = abertura
            self._mao("L", 1, barra)

        return self.abertura_mais_vertical(mover)

    def _altura_do_topo(self):
        """Maior altura em que o cotovelo ainda não passa do ângulo desejado."""
        baixa, alta = 0.40, 0.70
        for _ in range(12):
            meio = (baixa + alta) / 2
            self._mao("L", 1, Vector((0, self.ombro.y + BARRA_NO_TOPO, self.ombro.z + meio)))
            if self.cotovelo() < COTOVELO_NO_TOPO:
                baixa = meio
            else:
                alta = meio
        return baixa

    def _posicao_barra(self, fase):
        y_peito, y_topo = self.ombro.y + BARRA_NO_PEITO, self.ombro.y + BARRA_NO_TOPO
        z_topo = self.ombro.z + self.altura_topo
        # A barra sobe primeiro em direção à cabeça e depois na vertical.
        return Vector((0, y_peito + (y_topo - y_peito) * (1 - fase ** 1.6), z_topo + (self.peito - z_topo) * fase))

    def _mao(self, lado, sinal, barra):
        eixo = Vector((sinal, 0, 0))
        direcao = Vector((0, math.sin(EXTENSAO_PUNHO), math.cos(EXTENSAO_PUNHO)))
        polo = self.polo_do_cotovelo(sinal, self.abertura)
        return self.segurar(lado, sinal, barra + eixo * MEIA_PEGADA, direcao, eixo, polo, eq.RAIO_BARRA)

    def posicionar(self, fase):
        self.barra.location = self._posicao_barra(fase)
        erro = max(self._mao(lado, sinal, self.barra.location) for lado, sinal in LADOS)
        if fase in (0.0, 1.0):
            braco, antebraco = self.segmentos()
            print(f"MEDIDA fase {fase:.0f}: cotovelo {self.cotovelo():.0f}°, "
                  f"abertura do tronco {math.degrees(math.atan2(braco.x, -braco.y)):.0f}°, "
                  f"antebraço fora da vertical {antebraco.xy.length * 100:.1f} cm")
        return erro

    def cameras(self):
        o = self.ombro
        centro = Vector((0, o.y - 0.28, o.z + 0.10))
        mao = Vector((MEIA_PEGADA, o.y - 0.08, o.z + 0.32))
        return {
            "principal": ((-1.75, o.y - 2.35, 1.75), centro, 42),
            "frente": ((0, o.y - 3.6, 1.35), centro, 50),
            "lado": ((-3.6, o.y - 0.3, 0.95), centro, 50),
            "topo": ((0, o.y - 0.45, 3.9), centro, 50),
            "pegada": ((MEIA_PEGADA + 0.25, o.y - 0.95, o.z + 0.80), mao, 45),
        }
