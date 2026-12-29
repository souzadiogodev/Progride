"""Corda de polia: um trecho em cada mão e uma perna curva até o engate do cabo."""
from mathutils import Vector

import equipamentos as eq
from movimento import LADOS, Movimento

MEIO_TRECHO = 0.076
PARTES = 7  # pedaços retos que formam a curva de cada perna


def curva(a, saida, chegada, b, t):
    """Bézier cúbica."""
    u = 1 - t
    return a * u ** 3 + saida * 3 * u * u * t + chegada * 3 * u * t * t + b * t ** 3


class Corda:
    def __init__(self, torre, ate_engate=0.22):
        self.torre, self.ate_engate = torre, ate_engate
        self.trechos = [eq.ponta_de_corda() for _ in LADOS]
        self.pernas = [[eq.movel(eq.trecho_trancado(1.0, 1 / 3)) for _ in range(PARTES)] for _ in LADOS]
        self.engate = eq.engate_da_corda()
        self.moveis = [*self.trechos, *self.pernas[0], *self.pernas[1], self.engate, *torre.moveis]

    def mover(self, contatos, eixos):
        """`eixos` apontam para a ponta solta da corda."""
        eixos = [Vector(e).normalized() for e in eixos]
        entradas = [c - e * MEIO_TRECHO for c, e in zip(contatos, eixos)]
        meio = (entradas[0] + entradas[1]) / 2
        para_polia = (self.torre.polia - meio).normalized()
        engate = meio + para_polia * self.ate_engate
        self.engate.location = engate
        self.engate.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(para_polia)
        for trecho, perna, contato, eixo, entrada in zip(self.trechos, self.pernas, contatos, eixos, entradas):
            Movimento.acompanhar(trecho, contato, eixo)
            folga = (engate - entrada).length * 0.38
            pontos = [curva(entrada, entrada - eixo * folga, engate - para_polia * folga, engate, i / PARTES)
                      for i in range(PARTES + 1)]
            for parte, de, ate in zip(perna, pontos, pontos[1:]):
                Movimento.acompanhar(parte, de, ate - de)
                parte.scale = ((ate - de).length * 1.06, 1, 1)  # a sobra cobre a emenda na curva
        self.torre.puxar(engate + para_polia * 0.05)
