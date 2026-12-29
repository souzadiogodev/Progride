"""Leg press, hack, cadeiras, mesa flexora e panturrilhas."""
import math

from mathutils import Vector

import equipamentos as eq
from movimento import CIMA, GLUTEOS, LADOS, Movimento, Ritmo, girar_x, misturar, no_plano

RAIO_ROLO = 0.05
X_ALMOFADA = 0.135


class ComPernas(Movimento):
    margem = 1.25

    def comprimentos_perna(self):
        i = self.pose.inicio0
        return (i["lowerleg01.L"] - i["upperleg01.L"]).length, (i["foot.L"] - i["lowerleg01.L"]).length

    def alcance_perna(self, joelho):
        a, b = self.comprimentos_perna()
        return math.sqrt(a * a + b * b - 2 * a * b * math.cos(math.radians(joelho)))

    def topo_do_ombro(self, u=CIMA):
        """Altura, na direção `u`, do ombro onde a almofada apoia (ao lado do pescoço)."""
        r = self.pele.repouso
        ombro = (r[:, 2] > 1.30) & (r[:, 2] < 1.55) & (abs(r[:, 0]) > X_ALMOFADA - 0.025) & (abs(r[:, 0]) < X_ALMOFADA + 0.045)
        return float((self.pele.posicoes()[ombro] @ list(u)).max())

    def sola(self, giro):
        """Vetor do tornozelo até a sola, com o pé girado."""
        return girar_x(giro) @ Vector((0, -0.05, -self.tornozelo0().z))

    def ponta_do_pe(self, giro, ponta):
        """Tornozelo quando o pé gira em cima da ponta, que fica parada em `ponta`."""
        return ponta + girar_x(giro) @ Vector((0, 0.125, self.tornozelo0().z - 0.012))


def pegador_lateral(x, y, z, ate):
    """Pegador no sentido Y, preso à estrutura no ponto `ate`."""
    return [parte for s in (-1, 1) for parte in (
        eq.tubo((s * x, y - 0.07, z), (s * x, y + 0.07, z), 0.015),
        eq.tubo((s * x, y + 0.07, z), (s * ate[0], ate[1], ate[2]), 0.012))]


class LegPress(ComPernas):
    """Encosto parado; a plataforma corre num trilho inclinado."""
    azimute, elevacao, azimute_frente = -162, 14, -140
    ANGULO = 42

    def montar(self):
        self.inclinar(64, bacia=0.95, pescoco=0.62)
        self.quadril_em(0.25, 0.55)
        a = math.radians(self.ANGULO)
        self.w = Vector((0, -math.cos(a), math.sin(a)))
        self.giro = -90 - self.ANGULO
        self.posicionar_pernas(0)
        encosto = self.encosto(0.02, 0.82, 0.38)
        fundo = self.apoio(GLUTEOS, CIMA) + 0.008
        q = self.quadril()
        self.fixos = [encosto, eq.almofada((0, q.y - 0.02, fundo), (0, 1, 0.0), (0, 0, 1), 0.38, 0.30)]
        self._estrutura(q, fundo)
        self.plataforma = eq.movel(self._plataforma())
        self.moveis = [self.plataforma]
        self.maos = Vector((0.27, q.y - 0.05, fundo + 0.03))
        self.fixos += pegador_lateral(self.maos.x, self.maos.y, self.maos.z, (0.20, q.y + 0.05, fundo - 0.05))

    def _plataforma(self):
        placa = eq.almofada((0, 0, 0), (0, self.w.z, -self.w.y), -self.w, 0.62, 0.42, 0.03)
        partes, abaixo = [placa], Vector((0, -self.w.z, self.w.y)) * 0.23
        placa.data.materials[0] = eq.ferro()
        for s in (-1, 1):
            meio = Vector((s * 0.36, 0, 0)) + self.w * 0.20
            lado = Vector((s * 0.34, 0, 0)) + self.w * 0.05
            partes += [eq.viga(lado, lado + abaixo, 0.05, 0.16),
                       eq.viga(Vector((s * 0.28, 0, 0)) + self.w * 0.05, lado, 0.05, 0.05),
                       eq.tubo(meio, meio + Vector((s * 0.20, 0, 0)), 0.02, eq.aco()),
                       eq.tubo(meio + Vector((s * 0.04, 0, 0)), meio + Vector((s * 0.12, 0, 0)), 0.15, None, 40)]
        return eq.juntar("Plataforma", partes)

    def _estrutura(self, q, fundo):
        baixo = Vector((0, q.y, q.z)) + self.w * 0.30 + Vector((0, -self.w.z, self.w.y)) * 0.08
        alto = baixo + self.w * 1.15
        for s in (-1, 1):
            x = Vector((s * 0.34, 0, 0))
            self.fixos += [eq.tubo(baixo + x, alto + x, 0.022, eq.aco()),
                           eq.viga((s * 0.34, alto.y, 0), alto + x), eq.viga((s * 0.34, alto.y, 0.03), (s * 0.34, 0.9, 0.03)),
                           eq.viga((s * 0.34, baixo.y, 0.03), baixo + x)]
        topo = self.costas[0]
        self.fixos += [eq.viga((-0.34, alto.y, 0.05), (0.34, alto.y, 0.05)), eq.viga((-0.34, 0.9, 0.03), (0.34, 0.9, 0.03)),
                       eq.viga((0, 0.9, 0.03), topo - self.costas[2] * 0.06), eq.viga((0, q.y, 0.03), (0, q.y, fundo - 0.06)),
                       eq.viga((-0.34, q.y, 0.03), (0.34, q.y, 0.03))]

    def posicionar_pernas(self, fase):
        dist = self.alcance_perna(misturar(162, 94, fase))
        q = self.quadril()
        acima = Vector((0, self.w.z, -self.w.y))  # ao longo da plataforma, para o lado da cabeça
        desvio = 0.16
        tornozelo = Vector((0, q.y, q.z)) + self.w * math.sqrt(dist ** 2 - desvio ** 2) + acima * desvio
        self.pes(0.17, tornozelo.y, tornozelo.z, 8, (0.22, 0.6, 1), self.giro)
        return tornozelo

    def posicionar(self, fase):
        tornozelo = self.posicionar_pernas(fase)
        self.plataforma.location = tornozelo + self.sola(self.giro)
        self.escapulas()
        return self.maos_paradas(*self.maos, polo=(0.5, 1, 0.2))


class Hack(ComPernas):
    """As costas correm num trilho inclinado; os pés ficam parados na plataforma."""
    azimute, elevacao, azimute_frente = -150, 10, -115
    ANGULO, GIRO_PE, AVANCO = 32, -22, 0.30

    def montar(self):
        self.inclinar(self.ANGULO, bacia=1.0, pescoco=0.7)
        self.u, self.n = self.eixos_do_tronco()
        self.tornozelo = Vector((0, -0.45, 0.36))
        self._carrinho_na_pose(0)
        self.quadril0 = self.quadril()
        costas = self.encosto(0.0, 0.62, 0.36)
        o = self.ombro()
        partes = [costas]
        for s in (-1, 1):
            topo = self.topo_do_ombro(self.u)
            base = Vector((s * 0.135, o.y, o.z))
            ponto = base + self.u * (topo - 0.012 - base.dot(self.u))
            partes.append(eq.almofada(ponto, self.n, -self.u, 0.10, 0.22, 0.06))
            atras = self.costas[0] - self.n * 0.09
            lado = Vector((s * 0.24, 0, 0))
            partes += [eq.viga(atras + lado - self.u * 0.35, atras + lado + self.u * 0.50, 0.05, 0.05),
                       eq.viga(atras + lado + self.u * 0.48, Vector((s * 0.135, 0, 0)) + Vector((0, ponto.y, ponto.z)) + self.u * 0.06, 0.04, 0.04),
                       eq.tubo(atras + lado, atras + lado + Vector((s * 0.22, 0, 0)), 0.02, eq.aco()),
                       eq.tubo(atras + lado + Vector((s * 0.06, 0, 0)), atras + lado + Vector((s * 0.13, 0, 0)), 0.18, None, 40)]
        self.maos = Vector((0.27, 0, 0)) + Vector((0, o.y, o.z)) + self.n * 0.20 + self.u * 0.0
        for s in (-1, 1):
            m = Vector((s * self.maos.x, self.maos.y, self.maos.z))
            partes += [eq.tubo(m - Vector((0, 0.07, 0)), m + Vector((0, 0.07, 0)), 0.015),
                       eq.tubo(m + Vector((0, 0.07, 0)), self.costas[0] - self.n * 0.09 + Vector((s * 0.24, 0, 0)) + self.u * 0.2, 0.014)]
        self.carrinho = eq.movel(eq.juntar("Carrinho", partes))
        self.moveis = [self.carrinho]
        self._estrutura()

    def _estrutura(self):
        sola = self.tornozelo + self.sola(self.GIRO_PE)
        g = math.radians(self.GIRO_PE)
        normal = Vector((0, -math.sin(g), math.cos(g)))
        placa = eq.almofada(sola, normal.cross(Vector((1, 0, 0))), normal, 0.62, 0.42, 0.03)
        placa.data.materials[0] = eq.ferro()
        linha = self.costas[0] - self.n * 0.15
        baixo = linha - self.u * ((linha.z - 0.06) / self.u.z)
        alto = linha + self.u * 0.65
        self.fixos = [placa, eq.viga((0, sola.y, 0.03), sola - normal * 0.03, 0.10, 0.10)]
        for s in (-1, 1):
            x = Vector((s * 0.24, 0, 0))
            self.fixos += [eq.tubo(baixo + x, alto + x, 0.022, eq.aco()), eq.viga((s * 0.24, alto.y, 0), alto + x),
                           eq.viga((s * 0.24, sola.y - 0.15, 0.03), (s * 0.24, alto.y + 0.05, 0.03))]
        self.fixos += [eq.viga((-0.24, y, 0.03), (0.24, y, 0.03)) for y in (sola.y, alto.y)]

    def _carrinho_na_pose(self, fase):
        dist = self.alcance_perna(misturar(164, 76, fase))
        q = self.tornozelo - self.n * self.AVANCO + self.u * math.sqrt(dist ** 2 - self.AVANCO ** 2)
        self.quadril_em(q.y, q.z)
        self.pes(0.17, self.tornozelo.y, self.tornozelo.z, 12, (0.35, -1, 0.3), self.GIRO_PE)

    def posicionar(self, fase):
        self._carrinho_na_pose(fase)
        self.escapulas()
        andou = self.quadril() - self.quadril0
        andou.x = 0
        self.carrinho.location = andou
        m = self.maos + andou
        return self.maos_paradas(m.x, m.y, m.z, polo=(0.6, 0.3, -1), para_cima=True)


class Cadeira(ComPernas):
    """Extensora e flexora: a alavanca gira em volta do joelho."""
    azimute, elevacao, azimute_frente = -155, 10, -120
    ASSENTO = 0.56

    def montar(self, angulos, rolo_na_frente):
        self.angulos, self.frente = angulos, rolo_na_frente
        self.inclinar(16, bacia=0.8, pescoco=0.3)
        for _ in range(3):
            self.quadril_em(0.12, self.quadril().z)
            self._pernas(0)
            self.pose.deslocamento.z += self.ASSENTO - 0.008 - self.apoio(GLUTEOS, CIMA)
            self.pose.calcular()
        joelhos = self._pernas(0)
        encosto = self.encosto(0.0, 0.70, 0.38)
        q, y_joelho = self.quadril(), joelhos[0].y
        frente = y_joelho + (0.10 if self.frente else 0.16)
        meio = (q.y + 0.14 + frente) / 2
        self.fixos = [encosto, eq.almofada((0, meio, self.ASSENTO), (0, 1, 0), CIMA, 0.40, q.y + 0.14 - frente)]
        self.pivo = Vector((0, y_joelho, joelhos[0].z))
        self.alavanca = self._alavanca()
        self.moveis = [self.alavanca.objeto]
        self._estrutura(q)
        self.maos = Vector((0.27, q.y - 0.06, self.ASSENTO + 0.03))
        self.fixos += pegador_lateral(self.maos.x, self.maos.y, self.maos.z, (0.20, q.y + 0.04, self.ASSENTO - 0.05))

    def _pernas(self, fase):
        g = misturar(*self.angulos, fase)
        canela = no_plano(g)
        return self.pernas_por_direcao((0.10, -1, 0.0), (0.0, canela.y, canela.z), -g)

    def _alavanca(self):
        g = self.angulos[0]
        a = math.radians(g)
        na_frente = Vector((0, -math.cos(a), math.sin(a))) * (1 if self.frente else -1)
        tornozelo = self.pose.inicio("foot.L")
        ponto = Vector((0, tornozelo.y, tornozelo.z)) - no_plano(g) * 0.085
        r = self.pele.repouso
        perna = self.pele.posicoes()[(r[:, 2] > 0.13) & (r[:, 2] < 0.20)]
        ponto += na_frente * (float((perna @ list(na_frente)).max()) + RAIO_ROLO - 0.006 - ponto.dot(na_frente))
        self.rolo = ponto
        x = -0.30
        base = Vector((x, self.pivo.y, self.pivo.z))
        return eq.Alavanca(self.pivo, [eq.rolo(ponto, 0.44, RAIO_ROLO), eq.tubo(ponto + Vector((x, 0, 0)), ponto + Vector((0.2, 0, 0)), 0.014, eq.aco()),
                                       eq.viga(base, ponto + Vector((x, 0, 0)), 0.045, 0.045),
                                       eq.tubo(base - Vector((0.04, 0, 0)), base + Vector((0.04, 0, 0)), 0.05)])

    def _estrutura(self, q):
        y, atras = self.pivo.y, self.costas[0].y + 0.20
        z = self.ASSENTO - 0.11
        self.fixos += [eq.viga((-0.36, y, 0.0), (-0.36, y, self.pivo.z + 0.03)), eq.viga((-0.36, y + 0.10, z), (-0.10, y + 0.10, z), 0.05, 0.05),
                       eq.viga((-0.36, y - 0.02, 0.03), (-0.36, atras, 0.03)), eq.viga((-0.36, y, z), (-0.36, y + 0.12, z), 0.05, 0.05),
                       eq.viga((0, y + 0.10, z), (0, atras, z)), eq.viga((0, atras, 0.03), (0, atras, 1.15)),
                       eq.viga((-0.36, atras, 0.03), (0.30, atras, 0.03)), eq.viga((0, q.y, 0.03), (0, q.y, z)),
                       eq.viga((-0.36, q.y, 0.03), (0.30, q.y, 0.03)), eq.viga((-0.12, y + 0.10, z), (0.02, y + 0.10, z), 0.05, 0.05),
                       eq.viga(self.costas[0], (0, atras, self.costas[0].z), 0.05, 0.05)]
        if not self.frente:  # apoio que segura a coxa
            r = self.pele.repouso
            coxa = self.pele.posicoes()[(r[:, 2] > 0.55) & (r[:, 2] < 0.63)]
            centro = Vector((0, float(coxa[:, 1].mean()), float(coxa[:, 2].max()) + 0.045))
            self.fixos += [eq.rolo(centro, 0.46), eq.viga((-0.36, y, self.pivo.z), (-0.36, centro.y, centro.z), 0.04, 0.04),
                           eq.tubo((-0.36, centro.y, centro.z), centro, 0.014, eq.aco())]

    def posicionar(self, fase):
        self._pernas(fase)
        self.alavanca.girar(-math.radians(misturar(*self.angulos, fase) - self.angulos[0]))
        self.escapulas()
        return self.maos_paradas(*self.maos, polo=(0.4, 1, 0))


class MesaFlexora(ComPernas):
    """De bruços; o rolo sobe em direção ao glúteo."""
    azimute, elevacao, azimute_frente = -160, 16, -120
    MESA, FLEXAO = 0.62, (8, 112)

    def montar(self):
        self.inclinar(-90, bacia=1.0, pescoco=0.85)
        self.quadril_em(0.0, 1.0)
        joelhos = self._pernas(0)
        self.pose.deslocamento.z += self.MESA - 0.012 - self.apoio((0.92, 1.42), CIMA, 0.16)
        self.pose.calcular()
        joelhos = self._pernas(0)
        self.pivo = Vector((0, joelhos[0].y, joelhos[0].z))
        o = self.ombro()
        de, ate = o.y - 0.10, joelhos[0].y - 0.08
        self.fixos = [eq.almofada((0, (de + ate) / 2, self.MESA), (0, 1, 0), CIMA, 0.40, ate - de)]
        self.alavanca = self._alavanca()
        self.moveis = [self.alavanca.objeto]
        z = self.MESA - 0.10
        self.maos = Vector((0.25, o.y - 0.20, z - 0.02))
        self.fixos += pegador_lateral(self.maos.x, self.maos.y, self.maos.z, (0.10, o.y - 0.03, z))
        self.fixos += [eq.viga((0, de + 0.05, z), (0, ate, z)), eq.viga((-0.34, ate - 0.05, z), (0, ate - 0.05, z), 0.05, 0.05),
                       eq.viga((-0.34, ate - 0.05, z), (-0.34, self.pivo.y, self.pivo.z), 0.05, 0.05)]
        for y in (de + 0.15, ate - 0.10):
            self.fixos += [eq.viga((0, y, 0.03), (0, y, z)), eq.viga((-0.30, y, 0.03), (0.30, y, 0.03))]

    def _pernas(self, fase):
        flexao = misturar(*self.FLEXAO, fase)
        a = math.radians(flexao)
        return self.pernas_por_direcao((0.05, 1, 0), (0, math.cos(a), math.sin(a)), 90 + flexao)

    def _alavanca(self):
        a = math.radians(self.FLEXAO[0])
        canela, acima = Vector((0, math.cos(a), math.sin(a))), Vector((0, -math.sin(a), math.cos(a)))
        tornozelo = self.pose.inicio("foot.L")
        ponto = Vector((0, tornozelo.y, tornozelo.z)) - canela * 0.07
        r = self.pele.repouso
        perna = self.pele.posicoes()[(r[:, 2] > 0.12) & (r[:, 2] < 0.19)]
        ponto += acima * (float((perna @ list(acima)).max()) + RAIO_ROLO - 0.006 - ponto.dot(acima))
        base = Vector((-0.30, self.pivo.y, self.pivo.z))
        return eq.Alavanca(self.pivo, [eq.rolo(ponto, 0.44, RAIO_ROLO), eq.tubo(ponto - Vector((0.30, 0, 0)), ponto + Vector((0.2, 0, 0)), 0.014, eq.aco()),
                                       eq.viga(base, ponto - Vector((0.30, 0, 0)), 0.045, 0.045),
                                       eq.tubo(base - Vector((0.05, 0, 0)), base + Vector((0.03, 0, 0)), 0.05)])

    def posicionar(self, fase):
        self._pernas(fase)
        self.alavanca.girar(math.radians(misturar(*self.FLEXAO, fase) - self.FLEXAO[0]))
        self.escapulas()
        return self.maos_paradas(*self.maos, polo=(1, 0.3, -0.2))


class PanturrilhaEmPe(ComPernas):
    """Ponta do pé no degrau; o apoio dos ombros sobe junto com o corpo."""
    azimute, elevacao, azimute_frente = 145, 8, -115
    GIRO, DEGRAU = (-20, 36), 0.16

    def montar(self):
        self.ponta = Vector((0, -0.05, self.DEGRAU + 0.012))
        self._corpo(0)
        self.quadril0 = self.quadril()
        o = self.ombro()
        topo = self.topo_do_ombro()
        y_frente = o.y - 0.42
        partes = []
        for s in (-1, 1):
            partes += [eq.almofada((s * 0.135, o.y - 0.03, topo - 0.012), (0, 1, 0), (0, 0, -1), 0.10, 0.26, 0.07),
                       eq.viga((s * 0.135, o.y + 0.05, topo + 0.08), (s * 0.135, y_frente, topo + 0.08), 0.05, 0.05)]
        partes += [eq.viga((-0.20, y_frente, topo + 0.08), (0.20, y_frente, topo + 0.08), 0.06, 0.06)]
        self.maos = Vector((0.235, o.y - 0.26, topo - 0.04))
        for s in (-1, 1):
            partes += [eq.tubo((s * 0.235, self.maos.y - 0.08, self.maos.z), (s * 0.235, self.maos.y + 0.07, self.maos.z), 0.015),
                       eq.tubo((s * 0.235, self.maos.y - 0.08, self.maos.z), (s * 0.16, y_frente + 0.05, topo + 0.08), 0.013)]
        self.apoio_ombros = eq.movel(eq.juntar("Apoio", partes))
        self.moveis = [self.apoio_ombros]
        self.fixos = [eq.bloco("Degrau", (0.60, 0.24, self.DEGRAU), (0, -0.10, self.DEGRAU / 2), eq.ferro(), 0.01)]
        for s in (-1, 1):
            self.fixos += [eq.viga((s * 0.20, y_frente - 0.02, 0), (s * 0.20, y_frente - 0.02, 2.05), 0.05, 0.05),
                           eq.viga((s * 0.20, y_frente - 0.25, 0.03), (s * 0.20, 0.25, 0.03))]
        self.fixos += [eq.viga((-0.20, y_frente - 0.02, 2.05), (0.20, y_frente - 0.02, 2.05), 0.05, 0.05)]

    def _corpo(self, fase):
        giro = misturar(*self.GIRO, fase)
        tornozelo = self.ponta_do_pe(giro, self.ponta)
        self.inclinar(0)
        self.quadril_em(tornozelo.y - 0.01, tornozelo.z + self.alcance_perna(172))
        self.pes(0.10, tornozelo.y, tornozelo.z, 2, (0.1, -1, 0), giro)

    def posicionar(self, fase):
        self._corpo(fase)
        self.escapulas()
        subiu = self.quadril().z - self.quadril0.z
        self.apoio_ombros.location = Vector((0, self.quadril().y - self.quadril0.y, subiu))
        m = self.maos + self.apoio_ombros.location
        return self.maos_paradas(m.x, m.y, m.z, polo=(0.6, 0.2, -1), para_cima=True)


class PanturrilhaSentado(ComPernas):
    """Sentado, ponta do pé no degrau; o apoio em cima do joelho sobe com o calcanhar."""
    azimute, elevacao, azimute_frente = -160, 14, -125
    GIRO, DEGRAU, ASSENTO = (-18, 34), 0.13, 0.50

    def montar(self):
        self.inclinar(-4, bacia=0.4, pescoco=0.4)
        self.ponta = Vector((0, -0.52, self.DEGRAU + 0.012))
        for _ in range(3):
            self.quadril_em(0, self.quadril().z)
            self._pernas(0)
            self.pose.deslocamento.z += self.ASSENTO - 0.008 - self.apoio(GLUTEOS, CIMA)
            self.pose.calcular()
        self._pernas(0)
        self.joelho0 = self._topo_do_joelho()
        self.pivo = Vector((0, -1.05, self.joelho0.z - 0.02))
        c = self.joelho0 + Vector((0, 0, 0.040))
        partes = [eq.almofada(self.joelho0, (0, 1, 0), (0, 0, -1), 0.46, 0.13, 0.07),
                  eq.viga(c + Vector((0, 0, 0.05)), self.pivo, 0.05, 0.05)]
        meio = c.lerp(self.pivo, 0.55) + Vector((0, 0, 0.03))
        partes += [eq.tubo(meio - Vector((0.2, 0, 0)), meio + Vector((0.2, 0, 0)), 0.02, eq.aco())]
        for s in (-1, 1):
            partes += [eq.tubo(meio + Vector((s * 0.05, 0, 0)), meio + Vector((s * 0.10, 0, 0)), 0.15, None, 40)]
        self.maos = Vector((0.10, self.joelho0.y - 0.04, self.joelho0.z + 0.17))
        partes += [eq.tubo((-0.17, self.maos.y, self.maos.z), (0.17, self.maos.y, self.maos.z), 0.014, eq.aco()),
                   eq.tubo((0, self.maos.y, self.maos.z), c + Vector((0, 0, 0.03)), 0.016)]
        self.alavanca = eq.Alavanca(self.pivo, partes)
        self.moveis = [self.alavanca.objeto]
        self.fixos = [eq.almofada((0, -0.05, self.ASSENTO), (0, 1, 0), CIMA, 0.36, 0.36),
                      eq.bloco("Degrau", (0.50, 0.16, self.DEGRAU), (0, -0.55, self.DEGRAU / 2), eq.ferro(), 0.01),
                      eq.viga((0, 0, 0.03), (0, 0, self.ASSENTO - 0.06)), eq.viga((0, 0.15, 0.03), (0, -1.10, 0.03)),
                      eq.viga((0, -1.05, 0.03), self.pivo), eq.viga((-0.25, 0.12, 0.03), (0.25, 0.12, 0.03)),
                      eq.viga((-0.25, -1.05, 0.03), (0.25, -1.05, 0.03))]

    def _topo_do_joelho(self):
        r = self.pele.repouso
        coxa = self.pele.posicoes()[(r[:, 2] > 0.52) & (r[:, 2] < 0.60)]
        return Vector((0, float(coxa[:, 1].mean()), float(coxa[:, 2].max())))

    def _pernas(self, fase):
        giro = misturar(*self.GIRO, fase)
        t = self.ponta_do_pe(giro, self.ponta)
        self.pes(0.12, t.y, t.z, 3, (0.05, -1, 1), giro)

    def posicionar(self, fase):
        self._pernas(fase)
        joelho = self._topo_do_joelho()
        r0, r1 = self.joelho0 - self.pivo, joelho - self.pivo
        angulo = math.atan2(r1.z, r1.y) - math.atan2(r0.z, r0.y)
        self.alavanca.girar(angulo)
        m = self.alavanca.ponto(self.maos, angulo)
        self.escapulas()
        return max(self.segurar_eixo(lado, sinal, Vector((sinal * m.x, m.y, m.z)), (sinal, 0, 0),
                                     Vector((sinal, 0.3, -0.6)), eq.RAIO_BARRA, 0.8) for lado, sinal in LADOS)


DESCE = Ritmo(ida=1.7, pausa=0.2, volta=1.2, espera=0.3)
SEGURA = Ritmo(ida=1.0, pausa=1.0, volta=1.6, espera=0.25)
SOBE = Ritmo(ida=0.9, pausa=0.5, volta=1.4, espera=0.35)

EXERCICIOS = {
    "leg_press": (LegPress, DESCE, {}),
    "agachamento_hack": (Hack, DESCE, {}),
    "cadeira_extensora": (Cadeira, SOBE, {"angulos": (-8, 78), "rolo_na_frente": True}),
    "cadeira_flexora": (Cadeira, SEGURA, {"angulos": (76, -18), "rolo_na_frente": False}),
    "mesa_flexora": (MesaFlexora, SOBE, {}),
    "panturrilha_em_pe": (PanturrilhaEmPe, SOBE, {}),
    "panturrilha_sentado": (PanturrilhaSentado, SOBE, {}),
}
