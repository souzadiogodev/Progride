"""Destaque dos músculos numa textura, calculado ponto a ponto sobre o corpo em repouso.

A textura sem destaque é igual para todos os exercícios: o app troca uma pela outra.
"""
import bpy
import numpy as np

PELE = (0.30, 0.31, 0.33)
SHORT = (0.045, 0.048, 0.056)
PRINCIPAL = (0.85, 0.06, 0.008)
SECUNDARIO = (0.85, 0.27, 0.03)
LADO_TEXTURA = 1024
SANGRIA = 6  # pixels além da costura, para a borda do mapa não aparecer
FORCA_FIBRA = 0.16


def _degrau(valor, inicio, fim):
    t = np.clip((valor - inicio) / (fim - inicio), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def _faixa(valor, minimo, maximo, borda):
    return _degrau(valor, minimo - borda, minimo) * (1 - _degrau(valor, maximo, maximo + borda))


def _fuso(ao_longo, meio, meio_comprimento, em_volta, meia_largura):
    """Ventre muscular: largo no meio e afinando nas pontas."""
    distancia = np.abs((ao_longo - meio) / meio_comprimento) ** 2.6 + np.abs(em_volta / meia_largura) ** 2.6
    return 1 - _degrau(distancia, 0.92, 1.06)


class Superficie:
    """Pontos do corpo com normal e peso do braço, sempre vistos como lado esquerdo."""

    def __init__(self, esqueleto, posicao, normal, peso_braco):
        ossos = esqueleto.data.bones
        inicio = lambda nome: np.array(ossos[nome].head_local)
        self.x, self.y, self.z = np.abs(posicao[:, 0]), posicao[:, 1], posicao[:, 2]
        self.normal_y, self.normal_z, self.peso_braco = normal[:, 1], normal[:, 2], peso_braco
        self.ombro, self.cotovelo = inicio("upperarm01.L"), inicio("lowerarm01.L")
        self.clavicula, self.quadril = inicio("clavicle.L"), inicio("upperleg01.L")

        eixo = self.cotovelo - self.ombro
        comprimento = np.linalg.norm(eixo)
        eixo /= comprimento
        frente = inicio("wrist.L") - self.cotovelo
        frente -= eixo * frente.dot(eixo)
        frente /= np.linalg.norm(frente)
        relativo = np.stack([self.x, self.y, self.z], 1) - self.ombro
        ao_longo = relativo @ eixo
        radial = relativo - ao_longo[:, None] * eixo
        radial /= np.maximum(np.linalg.norm(radial, axis=1, keepdims=True), 1e-6)
        self.no_braco = ao_longo / comprimento  # 0 no ombro, 1 no cotovelo
        self.radial_y, self.para_frente = radial[:, 1], radial @ frente
        acima = np.array([0.0, 0.0, 1.0]) - eixo * eixo[2]
        self.para_cima = radial @ (acima / np.linalg.norm(acima))  # -1 na axila
        self._antebraco(np.stack([self.x, self.y, self.z], 1), inicio("wrist.L"))
        self._perna(np.stack([self.x, self.y, self.z], 1), ossos)
        self.em_volta = np.arctan2(radial @ np.cross(eixo, frente), self.para_frente)


    def _perna(self, pontos, ossos):
        """Posição ao longo da coxa e da canela (0 a 1) e volta: 0 na frente, ±pi atrás."""
        def segmento(de, ate):
            a, b = (np.array(ossos[n].head_local) for n in (de, ate))
            eixo = b - a
            comprimento = np.linalg.norm(eixo)
            eixo = eixo / comprimento
            relativo = pontos - a
            ao_longo = relativo @ eixo
            radial = relativo - ao_longo[:, None] * eixo
            return ao_longo / comprimento, np.arctan2(radial[:, 0], -radial[:, 1]), np.linalg.norm(radial, axis=1)
        self.na_coxa, self.volta_coxa, raio = segmento("upperleg01.L", "lowerleg01.L")
        self.na_canela, self.volta_canela, _ = segmento("lowerleg01.L", "foot.L")
        self.e_perna = (raio < 0.16) & (self.x < 0.30)

    def _antebraco(self, pontos, punho):
        eixo = punho - self.cotovelo
        comprimento = np.linalg.norm(eixo)
        eixo = eixo / comprimento
        relativo = pontos - self.cotovelo
        ao_longo = relativo @ eixo
        radial = relativo - ao_longo[:, None] * eixo
        self.no_antebraco = ao_longo / comprimento  # 0 no cotovelo, 1 no punho
        self.raio_antebraco = np.linalg.norm(radial, axis=1)
        self.volta_antebraco = np.arctan2(radial[:, 0], radial[:, 2])


def peitoral(s):
    borda = s.ombro[0]
    inferior = s.clavicula[2] - 0.178 + 0.105 * _degrau(s.x, 0.085, borda)
    superior = s.clavicula[2] - 0.008 - 0.035 * _degrau(s.x, 0.05, borda)
    area = (_faixa(s.z, inferior, superior, 0.005) * _faixa(s.x, 0.006, borda - 0.020, 0.005)
            * _degrau(-s.normal_y, 0.0, 0.12) * (1 - _degrau(s.peso_braco, 0.55, 0.68)))
    # As fibras abrem em leque a partir da inserção no braço.
    leque = np.arctan2(s.z - (s.ombro[2] - 0.035), borda + 0.03 - s.x)
    return area, np.sin(leque * 95)


def deltoide_anterior(s):
    ponta = 0.46 - 0.22 * np.abs(s.radial_y + 0.75)  # termina em V no meio do braço
    area = (_faixa(s.no_braco, -0.30, ponta, 0.03) * _degrau(-s.radial_y, 0.18, 0.28)
            * _degrau(s.x, s.ombro[0] - 0.040, s.ombro[0] - 0.030) * _degrau(s.para_cima, -0.55, -0.45))
    return area, np.sin(s.em_volta * 30)


def triceps(s):
    atras = np.pi - np.abs(s.em_volta)
    area = (_fuso(s.no_braco, 0.52, 0.40, atras, 1.45)
            * _degrau(s.peso_braco, 0.45, 0.58))
    return area, np.sin(s.em_volta * 30)


def biceps(s):
    area = (_fuso(s.no_braco, 0.58, 0.40, s.em_volta, 1.30)
            * _degrau(s.peso_braco, 0.45, 0.58))
    return area, np.sin(s.em_volta * 30)


def antebraco(s):
    """Antebraço e o braquial, que aparece por fora, logo acima do cotovelo."""
    fim = 0.70 + 0.07 * np.cos(2 * s.volta_antebraco)  # os tendões descem em pontas
    area = _faixa(s.no_antebraco, 0.05, fim, 0.02) * (1 - _degrau(s.raio_antebraco, 0.065, 0.075))
    return area, np.sin(s.volta_antebraco * 22)


def dorsal(s):
    """Leque da lombar até a axila, abrindo para o lado."""
    cintura, axila = s.quadril[2] + 0.10, s.ombro[2] - 0.055
    subida = np.clip((s.z - cintura) / (axila - cintura), 0, 1)
    largura = 0.030 + 0.22 * subida ** 0.8
    superior = s.ombro[2] - 0.135 + 0.55 * np.clip(s.x - 0.03, 0, 0.14)
    area = (_faixa(s.z, cintura, superior, 0.005) * _faixa(s.x, 0.006, largura, 0.005)
            * _degrau(s.y, -0.035, -0.027) * (1 - _degrau(s.peso_braco, 0.50, 0.62)))
    leque = np.arctan2(s.z - s.ombro[2], s.ombro[0] + 0.02 - s.x)
    return area, np.sin(leque * 90)


def trapezio_romboides(s):
    """Losango do pescoço até o meio das costas, com as pontas nos ombros."""
    ponta, base, pescoco = s.clavicula[2] + 0.005, s.ombro[2] - 0.225, s.clavicula[2] + 0.10
    abaixo = np.clip((s.z - base) / (ponta - base), 0, 1)
    acima = np.clip((pescoco - s.z) / (pescoco - ponta), 0, 1)
    largura = np.where(s.z < ponta, 0.150 * abaixo ** 0.9, 0.045 + 0.105 * acima ** 1.5)
    area = (_faixa(s.z, base, pescoco, 0.005) * _faixa(s.x, 0.004, largura, 0.005)
            * _degrau(s.normal_y + 0.35 * s.normal_z, 0.10, 0.22))
    return area, np.sin((s.z - 0.35 * s.x) * 420)


def _deltoide(s, centro, meia_largura):
    """Gomo do ombro em volta do braço; `centro` em radianos (0 = para a frente, + = para fora)."""
    volta = np.arctan2(s.para_cima, -s.radial_y)
    desvio = np.abs((volta - centro + np.pi) % (2 * np.pi) - np.pi)
    ponta = 0.50 - 0.16 * (desvio / meia_largura) ** 2
    area = (_faixa(s.no_braco, -0.30, ponta, 0.03) * (1 - _degrau(desvio, meia_largura - 0.06, meia_largura + 0.02))
            * _degrau(s.x, s.ombro[0] - 0.045, s.ombro[0] - 0.035))
    return area, np.sin(volta * 26)


def deltoide_lateral(s):
    return _deltoide(s, np.pi / 2, 0.62)


def deltoide_posterior(s):
    return _deltoide(s, np.pi * 0.90, 0.62)


def lombar(s):
    base, topo = s.quadril[2] + 0.035, s.ombro[2] - 0.215
    area = (_faixa(s.z, base, topo, 0.006) * _faixa(s.x, 0.006, 0.058 - 0.10 * np.clip(s.z - base - 0.08, 0, 0.2), 0.005)
            * _degrau(s.normal_y, 0.25, 0.40))
    return area, np.sin(s.x * 700)


def abdomen(s):
    """Reto abdominal, com as divisões entre os gomos."""
    base, topo = s.quadril[2] - 0.005, s.quadril[2] + 0.265
    altura = (s.z - base) / (topo - base)
    area = (_faixa(s.z, base, topo, 0.006) * _faixa(s.x, 0.004, 0.030 + 0.045 * np.clip(altura * 2, 0, 1), 0.005)
            * _degrau(-s.normal_y, 0.20, 0.35))
    for divisao in (0.45, 0.65, 0.84):
        area = area * _degrau(np.abs(altura - divisao), 0.008, 0.018)
    return area, np.zeros_like(s.x)


def quadriceps(s):
    area = _fuso(s.na_coxa, 0.55, 0.42, s.volta_coxa - 0.15, 1.45) * s.e_perna
    return area, np.sin(s.volta_coxa * 26 + s.na_coxa * 8)


def isquiotibiais(s):
    atras = np.pi - np.abs(s.volta_coxa)
    return _fuso(s.na_coxa, 0.61, 0.36, atras, 1.15) * s.e_perna, np.sin(atras * 26)


def gluteos(s):
    base, topo = s.quadril[2] - 0.105, s.quadril[2] + 0.085
    altura = (s.z - (base + topo) / 2) / ((topo - base) / 2)
    lado = (s.x - 0.092) / 0.088
    area = (1 - _degrau(np.abs(altura) ** 2.8 + np.abs(lado) ** 2.8, 0.92, 1.06)) * _degrau(s.y, 0.020, 0.032)
    return area, np.sin((s.z - 0.9 * s.x) * 330)


def panturrilha(s):
    """Os dois ventres do gastrocnêmio; o de dentro desce um pouco mais."""
    atras = np.pi - np.abs(s.volta_canela)
    fim = 0.36 + 0.03 * (s.volta_canela < 0)
    area = _fuso(s.na_canela, 0.29, fim - 0.05, atras, 1.35) * _degrau(np.abs(atras), 0.02, 0.06) * s.e_perna
    return area, np.sin(atras * 28)


def short(s):
    return _faixa(s.z, s.quadril[2] - 0.17, s.quadril[2] + 0.085, 0.002) * (1 - _degrau(s.x, 0.27, 0.275))


MASCARAS = {f.__name__: f for f in (
    peitoral, deltoide_anterior, triceps, biceps, antebraco, dorsal, trapezio_romboides,
    deltoide_lateral, deltoide_posterior, lombar, abdomen, quadriceps, isquiotibiais, gluteos, panturrilha)}


def _ler_malha(malha):
    dados = malha.data
    dados.calc_loop_triangles()
    n = len(dados.vertices)
    posicao, normal = np.empty(n * 3), np.empty(n * 3)
    dados.vertices.foreach_get("co", posicao)
    dados.vertices.foreach_get("normal", normal)
    braco = {g.index for g in malha.vertex_groups if g.name.startswith("upperarm")}
    peso = np.array([sum(g.weight for g in v.groups if g.group in braco) for v in dados.vertices])
    uv = np.empty(len(dados.loops) * 2)
    dados.uv_layers.active.data.foreach_get("uv", uv)
    cantos = np.array([t.loops[:] for t in dados.loop_triangles])
    vertices = np.array([t.vertices[:] for t in dados.loop_triangles])
    atributos = np.column_stack([posicao.reshape(-1, 3), normal.reshape(-1, 3), peso])
    return atributos[vertices], uv.reshape(-1, 2)[cantos]


def _projetar_na_textura(atributos, uvs):
    """Leva posição, normal e peso de cada triângulo para os pixels que ele ocupa."""
    lado = LADO_TEXTURA
    mapa = np.zeros((lado, lado, atributos.shape[2]))
    ocupado = np.zeros((lado, lado), bool)
    for valores, (a, b, c) in zip(atributos, uvs * lado - 0.5):
        area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(area) < 1e-9:
            continue
        x0, y0 = np.maximum(np.floor(np.min((a, b, c), 0)).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(np.max((a, b, c), 0)).astype(int), lado - 1)
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        p1 = ((gx - a[0]) * (c[1] - a[1]) - (gy - a[1]) * (c[0] - a[0])) / area
        p2 = ((b[0] - a[0]) * (gy - a[1]) - (b[1] - a[1]) * (gx - a[0])) / area
        dentro = (p1 >= -0.02) & (p2 >= -0.02) & (p1 + p2 <= 1.02)
        pesos = np.stack([1 - p1 - p2, p1, p2], -1)[dentro]
        mapa[gy[dentro], gx[dentro]] = pesos @ valores
        ocupado[gy[dentro], gx[dentro]] = True
    return mapa, ocupado


def _sangrar(cor, ocupado):
    for _ in range(SANGRIA):
        for eixo, passo in ((0, 1), (0, -1), (1, 1), (1, -1)):
            vizinho = np.roll(ocupado, passo, eixo) & ~ocupado
            cor[vizinho] = np.roll(cor, passo, eixo)[vizinho]
            ocupado = ocupado | vizinho


def _salvar(nome, cor, caminho):
    srgb = np.where(cor <= 0.0031308, cor * 12.92, 1.055 * np.maximum(cor, 1e-9) ** (1 / 2.4) - 0.055)
    pixels = np.ones((LADO_TEXTURA, LADO_TEXTURA, 4), np.float32)
    pixels[..., :3] = srgb
    imagem = bpy.data.images.new(nome, LADO_TEXTURA, LADO_TEXTURA)
    imagem.pixels.foreach_set(pixels.ravel())
    imagem.filepath_raw, imagem.file_format = str(caminho), "PNG"
    imagem.save()
    return imagem


def pintar(malha, esqueleto, principais, secundarios, pasta):
    """Grava corpo.png (sem destaque) e devolve a imagem com os músculos."""
    mapa, ocupado = _projetar_na_textura(*_ler_malha(malha))
    pontos = mapa[ocupado]
    superficie = Superficie(esqueleto, pontos[:, :3], pontos[:, 3:6], pontos[:, 6])

    def textura(nome, cores):
        completa = np.tile(np.array(PELE), (LADO_TEXTURA, LADO_TEXTURA, 1))
        completa[ocupado] = cores
        _sangrar(completa, ocupado)
        return _salvar(nome, completa, pasta / f"{nome}.png")

    cores = np.array(PELE) + short(superficie)[:, None] * (np.array(SHORT) - np.array(PELE))
    textura("corpo", cores)
    for codigos, destaque in ((secundarios, SECUNDARIO), (principais, PRINCIPAL)):
        for codigo in codigos:
            area, fibra = MASCARAS[codigo](superficie)
            tom = np.array(destaque) * (1 - FORCA_FIBRA * (0.5 + 0.5 * fibra))[:, None]
            cores = cores + area[:, None] * (tom - cores)
    return textura("musculos", cores)
