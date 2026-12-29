"""Puxada frontal: sentado, barra do alto até a parte de cima do peito, cotovelos para baixo."""
import math

from mathutils import Vector

import equipamentos as eq
from movimento import LADOS, Movimento, Ritmo, girar_x, girar_y, girar_z

RITMO = Ritmo(ida=1.2, pausa=0.3, volta=1.8, espera=0.25)

ALTURA_ASSENTO = 0.47
AFUNDAR_NO_ESTOFADO = 0.010
MEIA_PEGADA = 0.40
INCLINACAO = (8, 18)  # graus do tronco para trás: no alto e embaixo
COLUNA = {"root": 0.3, "spine05": 0.5, "spine04": 0.7, "spine03": 0.85, "spine02": 1.0, "spine01": 1.0,
          "neck01": 0.6, "neck02": 0.4, "neck03": 0.3, "head": 0.3}
ESCAPULA_SOBE, ESCAPULA_DESCE, ESCAPULA_FECHA = 14, 6, 14  # graus
BARRA_ACIMA_DO_OMBRO = 0.03
FOLGA_PEITO = 0.012
RECUO_DO_ROSTO = 0.05  # a barra passa um pouco à frente da linha reta
GLUTEOS = (0.78, 1.0)


class Animacao(Movimento):
    MAQUINA = eq.Puxador
    COTOVELO_NO_ALTO = 166
    AFASTAR_DO_PEITO = 0.0  # espaço extra que o puxador ocupa para trás das mãos

    def __init__(self, malha, pose):
        super().__init__(malha, pose, RITMO)
        pose.rotacoes["root"] = girar_x(-INCLINACAO[0] * COLUNA["root"])
        pose.deslocamento = Vector()
        self._tronco(0)
        self._sentar()
        self._medir_trajetoria()
        self.maquina = self.MAQUINA(self.alto, ALTURA_ASSENTO, pose.inicio("root").y, self._topo_da_coxa())
        self.moveis, self.fixos = self.maquina.moveis, self.maquina.fixos
        self.menor_folga = math.inf
        pose.pegadas.clear()

    def _tronco(self, fase):
        """O tronco inclina e a escápula desce e fecha junto com a puxada. A bacia não se mexe."""
        p = self.pose
        graus = INCLINACAO[0] + (INCLINACAO[1] - INCLINACAO[0]) * fase
        for osso, parte in COLUNA.items():
            if osso != "root":
                p.rotacoes[osso] = girar_x(-graus * parte)
        for lado, sinal in LADOS:
            for osso in ("shoulder01", "upperarm01"):
                p.rotacoes.pop(f"{osso}.{lado}", None)
            sobe = ESCAPULA_SOBE + (-ESCAPULA_DESCE - ESCAPULA_SOBE) * fase
            p.rotacoes[f"clavicle.{lado}"] = (p.rotacoes["spine01"] @ girar_y(-sobe * sinal)
                                             @ girar_z(ESCAPULA_FECHA * fase * sinal))
        p.calcular()

    def _sentar(self):
        p = self.pose
        # As pernas sobem antes de medir o assento: sentado, o glúteo muda de forma.
        for _ in range(3):
            for lado, sinal in LADOS:
                quadril = p.inicio(f"upperleg01.{lado}")
                tornozelo = Vector((sinal * 0.20, quadril.y - 0.40, p.inicio0[f"foot.{lado}"].z))
                p.perna(lado, tornozelo, Vector((sinal * 0.1, -1, 1)), girar_z(8 * sinal))
            p.deslocamento.z += ALTURA_ASSENTO - AFUNDAR_NO_ESTOFADO - self.trecho(*GLUTEOS)[:, 2].min()
            p.calcular()

    def _topo_da_coxa(self):
        """(y, z) do ponto onde o rolo prende a coxa."""
        r = self.pele.repouso
        coxa = self.pele.posicoes()[(r[:, 2] > 0.58) & (r[:, 2] < 0.70)]
        return float(coxa[:, 1].mean()), float(coxa[:, 2].max())

    def _medir_trajetoria(self):
        self._tronco(1)
        z = self.pose.inicio("upperarm01.L").z + BARRA_ACIMA_DO_OMBRO
        peito = self.trecho(1.2, 1.5, 0.12)
        frente = peito[abs(peito[:, 2] - z) < 0.03, 1].min()
        self.baixo = Vector((0, frente - eq.RAIO_BARRA - FOLGA_PEITO - self.AFASTAR_DO_PEITO, z))

        def mover(abertura):
            self.abertura = abertura
            self._mao("L", 1, self.baixo)

        self.abertura = self.abertura_mais_vertical(mover)

        self._tronco(0)
        ombro = self.pose.inicio("upperarm01.L")
        baixa, alta = 0.40, 0.75
        for _ in range(12):
            meio = (baixa + alta) / 2
            self.alto = Vector((0, ombro.y - 0.13, ombro.z + meio))
            self._mao("L", 1, self.alto)
            if self.cotovelo() < self.COTOVELO_NO_ALTO:
                baixa = meio
            else:
                alta = meio

    def _mao(self, lado, sinal, barra):
        eixo = Vector((sinal, 0, 0))
        contato = barra + eixo * MEIA_PEGADA
        # O punho segue o antebraço: puxa em linha com o cabo, sem dobrar.
        ombro = self.pose.inicio(f"upperarm01.{lado}")
        linha = contato - ombro
        inclinacao = max(-0.35, min(0.35, math.atan2(linha.y, max(linha.z, 0.25)) * 0.5))
        direcao = Vector((0, math.sin(inclinacao), math.cos(inclinacao)))
        return self.segurar(lado, sinal, contato, direcao, eixo,
                            self.polo_do_cotovelo(sinal, self.abertura), eq.RAIO_BARRA)

    def posicionar(self, fase):
        self._tronco(fase)
        barra = self.alto.lerp(self.baixo, fase)
        barra.y -= RECUO_DO_ROSTO * math.sin(math.pi * fase)
        self.maquina.mover(barra)
        erro = max(self._mao(lado, sinal, barra) for lado, sinal in LADOS)
        self.menor_folga = min(self.menor_folga, self.folga_da_barra(barra, eq.RAIO_BARRA, 1.15, 1.80, 0.13))
        if fase in (0.0, 1.0):
            _, antebraco = self.segmentos()
            print(f"MEDIDA fase {fase:.0f}: cotovelo {self.cotovelo():.0f}°, antebraço fora da vertical "
                  f"{antebraco.xy.length * 100:.1f} cm, menor folga da barra ao corpo {self.menor_folga * 100:.1f} cm")
        return erro

    def cameras(self):
        centro = Vector((0, -0.1, 1.15))
        mao = Vector((MEIA_PEGADA, self.alto.y, (self.alto.z + self.baixo.z) / 2))
        return {
            "principal": ((-2.3, 3.4, 1.9), centro, 50),
            "frente": ((-2.6, -3.3, 1.5), centro, 45),
            "lado": ((-4.4, 0, 1.2), centro, 45),
            "costas": ((0, 4.4, 1.4), centro, 45),
            "pegada": ((MEIA_PEGADA + 0.5, self.alto.y - 1.3, mao.z + 0.3), mao, 45),
        }
