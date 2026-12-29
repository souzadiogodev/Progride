"""Core no chão: prancha e elevação de pernas."""
import math

from mathutils import Vector

import equipamentos as eq
from movimento import CIMA, LADOS, Movimento, Ritmo, misturar, no_plano

COLCHONETE = 0.015


def colchonete(y, comprimento=1.9):
    return eq.almofada((0, y, COLCHONETE), (0, 1, 0), CIMA, 0.62, comprimento, 0.014)


class Prancha(Movimento):
    """Isometria: corpo reto e só a respiração se mexe."""
    azimute, elevacao, azimute_frente = -155, 5, -100
    INCLINACAO, GIRO_PE = 84, 68

    def montar(self):
        self.fixos = [colchonete(0.35, 2.1)]
        self.inclinar(-self.INCLINACAO, pescoco=0.92)
        self.quadril_em(0.45, 0.35)
        braco, self.antebraco = self.comprimentos_braco()
        self.z_punho = COLCHONETE + 0.045
        self.pose.deslocamento.z += COLCHONETE + 0.035 + braco - self.ombro().z
        self.pose.calcular()
        self.base = self.pose.deslocamento.copy()
        self.y_cotovelo = self.ombro().y

    def posicionar(self, fase):
        self.pose.deslocamento = self.base.copy()
        self.inclinar(-self.INCLINACAO - 0.5 * fase, pescoco=0.92)
        self.soltar_bracos()
        a = math.radians(self._queda())
        reta = Vector((0.02, math.cos(a), -math.sin(a)))
        self.pernas_por_direcao(reta, reta + Vector((0, 0, 0.012)), self.GIRO_PE)
        erros = []
        for lado, sinal in LADOS:
            punho = Vector((sinal * 0.14, self.y_cotovelo - self.antebraco * 0.985, self.z_punho))
            erro, _, _ = self.segurar_no_punho(lado, sinal, punho, (0, -1, 0), (-sinal, 0, 0), Vector((0, 0.35, -1)), 0.012)
            erros.append(erro)
        return max(erros)

    def _queda(self):
        """Ângulo da perna que põe a ponta do pé no chão."""
        i = self.pose.inicio0
        perna = (i["foot.L"] - i["lowerleg01.L"]).length + (i["lowerleg01.L"] - i["upperleg01.L"]).length
        g = math.radians(self.GIRO_PE)
        altura = 0.135 * math.sin(g) + self.tornozelo0().z * math.cos(g) + COLCHONETE
        return math.degrees(math.asin((self.quadril().z - altura) / perna))


class ElevacaoPernas(Movimento):
    """Deitado, lombar no chão; as pernas sobem quase retas."""
    azimute, elevacao, azimute_frente = -160, 16, -115

    def montar(self):
        self.fixos = [colchonete(0.05, 1.5)]
        self.inclinar(90, pescoco=0.9)
        self.quadril_em(0, 0.12)
        self.pose.deslocamento.z += COLCHONETE - 0.006 - self.apoio((0.8, 1.8), CIMA)
        self.pose.calcular()
        self.y_punho = self.ombro().y - self.alcance(158)

    def posicionar(self, fase):
        self.inclinar(90 + 5 * fase, bacia=1.0, pescoco=0.9)
        e = misturar(7, 82, fase)
        canela = no_plano(90 + e - 9)
        self.pernas_por_direcao((0.03, *no_plano(90 + e).yz), (0, canela.y, canela.z), -(90 + e - 9) + 28)
        self.soltar_bracos()
        return max(self.mao_aberta(lado, Vector((sinal * 0.30, self.y_punho, COLCHONETE + 0.022)), (0, -1, 0), (sinal, 0, 0),
                                   Vector((sinal, 0, 0.4))) for lado, sinal in LADOS)


EXERCICIOS = {
    "prancha": (Prancha, Ritmo(ida=1.6, pausa=0.1, volta=1.6, espera=0.1), {}),
    "elevacao_pernas": (ElevacaoPernas, Ritmo(ida=1.2, pausa=0.2, volta=1.8, espera=0.25), {}),
}
