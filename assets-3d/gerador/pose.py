"""Pose do esqueleto por cálculo direto, sem captura de movimento.

Cada osso recebe uma rotação em relação ao repouso (em pé). Quem não recebe acompanha o pai.
"""
import math

from mathutils import Matrix, Quaternion, Vector

DEDOS = (2, 3, 4, 5)
FALANGES = (1, 2, 3)
CORRECOES_PUNHO = 40
TOLERANCIA_PUNHO = 0.0005
AMORTECIMENTO = 0.5
RAIO_DEDO = 0.0095
ABERTURA_DEDOS = 0.12  # quanto sobra da abertura natural da mão ao segurar
PASSO_FECHAR = math.radians(2)
FECHAR_MAX = math.radians(120)
CUSTO_DOBRAR = 0.002  # metros por radiano: no empate, vence a dobra menor


def base(direcao, referencia):
    """Base ortonormal com X na direção e Z perpendicular ao plano (direção, referência)."""
    x = direcao.normalized()
    z = x.cross(referencia).normalized()
    return Matrix((x, z.cross(x), z)).transposed()


def rotacao_entre(dir_a, ref_a, dir_b, ref_b):
    return (base(dir_b, ref_b) @ base(dir_a, ref_a).transposed()).to_quaternion()


def girar_eixo(eixo, angulo):
    return Quaternion(eixo, angulo)


def torcao(rotacao, eixo):
    """Parte da rotação que acontece em torno do eixo."""
    eixo = eixo.normalized()
    projecao = Vector((rotacao.x, rotacao.y, rotacao.z)).dot(eixo)
    q = Quaternion((rotacao.w, *(eixo * projecao)))
    q.normalize()
    return q if q.w >= 0 else -q


class Pose:
    def __init__(self, esqueleto):
        self.esqueleto = esqueleto
        self.ossos = list(esqueleto.data.bones)  # o Blender já lista o pai antes do filho
        self.repouso = {o.name: o.matrix_local.copy() for o in self.ossos}
        self.pai = {o.name: o.parent.name if o.parent else None for o in self.ossos}
        self.inicio0 = {o.name: o.head_local.copy() for o in self.ossos}
        self.fim0 = {o.name: o.tail_local.copy() for o in self.ossos}
        self.rotacoes = {}
        self.deslocamento = Vector()
        self.pegadas = {}
        self.matrizes = {}

    # --- cinemática direta

    def calcular(self):
        for osso in self.ossos:
            nome, pai = osso.name, self.pai[osso.name]
            if pai:
                herdada = self.matrizes[pai] @ self.repouso[pai].inverted() @ self.repouso[nome]
            else:
                herdada = Matrix.Translation(self.deslocamento) @ self.repouso[nome]
            if nome in self.rotacoes:
                giro = self.rotacoes[nome].to_matrix() @ self.repouso[nome].to_3x3()
                herdada = Matrix.Translation(herdada.translation) @ giro.to_4x4()
            self.matrizes[nome] = herdada

    def rotacao(self, nome):
        return (self.matrizes[nome].to_3x3() @ self.repouso[nome].to_3x3().inverted()).to_quaternion()

    def inicio(self, nome):
        return self.matrizes[nome].translation.copy()

    def girar(self, nome, rotacao):
        self.rotacoes[nome] = rotacao
        self.calcular()

    def gravar(self, quadro):
        for osso in self.ossos:
            nome, pai = osso.name, self.pai[osso.name]
            origem = (self.matrizes[pai] @ self.repouso[pai].inverted() @ self.repouso[nome]
                      if pai else self.repouso[nome])
            pb = self.esqueleto.pose.bones[nome]
            local = origem.inverted() @ self.matrizes[nome]
            pb.rotation_mode = "QUATERNION"
            q = local.to_quaternion()
            if pb.rotation_quaternion.dot(q) < 0:
                q.negate()  # evita a volta longa entre dois quadros
            pb.rotation_quaternion = q
            pb.keyframe_insert("rotation_quaternion", frame=quadro)
            if not pai:
                pb.location = local.translation
                pb.keyframe_insert("location", frame=quadro)

    # --- membros de dois segmentos

    def _membro(self, raiz, meio, ponta, alvo, polo):
        """Posição do cotovelo/joelho que leva a ponta ao alvo, dobrando para o lado do polo."""
        a = (self.inicio0[meio] - self.inicio0[raiz]).length
        b = (self.inicio0[ponta] - self.inicio0[meio]).length
        origem = self.inicio(raiz)
        reta = alvo - origem
        dist = min(reta.length, (a + b) * 0.999)
        eixo = reta.normalized()
        ao_longo = (a * a - b * b + dist * dist) / (2 * dist)
        altura = math.sqrt(max(a * a - ao_longo * ao_longo, 0.0))
        lado = (polo - eixo * polo.dot(eixo)).normalized()
        return origem, origem + eixo * ao_longo + lado * altura

    def braco(self, lado, punho_alvo, polo, rot_mao):
        """Leva o punho ao alvo e distribui a torção para a pele não estrangular."""
        ombro, cima, cima2, baixo, baixo2, punho = (f"{n}.{lado}" for n in (
            "shoulder01", "upperarm01", "upperarm02", "lowerarm01", "lowerarm02", "wrist"))
        ombro0, cotovelo0, punho0 = self.inicio0[cima], self.inicio0[baixo], self.inicio0[punho]
        alvo = punho_alvo.copy()
        for osso in (ombro, cima, cima2, baixo, baixo2):
            self.rotacoes.pop(osso, None)
        self.calcular()
        for _ in range(CORRECOES_PUNHO):  # os ossos do braço não são colineares: corrige o erro que sobra
            origem, cotovelo = self._membro(cima, baixo, punho, alvo, polo)
            do_ombro = self.rotacao(f"clavicle.{lado}")
            sem_torcer = (do_ombro @ (cotovelo0 - ombro0)).rotation_difference(cotovelo - origem) @ do_ombro
            cheio = rotacao_entre(cotovelo0 - ombro0, punho0 - cotovelo0, cotovelo - origem, alvo - cotovelo)
            self.rotacoes[ombro] = do_ombro.slerp(sem_torcer, 0.25)
            self.rotacoes[cima] = sem_torcer.slerp(cheio, 0.5)
            self.rotacoes[cima2] = cheio
            self.calcular()
            cotovelo = self.inicio(baixo)
            antebraco = rotacao_entre(punho0 - cotovelo0, cotovelo0 - ombro0,
                                      alvo - cotovelo, cotovelo - self.inicio(cima))
            giro = torcao(rot_mao @ antebraco.inverted(), alvo - cotovelo)
            nada = Quaternion()
            self.rotacoes[baixo] = nada.slerp(giro, 0.35) @ antebraco
            self.rotacoes[baixo2] = nada.slerp(giro, 0.8) @ antebraco
            self.rotacoes[punho] = rot_mao
            self.calcular()
            erro = punho_alvo - self.inicio(punho)
            if erro.length < TOLERANCIA_PUNHO:
                break
            alvo += erro * AMORTECIMENTO  # correção inteira oscila com o braço quase reto
        return (self.inicio(punho) - punho_alvo).length

    def perna(self, lado, tornozelo_alvo, polo, rot_pe):
        coxa, coxa2, canela, canela2, pe = (f"{n}.{lado}" for n in (
            "upperleg01", "upperleg02", "lowerleg01", "lowerleg02", "foot"))
        quadril0, joelho0, tornozelo0 = self.inicio0[coxa], self.inicio0[canela], self.inicio0[pe]
        origem, joelho = self._membro(coxa, canela, pe, tornozelo_alvo, polo)
        da_bacia = self.rotacao(f"pelvis.{lado}")
        reta = (da_bacia @ (joelho0 - quadril0)).rotation_difference(joelho - origem) @ da_bacia
        self.rotacoes[coxa] = reta
        self.rotacoes[coxa2] = reta
        self.calcular()
        joelho = self.inicio(canela)
        abaixo = (reta @ (tornozelo0 - joelho0)).rotation_difference(tornozelo_alvo - joelho) @ reta
        self.rotacoes[canela] = self.rotacoes[canela2] = abaixo
        self.rotacoes[pe] = rot_pe
        self.calcular()

    # --- mãos

    def mao0(self, lado):
        """(direção dos dedos, eixo indicador→mínimo, normal da palma) em repouso."""
        punho = self.inicio0[f"wrist.{lado}"]
        eixo = self.inicio0[f"finger5-1.{lado}"] - self.inicio0[f"finger2-1.{lado}"]
        direcao = self.inicio0[f"finger3-1.{lado}"] - punho
        eixo = (eixo - direcao * (eixo.dot(direcao) / direcao.length_squared)).normalized()
        direcao = direcao.normalized()
        palma = eixo.cross(direcao) * (1 if lado == "L" else -1)
        return direcao, eixo, palma

    def rotacao_mao(self, lado, direcao, eixo):
        direcao0, eixo0, _ = self.mao0(lado)
        return rotacao_entre(direcao0, eixo0, direcao, eixo)

    def segurar(self, lado, fechar):
        """Fecha a mão uma vez e repete a mesma pegada: recalcular a cada quadro faz os dedos tremerem."""
        punho = self.rotacao(f"wrist.{lado}")
        if lado not in self.pegadas:
            fechar()
            self.pegadas[lado] = {n: punho.inverted() @ self.rotacao(n) for n in self.pai
                                  if n.startswith("finger") and n.endswith(lado)}
        for nome, relativa in self.pegadas[lado].items():
            self.rotacoes[nome] = punho @ relativa
        self.calcular()

    def fechar_dedos(self, lado, ponto_barra, eixo_barra, raio):
        """Dobra cada falange até a ponta dela encostar na barra, dando a volta."""
        folga = raio + RAIO_DEDO
        eixo_barra = eixo_barra.normalized()
        _, _, palma0 = self.mao0(lado)
        palma = self.rotacao(f"wrist.{lado}") @ palma0

        dedos_abertos = self.rotacao(f"wrist.{lado}") @ self.mao0(lado)[0]
        giro_eixo = eixo_barra if eixo_barra.cross(dedos_abertos).dot(palma) > 0 else -eixo_barra

        def distancia(ponto):
            p = ponto - ponto_barra
            return (p - eixo_barra * p.dot(eixo_barra)).length

        for dedo in DEDOS:
            for falange in FALANGES:
                nome = f"finger{dedo}-{falange}.{lado}"
                self.rotacoes.pop(nome, None)
                self.calcular()
                atual = self.rotacao(nome)
                vetor0 = self.fim0[nome] - self.inicio0[nome]
                aberta = atual @ vetor0
                direcao = aberta - eixo_barra * aberta.dot(eixo_barra) * (1 - ABERTURA_DEDOS)
                direcao = direcao.normalized() * aberta.length
                atual = aberta.rotation_difference(direcao) @ atual
                raiz = self.inicio(nome)
                passos = [PASSO_FECHAR * i for i in range(round(FECHAR_MAX / PASSO_FECHAR) + 1)]
                angulo = min(passos, key=lambda a: CUSTO_DOBRAR * a
                             + abs(distancia(raiz + girar_eixo(giro_eixo, a) @ direcao) - folga))
                self.girar(nome, girar_eixo(giro_eixo, angulo) @ atual)

    def polegar(self, lado, alvos):
        """Aponta cada falange do polegar para um ponto (dá a volta na barra)."""
        for falange, alvo in zip(FALANGES, alvos):
            nome = f"finger1-{falange}.{lado}"
            self.rotacoes.pop(nome, None)
            self.calcular()
            atual = self.rotacao(nome)
            vetor = atual @ (self.fim0[nome] - self.inicio0[nome])
            self.girar(nome, vetor.rotation_difference(alvo - self.inicio(nome)) @ atual)
