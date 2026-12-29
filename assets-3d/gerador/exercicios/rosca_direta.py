"""Rosca direta com barra: em pé, cotovelo parado ao lado do corpo, só o antebraço sobe."""
import math

from mathutils import Vector

import equipamentos as eq
from movimento import ESPESSURA_PALMA, LADOS, PUNHO_ATE_BARRA, Movimento, Ritmo, girar_z

RITMO = Ritmo(ida=1.1, pausa=0.25, volta=1.8, espera=0.25)

MEIA_PEGADA = 0.245
ANGULO_EM_CIMA = 132  # graus do antebraço a partir da vertical
FOLGA_COXA = 0.012  # define o ângulo de baixo
AVANCO_BRACO = (9, 13)  # graus à frente do tronco, embaixo e em cima: livra a coxa com o braço estendido
AFASTAMENTO_COTOVELO = 0.045
MEIA_BASE = 0.15
JOELHO_SOLTO = 0.012  # metros que o quadril baixa


class Animacao(Movimento):
    def __init__(self, malha, pose):
        super().__init__(malha, pose, RITMO)
        pose.deslocamento = Vector((0, 0, -JOELHO_SOLTO))
        pose.calcular()
        for lado, sinal in LADOS:
            tornozelo = pose.inicio0[f"foot.{lado}"]
            pose.perna(lado, Vector((sinal * MEIA_BASE, tornozelo.y, tornozelo.z)),
                       Vector((sinal * 0.2, -1, 0)), girar_z(10 * sinal))
        self.barra = eq.barra_com_anilhas(((0.115, 0.03), (0.085, 0.02)), comprimento=1.5, inicio_luva=0.52)
        self.moveis = [self.barra]
        self.angulo_embaixo = next(a for a in range(5, 40) if self._livre_da_coxa(a))
        self.menor_folga = math.inf
        pose.pegadas.clear()

    def _livre_da_coxa(self, angulo):
        self.angulo_embaixo = angulo
        _, contato = self._mao("L", 1, 0)
        return self._folga(Vector((0, contato.y, contato.z))) >= FOLGA_COXA

    def _folga(self, barra):
        return self.folga_da_barra(barra, eq.RAIO_BARRA, 0.55, 1.5, 0.19)

    def _mao(self, lado, sinal, fase):
        p = self.pose
        angulo = math.radians(self.angulo_embaixo + (ANGULO_EM_CIMA - self.angulo_embaixo) * fase)
        avanco = math.radians(AVANCO_BRACO[0] + (AVANCO_BRACO[1] - AVANCO_BRACO[0]) * fase)
        ombro = p.inicio(f"upperarm01.{lado}")
        braco = (p.inicio0[f"lowerarm01.{lado}"] - p.inicio0[f"upperarm01.{lado}"]).length
        antebraco = (p.inicio0[f"wrist.{lado}"] - p.inicio0[f"lowerarm01.{lado}"]).length
        cotovelo = ombro + Vector((sinal * AFASTAMENTO_COTOVELO, -math.sin(avanco) * braco, -math.cos(avanco) * braco))
        direcao = Vector((0, -math.sin(angulo), -math.cos(angulo)))
        palma = Vector((0, -math.cos(angulo), math.sin(angulo)))
        punho = cotovelo + direcao * antebraco
        punho.x = sinal * MEIA_PEGADA
        contato = punho + direcao * PUNHO_ATE_BARRA + palma * (eq.RAIO_BARRA + ESPESSURA_PALMA)
        polo = cotovelo - (ombro + punho) / 2
        # Palma para a frente: o mínimo fica do lado de dentro.
        erro = self.segurar(lado, sinal, contato, direcao, Vector((-sinal, 0, 0)), polo, eq.RAIO_BARRA)
        return erro, contato

    def posicionar(self, fase):
        # Esquece a mão anterior: sem isso o ombro usaria a pose do quadro passado.
        for lado, _ in LADOS:
            for osso in ("shoulder01", "upperarm01"):
                self.pose.rotacoes.pop(f"{osso}.{lado}", None)
        self.pose.calcular()
        erros, contatos = zip(*(self._mao(lado, sinal, fase) for lado, sinal in LADOS))
        self.barra.location = Vector((0, contatos[0].y, contatos[0].z))
        self.menor_folga = min(self.menor_folga, self._folga(self.barra.location))
        if fase in (0.0, 1.0):
            print(f"MEDIDA fase {fase:.0f}: cotovelo {self.cotovelo():.0f}°, "
                  f"menor folga da barra ao corpo {self.menor_folga * 100:.1f} cm")
        return max(erros)

    def cameras(self):
        centro = Vector((0, -0.05, 0.98))
        mao = Vector((MEIA_PEGADA, -0.25, 1.05))
        return {
            "principal": ((-1.7, -3.3, 1.5), centro, 60),
            "frente": ((0, -4.0, 1.15), centro, 50),
            "lado": ((-4.0, 0, 1.1), centro, 50),
            "costas": ((1.2, 3.7, 1.4), centro, 50),
            "pegada": ((MEIA_PEGADA + 0.35, -1.25, 1.5), mao, 45),
        }
