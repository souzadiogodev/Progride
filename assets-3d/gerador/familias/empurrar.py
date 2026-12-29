"""Supinos inclinados, desenvolvimentos e as máquinas de empurrar."""
import math

from mathutils import Vector

import equipamentos as eq
from movimento import CIMA, LADOS, Movimento, Ritmo, misturar

COTOVELO_ESTENDIDO = 163
ASSENTO = 0.46
LADO = Vector((1, 0, 0))


def pe_do_banco(y, altura):
    return [eq.viga((0, y, 0.04), (0, y, altura - 0.06)), eq.viga((-0.22, y, 0.02), (0.22, y, 0.02), 0.04, 0.07)]


class SupinoInclinado(Movimento):
    """Começa em cima, com o cotovelo quase estendido, e desce até a parte de cima do peito."""
    azimute, elevacao = -128, 20

    def montar(self, com_barra, inclinacao=58):
        self.com_barra = com_barra
        self.sentar(ASSENTO, inclinacao, bacia=0.9, pescoco=1.0, x_pe=0.27, avanco_pe=0.52)
        self.escapulas(fecha=10)
        encosto = self.encosto(0.02, 0.80, 0.29)
        q = self.quadril()
        topo = self.costas[0]
        self.fixos = [encosto, eq.almofada((0, q.y - 0.10, ASSENTO), (0, 1, 0), (0, 0, 1), 0.29, 0.34),
                      eq.viga((0, q.y - 0.2, 0.33), (0, topo.y + 0.10, 0.33)), eq.viga((0, topo.y, 0.33), topo - self.costas[2] * 0.08)]
        self.fixos += pe_do_banco(q.y - 0.15, ASSENTO) + pe_do_banco(topo.y + 0.10, 0.42)
        ombro = self.ombro()
        u, n = self.eixos_do_tronco()
        peito = self.trecho(1.24, 1.38, 0.15)
        alto_do_peito = float((peito @ list(n)).max())
        base = Vector((0, ombro.y, ombro.z)) - u * 0.07
        raio = eq.RAIO_BARRA if com_barra else eq.RAIO_HALTER
        self.baixo = base + n * (alto_do_peito + raio + 0.006 - base.dot(n))
        if com_barra:
            self.barra = eq.barra_com_anilhas()
            self.moveis = [self.barra]
            self.x = (0.375, 0.375)
            self._suportes(ombro)
        else:
            self.halteres = [eq.halter(0.062) for _ in LADOS]
            self.moveis = self.halteres
            self.x = (0.19, 0.36)
            self.baixo -= n * 0.02
        self.raio, self.abertura = raio, 60
        self.alto = Vector((0, ombro.y - 0.02, 0))
        self.alto.z = ombro.z
        self.abertura = self.abertura_mais_vertical(self._testar_abertura)
        self.alto.z = self.buscar_extensao(self._testar_altura, ombro.z + 0.4, ombro.z + 0.72, COTOVELO_ESTENDIDO)

    def _suportes(self, ombro):
        y, z = ombro.y + 0.30, ombro.z + 0.40
        for lado in (-1, 1):
            self.fixos += [eq.viga((lado * 0.56, y, 0), (lado * 0.56, y, z)),
                           eq.viga((lado * 0.56, y - 0.30, 0.02), (lado * 0.56, y + 0.22, 0.02), 0.07, 0.04),
                           eq.viga((lado * 0.56, y, z - 0.05), (lado * 0.56, y - 0.10, z - 0.05), 0.04, 0.02, eq.aco())]
        self.fixos.append(eq.viga((-0.56, y, 0.18), (0.56, y, 0.18), 0.05, 0.05))

    def _testar_abertura(self, abertura):
        self.abertura = abertura
        self._mao("L", 1, 1)

    def _testar_altura(self, z):
        self.alto.z = z
        self._mao("L", 1, 0)

    def _mao(self, lado, sinal, fase):
        contato = self.alto.lerp(self.baixo, fase)
        contato.y += 0.03 * math.sin(math.pi * fase)
        contato.x = sinal * misturar(*self.x, fase)
        eixo = Vector((sinal, 0, 0))
        direcao = Vector((0, math.sin(math.radians(24)), math.cos(math.radians(24))))
        erro = self.segurar(lado, sinal, contato, direcao, eixo, self.polo_do_cotovelo(sinal, self.abertura), self.raio)
        return erro, contato

    def posicionar(self, fase):
        erros, contatos = zip(*(self._mao(lado, sinal, fase) for lado, sinal in LADOS))
        if self.com_barra:
            self.barra.location = Vector((0, contatos[0].y, contatos[0].z))
            self.folga_da_barra(self.barra.location, self.raio, 1.05, 1.8)
        else:
            for halter, contato in zip(self.halteres, contatos):
                halter.location = contato
        return max(erros)


class Sentado(Movimento):
    """Sentado com encosto; a mão percorre um caminho dado por `contato(sinal, fase)`."""
    inclinacao, altura_encosto = 8, 0.72

    def _sentar_com_encosto(self):
        self.sentar(ASSENTO, self.inclinacao, bacia=1.0, x_pe=0.24, avanco_pe=0.44)
        encosto = self.encosto(-0.02, self.altura_encosto, 0.30)
        q, (meio, _, n) = self.quadril(), self.costas
        self.y_atras = meio.y + 0.16
        self.fixos = [encosto, eq.almofada((0, q.y - 0.10, ASSENTO), (0, 1, 0), (0, 0, 1), 0.36, 0.40),
                      eq.viga((0, q.y - 0.18, 0.05), (0, self.y_atras + 0.05, 0.05)),
                      eq.viga((0, self.y_atras, 0.05), (0, self.y_atras, meio.z + 0.1)),
                      eq.viga(meio - n * 0.05, (0, self.y_atras, meio.z), 0.05, 0.05)]
        self.fixos += pe_do_banco(q.y - 0.12, ASSENTO)

    def _mao(self, lado, sinal, contato):
        return self.segurar(lado, sinal, contato, self.direcao, Vector((sinal, 0, 0)),
                            Vector((sinal * self.polo[0], *self.polo[1:])), self.raio)


class DesenvolvimentoHalteres(Sentado):
    azimute, elevacao = -118, 8
    direcao, polo, raio = Vector((0, 0.17, 0.985)), (1, -0.55, -1), eq.RAIO_HALTER

    def montar(self):
        self._sentar_com_encosto()
        self.halteres = self.moveis = [eq.halter(0.062) for _ in LADOS]
        o = self.ombro()
        self.baixo = Vector((0.355, o.y - 0.045, o.z + 0.12))
        self.alto = Vector((0.185, o.y - 0.03, 0))
        self.alto.z = self.buscar_extensao(self._testar, o.z + 0.4, o.z + 0.75, COTOVELO_ESTENDIDO)

    def _testar(self, z):
        self.escapulas(sobe=10)
        self.alto.z = z
        self._mao("L", 1, self.alto)

    def posicionar(self, fase):
        self.escapulas(sobe=10 * fase)
        erros = []
        for (lado, sinal), halter in zip(LADOS, self.halteres):
            c = self.baixo.lerp(self.alto, fase)
            c.x = sinal * (c.x + 0.02 * math.sin(math.pi * fase))
            halter.location = c
            erros.append(self._mao(lado, sinal, c))
        return max(erros)


class MaquinaDeEmpurrar(Sentado):
    """Máquina de alavanca com anilhas. `vertical` escolhe desenvolvimento ou supino."""
    raio = eq.RAIO_BARRA
    margem = 1.35
    azimute, elevacao = -128, 12

    def montar(self, vertical):
        self.inclinacao = 6 if vertical else 10
        self._sentar_com_encosto()
        o = self.ombro()
        if vertical:
            self.direcao, self.polo = Vector((0, 0.26, 0.966)), (1, -0.6, -1)
            inicial = Vector((0.31, o.y - 0.075, o.z + 0.09))
            pivo = Vector((0, o.y + 0.72, o.z + 0.28))
            maximo = 1.0
        else:
            self.direcao, self.polo = Vector((0, -0.89, 0.45)), (1, 0.5, -0.45)
            peito = float(self.trecho(1.2, 1.36, 0.15)[:, 1].min())
            inicial = Vector((0.33, peito - 0.05, o.z - 0.11))
            pivo = Vector((0, peito - 0.18, 1.95))
            maximo = 1.0
        self.inicial = inicial
        self.alavanca = self._alavanca(pivo, inicial, vertical)
        self.moveis = [self.alavanca.objeto]
        self._estrutura(pivo)
        self.curso = self.buscar_extensao(
            lambda a: self._mao("L", 1, self.alavanca.ponto(inicial, -a)), 0.1, maximo, COTOVELO_ESTENDIDO)

    @staticmethod
    def _alavanca(pivo, inicial, vertical):
        fora = 0.47
        partes = [eq.tubo((-fora, pivo.y, pivo.z), (fora, pivo.y, pivo.z), 0.03)]
        for s in (-1, 1):
            ponta = Vector((s * fora, inicial.y, inicial.z))
            partes += [eq.viga((s * fora, pivo.y, pivo.z), ponta, 0.05, 0.05),
                       eq.tubo(ponta, (s * (inicial.x - 0.09), inicial.y, inicial.z), eq.RAIO_BARRA, eq.aco())]
            meio = Vector((s * fora, pivo.y, pivo.z)).lerp(ponta, 0.45 if vertical else 0.6)
            partes.append(eq.tubo(meio, meio + LADO * s * 0.14, 0.02, eq.aco()))
            partes.append(eq.tubo(meio + LADO * s * 0.04, meio + LADO * s * 0.08, 0.17, None, 40))
        return eq.Alavanca(pivo, partes)

    def _estrutura(self, pivo):
        y = max(self.y_atras + 0.12, pivo.y)
        for s in (-1, 1):
            x = s * 0.40
            self.fixos += [eq.viga((x, y, 0), (x, y, pivo.z)), eq.viga((x, y + 0.2, 0.025), (x, y - 0.75, 0.025), 0.07, 0.05)]
            if pivo.y < y - 0.05:
                self.fixos.append(eq.viga((x, y, pivo.z), (x, pivo.y - 0.04, pivo.z)))
        self.fixos += [eq.viga((-0.40, y, 0.05), (0.40, y, 0.05)), eq.viga((-0.40, y, pivo.z), (0.40, y, pivo.z))]

    def posicionar(self, fase):
        self.escapulas(fecha=8 * (1 - fase))
        angulo = -self.curso * fase
        self.alavanca.girar(angulo)
        contato = self.alavanca.ponto(self.inicial, angulo)
        return max(self._mao(lado, sinal, Vector((sinal * contato.x, contato.y, contato.z))) for lado, sinal in LADOS)


class Crucifixo(Movimento):
    """Deitado no banco reto; os braços abrem em arco com o cotovelo travado em leve flexão, até a altura do peito."""
    azimute, elevacao = -125, 24
    BANCO = 0.45

    def montar(self):
        self.inclinar(90, pescoco=1.0)
        for _ in range(2):
            self.quadril_em(0, self.quadril().z)
            self.pose.deslocamento.z += self.BANCO - 0.008 - self.apoio((0.8, 1.8), CIMA)
            self.pose.calcular()
        self.pes(0.29, self.quadril().y - 0.38, polo=(0.25, -0.6, 1), abertura=14)
        self.fixos = [eq.almofada((0, 0.40, self.BANCO), (0, 1, 0), CIMA, 0.29, 1.10), eq.viga((0, 0, 0.35), (0, 0.8, 0.35))]
        self.fixos += pe_do_banco(0.02, self.BANCO) + pe_do_banco(0.78, self.BANCO)
        self.halteres = self.moveis = [eq.halter(0.052) for _ in LADOS]

    def posicionar(self, fase):
        self.escapulas(fecha=misturar(0, 12, fase))
        a, b = math.radians(misturar(6, 90, fase)), math.radians(misturar(-16, 68, fase))
        erros = []
        for (lado, sinal), halter in zip(LADOS, self.halteres):
            braco = (sinal * math.sin(a), -0.10, math.cos(a))
            antebraco = (sinal * math.sin(b), -0.06, math.cos(b))
            erro, contato, eixo = self.por_angulos(lado, sinal, braco, antebraco, (0, -1, 0), eq.RAIO_HALTER)
            self.acompanhar(halter, contato, eixo)
            erros.append(erro)
        return max(erros)


EMPURRA = Ritmo(ida=1.1, pausa=0.2, volta=1.7, espera=0.25)
DESCE = Ritmo(ida=1.7, pausa=0.2, volta=1.1, espera=0.3)

EXERCICIOS = {
    "supino_inclinado_barra": (SupinoInclinado, DESCE, {"com_barra": True}),
    "supino_inclinado_halteres": (SupinoInclinado, DESCE, {"com_barra": False}),
    "crucifixo_halteres": (Crucifixo, DESCE, {}),
    "supino_maquina": (MaquinaDeEmpurrar, EMPURRA, {"vertical": False}),
    "desenvolvimento_halteres": (DesenvolvimentoHalteres, EMPURRA, {}),
    "desenvolvimento_maquina": (MaquinaDeEmpurrar, EMPURRA, {"vertical": True}),
}
