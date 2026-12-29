"""Agachamento, terra romeno e pull-through: movimentos em pé com o quadril."""
import math

from mathutils import Vector

import equipamentos as eq
from corda import Corda
from movimento import CIMA, LADOS, Movimento, Ritmo, girar_x, girar_z, misturar, no_plano


class Agachamento(Movimento):
    """A barra fica presa às costas e desce em cima do meio do pé."""
    azimute, elevacao = -140, 8
    CANELA, COXA = (2, 33), (3, 92)

    def montar(self):
        self.barra = eq.barra_com_anilhas()
        self.moveis = [self.barra]
        self.inclinar(-4)
        self.em_pe(self.CANELA[0], self.COXA[0], 0.19, 20, (0.42, -1, 0))
        o = self.ombro()
        costas = self.trecho(1.38, 1.47, 0.10)
        ponto = Vector((0, float(costas[:, 1].max()) + eq.RAIO_BARRA + 0.002, o.z + 0.045))
        self.na_coluna = self.pose.matrizes["spine01"].inverted() @ ponto

    def _barra(self):
        return self.pose.matrizes["spine01"] @ self.na_coluna

    def _tronco(self, fase):
        """Inclinação que mantém a barra sobre o pé."""
        def desvio(graus):
            self.inclinar(-graus, pescoco=0.45)
            self.em_pe(misturar(*self.CANELA, fase), misturar(*self.COXA, fase), 0.19, 20, (0.42, -1, 0))
            return self._barra().y - self.tornozelo0().y - misturar(0.07, -0.05, fase)
        menos, mais = 0.0, 60.0
        for _ in range(14):
            meio = (menos + mais) / 2
            if desvio(meio) > 0:
                menos = meio
            else:
                mais = meio
        self.graus = meio

    def posicionar(self, fase):
        self._tronco(fase)
        self.escapulas(fecha=14)
        barra = self._barra()
        self.barra.location = barra
        u, n = self.eixos_do_tronco()
        direcao = (u * 0.95 + n * 0.30).normalized()
        if fase in (0.0, 1.0):
            print(f"MEDIDA tronco {self.graus:.0f}° à frente")
        return max(self.segurar(lado, sinal, barra + Vector((sinal * 0.40, 0, 0)), direcao, Vector((sinal, 0, 0)),
                                -u + n * -0.25 + Vector((sinal * 0.25, 0, 0)), eq.RAIO_BARRA) for lado, sinal in LADOS)


class TerraRomeno(Movimento):
    """O quadril vai para trás e a barra desce rente à perna."""
    azimute, elevacao = 150, 10

    def montar(self):
        self.barra = eq.barra_com_anilhas()
        self.moveis = [self.barra]

    def _barra_rente(self, z):
        """Ponto mais para a frente que a perna, na altura z."""
        r = self.pele.repouso
        pontos = self.pele.posicoes()[(r[:, 2] > 0.12) & (r[:, 2] < 1.05) & (abs(r[:, 0]) < 0.26)]
        perto = pontos[abs(pontos[:, 2] - z) < 0.035]
        return float(perto[:, 1].min()) - eq.RAIO_BARRA - 0.010

    def posicionar(self, fase):
        self.inclinar(-misturar(2, 66, fase), pescoco=0.6)
        self.em_pe(misturar(4, 0, fase), misturar(8, 23, fase), 0.13, 8)
        self.escapulas(fecha=misturar(6, 0, fase))
        alcance = self.alcance(168) + 0.072
        z = self.ombro().z - alcance
        for _ in range(5):  # o ombro cede quando o braço pesa para a frente
            o, y = self.ombro(), self._barra_rente(z)
            z = o.z - math.sqrt(max(alcance ** 2 - (o.y - y) ** 2 - 0.07 ** 2, 0.01))
            barra = Vector((0, y, z))
            erro = self._maos(barra)
        self.barra.location = barra
        self.folga_da_barra(barra, eq.RAIO_BARRA, 0.12, 1.4, 0.26)
        return erro

    def _maos(self, barra):
        return max(self.segurar_eixo(lado, sinal, barra + Vector((sinal * 0.265, 0, 0)), (sinal, 0, 0),
                                     Vector((sinal, 0.5, 0.2)), eq.RAIO_BARRA, 0.9) for lado, sinal in LADOS)


class PullThrough(Movimento):
    """De costas para a polia baixa; a corda passa entre as pernas."""
    azimute, elevacao, azimute_frente = 168, 12, -110

    def montar(self):
        self.torre = eq.Torre(1.25, 0.40, -1)
        self.corda = Corda(self.torre, 0.24)
        self.moveis, self.fixos = self.corda.moveis, [self.torre.estrutura]

    def posicionar(self, fase):
        self.inclinar(-misturar(-2, 66, fase), pescoco=0.6)
        self.em_pe(misturar(4, 2, fase), misturar(8, 27, fase), 0.25, 16, (0.35, -1, 0))
        self.soltar_bracos()
        g = misturar(20, -24, fase)
        alcance = self.alcance(166)
        contatos, eixos, erros = [], [], []
        for lado, sinal in LADOS:
            ombro = self.ombro(lado)
            direcao = no_plano(g)
            punho = Vector((sinal * 0.062, 0, 0)) + Vector((0, ombro.y, ombro.z)) + direcao * math.sqrt(alcance ** 2 - 0.11 ** 2)
            a = math.radians(g)
            eixo = Vector((0, math.cos(a), -math.sin(a)))
            erro, contato, eixo = self.segurar_no_punho(lado, sinal, punho, direcao, eixo.cross(direcao) * sinal,
                                                        Vector((sinal, 0.4, 0.2)), eq.RAIO_CORDA)
            contatos.append(contato)
            eixos.append(-eixo)
            erros.append(erro)
        self.corda.mover(contatos, eixos)
        return max(erros)


class Bulgaro(Movimento):
    """Pé de trás no banco; quem trabalha é a perna da frente."""
    azimute, elevacao = -148, 10
    BANCO = 0.42

    def montar(self):
        self.halteres = self.moveis = [eq.halter(0.052) for _ in LADOS]
        y = 0.80
        self.fixos = [eq.almofada((0, y, self.BANCO), (1, 0, 0), CIMA, 0.30, 0.90),
                      eq.viga((-0.35, y, self.BANCO - 0.09), (0.35, y, self.BANCO - 0.09))]
        for x in (-0.33, 0.33):
            self.fixos += [eq.viga((x, y, 0.03), (x, y, self.BANCO - 0.09)), eq.viga((x, y - 0.2, 0.02), (x, y + 0.2, 0.02), 0.07, 0.04)]

    def posicionar(self, fase):
        p = self.pose
        self.inclinar(-misturar(8, 22, fase), pescoco=0.5)
        self.quadril_em(misturar(0.12, 0.22, fase), misturar(0.89, 0.56, fase))
        p.perna("R", Vector((-0.11, -0.16, self.tornozelo0().z)), Vector((-0.12, -1, 0.2)), girar_z(-5))
        p.perna("L", Vector((0.11, 0.80, self.BANCO + 0.055)), Vector((0.05, -0.5, -1)), girar_x(100))
        self.soltar_bracos()
        erros = []
        for (lado, sinal), halter in zip(LADOS, self.halteres):
            erro, contato, eixo = self.por_angulos(lado, sinal, (sinal * 0.16, 0.0, -1), (sinal * 0.05, -0.12, -1),
                                                   (0, 1, 0), eq.RAIO_HALTER)
            self.acompanhar(halter, contato, eixo)
            erros.append(erro)
        return max(erros)


class Hiperextensao(Movimento):
    """Pernas presas no banco de 45 graus; o tronco desce e volta até alinhar."""
    azimute, elevacao = 160, 14
    margem = 1.15
    PERNA = 42  # graus acima da horizontal
    TRONCO = (48, 116)  # graus à frente da vertical: alinhado e embaixo

    def montar(self):
        a = math.radians(self.PERNA)
        self.reta = Vector((0, math.cos(a), -math.sin(a)))  # do quadril ao pé
        self.frente = Vector((0, -math.sin(a), -math.cos(a)))  # para onde a coxa olha
        self._corpo(0)
        q, t = self.quadril(), self.pose.inicio("foot.L")
        r = self.pele.repouso
        coxa = self.pele.posicoes()[(r[:, 2] > 0.70) & (r[:, 2] < 0.84) & (abs(r[:, 0]) < 0.17)]
        meio = Vector((0, q.y, q.z)) + self.reta * 0.17
        meio += self.frente * (float((coxa @ list(self.frente)).max()) - 0.010 - meio.dot(self.frente))
        canela = Vector((0, t.y, t.z)) - self.reta * 0.10 - self.frente * 0.095
        sola = Vector((0, t.y, t.z)) + self.reta * self.tornozelo0().z + self.frente * 0.05
        base = Vector((0, meio.y + 0.02, 0.03))
        placa = eq.almofada(sola, self.frente, -self.reta, 0.46, 0.32, 0.025)
        placa.data.materials[0] = eq.ferro()
        trilho = meio + self.frente * 0.10
        self.fixos = [eq.almofada(meio, self.reta, -self.frente, 0.40, 0.24, 0.07), placa, eq.rolo(canela, 0.44),
                      eq.viga(trilho, sola + self.frente * 0.12), eq.viga(meio + self.frente * 0.06, trilho, 0.08, 0.08), eq.viga(base, trilho),
                      eq.viga(sola + self.frente * 0.12, (0, sola.y + 0.05, 0.03)), eq.viga(base, (0, sola.y + 0.10, 0.03)),
                      eq.viga((-0.28, base.y, 0.03), (0.28, base.y, 0.03)), eq.viga((-0.28, sola.y + 0.08, 0.03), (0.28, sola.y + 0.08, 0.03))]
        for s in (-1, 1):
            self.fixos.append(eq.viga(canela + Vector((s * 0.215, 0, 0)), sola + Vector((s * 0.215, 0, 0)) + self.frente * 0.05, 0.03, 0.03))

    def _corpo(self, fase):
        self.inclinar(-misturar(*self.TRONCO, fase), bacia=misturar(1.0, 0.86, fase), pescoco=0.92)
        self.quadril_em(0, 0.92)
        self.pernas_por_direcao((0.05, *self.reta.yz), (0.0, *(self.reta + self.frente * -0.03).yz), 90 - self.PERNA)

    def posicionar(self, fase):
        self._corpo(fase)
        self.escapulas(fecha=-10)
        u, n = self.eixos_do_tronco()
        q = self.quadril()
        erros = []
        for (lado, sinal), afasta in zip(LADOS, (0.0, 0.035)):  # um antebraço por cima do outro
            peito = Vector((0, q.y, q.z)) + u * (0.385 - afasta) + n * (0.165 + afasta)
            direcao = (Vector((-sinal, 0, 0)) + u * 0.45 - n * 0.15).normalized()
            eixo = (-u + direcao * u.dot(direcao)).normalized()
            erros.append(self.mao_aberta(lado, peito + Vector((-sinal * 0.03, 0, 0)), direcao, eixo,
                                         Vector((sinal * 0.8, 0, 0)) - u + n * 0.5))
        return max(erros)


DESCE = Ritmo(ida=1.8, pausa=0.2, volta=1.2, espera=0.3)

EXERCICIOS = {
    "agachamento_livre": (Agachamento, DESCE, {}),
    "agachamento_bulgaro": (Bulgaro, DESCE, {}),
    "hiperextensao": (Hiperextensao, DESCE, {}),
    "terra_romeno": (TerraRomeno, DESCE, {}),
    "hiperextensao_pull_through": (PullThrough, DESCE, {}),
}
