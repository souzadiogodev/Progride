"""Remadas e puxada neutra."""
import math

from mathutils import Vector

import equipamentos as eq
import puxada_frontal
from movimento import CIMA, LADOS, Movimento, Ritmo, girar_x, misturar


class PuxadorNeutro(eq.Puxador):
    def _barra(self):
        return eq.puxador_neutro(PuxadaNeutra.MEIA_PEGADA)


class PuxadaNeutra(puxada_frontal.Animacao):
    """Mesmo movimento da puxada frontal, com as palmas viradas uma para a outra."""
    MEIA_PEGADA = 0.11
    MAQUINA = PuxadorNeutro
    AFASTAR_DO_PEITO = 0.075
    COTOVELO_NO_ALTO = 158

    def __init__(self, malha, pose, _ritmo):
        super().__init__(malha, pose)

    def _mao(self, lado, sinal, barra):
        contato = barra + Vector((sinal * self.MEIA_PEGADA, 0, 0))
        polo = Vector((sinal * 0.75, -0.35, -1))
        return self.segurar_eixo(lado, sinal, contato, (0, -1, 0), polo, eq.RAIO_BARRA, 0.4)


class RemadaCurvada(Movimento):
    """Tronco parado, inclinado; a barra sai de baixo do ombro e vai até a barriga."""
    azimute, elevacao = 162, 20

    def montar(self):
        self.inclinar(-68, bacia=1.0, pescoco=0.65)
        self.em_pe(10, 34, x=0.16)
        self.barra = eq.barra_com_anilhas()
        self.moveis = [self.barra]
        self.escapulas(fecha=-8)
        o, q = self.ombro(), self.quadril()
        self.buscar_extensao(lambda d: self._pendurar(o, d), 0.4, 0.75, 166)
        u, n = self.eixos_do_tronco()
        base = Vector((0, q.y, q.z)) + u * 0.17
        barriga = float((self.trecho(1.0, 1.2, 0.15) @ list(n)).max())
        self.alto = base + n * (barriga + eq.RAIO_BARRA + 0.010 - base.dot(n))

    def _pendurar(self, ombro, distancia):
        self.baixo = Vector((0, ombro.y + 0.03, ombro.z - distancia))
        self._maos(self.baixo)

    def posicionar(self, fase):
        self.escapulas(fecha=misturar(-8, 14, fase))
        barra = self.baixo.lerp(self.alto, fase)
        self.barra.location = barra
        self.folga_da_barra(barra, eq.RAIO_BARRA, 0.15, 1.5, 0.28)
        return self._maos(barra)

    def _maos(self, barra):
        return max(self.segurar_eixo(lado, sinal, barra + Vector((sinal * 0.29, 0, 0)), (sinal, 0, 0),
                                     Vector((sinal * 0.45, 0.6, 1)), eq.RAIO_BARRA, 0.8) for lado, sinal in LADOS)


class RemadaBaixa(Movimento):
    """Sentado, pés no apoio, triângulo até a barriga."""
    azimute, elevacao, azimute_frente = 152, 16, -125
    margem = 1.3
    ASSENTO, PEGADA = 0.40, 0.07

    def montar(self):
        self._tronco(0)
        for _ in range(3):
            self.quadril_em(0, self.quadril().z)
            self._pernas()
            self.pose.deslocamento.z += self.ASSENTO - 0.008 - self.apoio((0.78, 1.0), CIMA)
            self.pose.calcular()
        self._pernas()
        self.torre = eq.Torre(-1.75, 0.62)
        self.triangulo = eq.puxador_neutro(self.PEGADA)
        self.triangulo.rotation_quaternion = girar_x(90)
        self.moveis, self.fixos = [self.triangulo, *self.torre.moveis], [self.torre.estrutura]
        self._banco()
        o = self.ombro()
        self.buscar_extensao(lambda d: self._estender(o, d), 0.35, 0.75, 165)
        self._tronco(1)
        barriga = self.trecho(1.0, 1.2, 0.12)
        self.perto = Vector((0, float(barriga[:, 1].min()) - 0.045, self.quadril().z + 0.23))

    def _estender(self, ombro, distancia):
        self.longe = Vector((0, ombro.y - distancia, 0.86))
        self._maos(self.longe)

    def _tronco(self, fase):
        self.inclinar(misturar(-12, 5, fase), bacia=0.3)
        self.escapulas(fecha=misturar(-10, 15, fase))

    def _pernas(self):
        self.pes(0.14, -0.77, 0.36, abertura=4, polo=(0.25, -0.2, 1), giro=-68)

    def _banco(self):
        self.fixos += [eq.almofada((0, 0.0, self.ASSENTO), (0, 1, 0), CIMA, 0.32, 0.50),
                       eq.viga((0, 0.15, 0.28), (0, -1.70, 0.28)), eq.viga((0, 0.12, 0.02), (0, 0.12, 0.33)),
                       eq.viga((-0.22, 0.12, 0.02), (0.22, 0.12, 0.02), 0.04, 0.07)]
        sola = self.tornozelo0().z
        a = math.radians(68)
        normal = Vector((0, math.sin(a), math.cos(a)))
        for s in (-1, 1):
            centro = Vector((s * 0.15, -0.77, 0.36)) - normal * sola + Vector((0, -math.cos(a), math.sin(a))) * 0.06
            self.fixos += [eq.almofada(centro, (0, -math.cos(a), math.sin(a)), normal, 0.13, 0.32, 0.02),
                           eq.viga((s * 0.15, centro.y - 0.02, 0.28), (0, centro.y - 0.02, 0.28), 0.04, 0.04)]

    def posicionar(self, fase):
        self._tronco(fase)
        ponto = self.longe.lerp(self.perto, fase)
        self.triangulo.location = ponto
        self.torre.puxar(ponto + Vector((0, -0.13, 0)))
        return self._maos(ponto)

    def _maos(self, ponto):
        return max(self.segurar_eixo(lado, sinal, ponto + Vector((sinal * self.PEGADA, 0, 0)), (0, 0, -1),
                                     Vector((sinal * 0.45, 0.5, -1)), eq.RAIO_BARRA, 0.7) for lado, sinal in LADOS)


class RemadaUnilateral(Movimento):
    """Joelho e mão esquerdos no banco; a mão direita puxa o halter até o quadril."""
    azimute, elevacao = 165, 24
    BANCO = 0.44

    def montar(self):
        p = self.pose
        self.inclinar(-76, bacia=1.0, pescoco=0.75)
        self.quadril_em(0.15, 0.90)
        i = p.inicio0
        canela = (i["foot.L"] - i["lowerleg01.L"]).length
        q = self.quadril("L")
        p.perna("L", Vector((0.13, q.y - 0.13 + canela, self.BANCO + 0.055)), Vector((0.1, -1, -1)), girar_x(80))
        p.perna("R", Vector((-0.24, 0.22, self.tornozelo0().z)), Vector((-0.2, -1, 0)), girar_x(0))
        o = self.ombro("L")
        self.y_mao = o.y - 0.02
        self.fixos = [eq.almofada((0.13, -0.17, self.BANCO), (0, 1, 0), CIMA, 0.29, 1.04),
                      eq.viga((0.13, -0.6, self.BANCO - 0.09), (0.13, 0.28, self.BANCO - 0.09))]
        for y in (-0.55, 0.22):
            self.fixos += [eq.viga((0.13, y, 0.03), (0.13, y, self.BANCO - 0.09)),
                           eq.viga((-0.05, y, 0.02), (0.31, y, 0.02), 0.04, 0.07)]
        self.halter = eq.halter(0.062)
        self.moveis = [self.halter]
        o = self.ombro("R")
        self.buscar_extensao(lambda d: self._pendurar(o, d), 0.4, 0.75, 166, "R")
        self.alto = Vector((o.x - 0.045, o.y + 0.27, o.z - 0.16))

    def _pendurar(self, ombro, distancia):
        self.baixo = Vector((ombro.x - 0.02, ombro.y, ombro.z - distancia))
        self._mao_do_halter(self.baixo)

    def _mao_do_halter(self, contato):
        return self.segurar_eixo("R", -1, contato, (0, 1, 0), Vector((-0.25, 0.6, 1)), eq.RAIO_HALTER, 0.6)

    def posicionar(self, fase):
        self.escapulas()
        contato = self.baixo.lerp(self.alto, fase)
        contato.y -= 0.03 * math.sin(math.pi * fase)
        self.acompanhar(self.halter, contato, Vector((0, 1, 0)))
        apoio = self.mao_aberta("L", Vector((0.17, self.y_mao, self.BANCO + 0.03)), (0, -1, 0), (1, 0, 0), Vector((0.6, 1, 0)))
        return max(apoio, self._mao_do_halter(contato))

    def cameras(self):
        self.foco_mao = self.pose.inicio("wrist.R")
        return {**super().cameras(), "pegada": self._camera(-140, 18, 1.4, self.foco_mao, 45)}


PUXA = Ritmo(ida=1.1, pausa=0.3, volta=1.7, espera=0.25)

EXERCICIOS = {
    "puxada_neutra": (PuxadaNeutra, puxada_frontal.RITMO, {}),
    "remada_curvada_barra": (RemadaCurvada, PUXA, {}),
    "remada_baixa_polia": (RemadaBaixa, PUXA, {}),
    "remada_unilateral_halter": (RemadaUnilateral, PUXA, {}),
}
