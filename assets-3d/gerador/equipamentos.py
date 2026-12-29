"""Equipamentos de academia montados com formas simples."""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

RAIO_BARRA = 0.014
RAIO_LUVA = 0.025
COMPRIMENTO_BARRA = 2.0
INICIO_LUVA = 0.655


def material(nome, cor, metal=0.0, aspereza=0.5):
    mat = bpy.data.materials.get(nome) or bpy.data.materials.new(nome)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*cor, 1)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = aspereza
    return mat


def aco():
    return material("Aco", (0.62, 0.64, 0.67), 1.0, 0.28)


def ferro():
    return material("Ferro", (0.035, 0.037, 0.042), 0.2, 0.45)


def estofado():
    return material("Estofado", (0.03, 0.032, 0.038), 0.0, 0.6)


def _objeto(nome, montar, mat):
    dados = bpy.data.meshes.new(nome)
    bm = bmesh.new()
    montar(bm)
    bm.to_mesh(dados)
    bm.free()
    dados.materials.append(mat)
    obj = bpy.data.objects.new(nome, dados)
    bpy.context.collection.objects.link(obj)
    return obj


def cilindro(nome, raio, comprimento, centro_x, mat, lados=32, chanfro=0.0):
    """Cilindro deitado no eixo X."""
    def montar(bm):
        giro = Matrix.Translation((centro_x, 0, 0)) @ Matrix.Rotation(math.pi / 2, 4, "Y")
        bmesh.ops.create_cone(bm, cap_ends=True, segments=lados, radius1=raio, radius2=raio,
                              depth=comprimento, matrix=giro)
        if chanfro:
            bordas = [e for e in bm.edges if abs(e.verts[0].co.x - e.verts[1].co.x) < 1e-6]
            bmesh.ops.bevel(bm, geom=bordas, offset=chanfro, segments=2, affect="EDGES")
        for face in bm.faces:
            face.smooth = len(face.verts) == 4
    return _objeto(nome, montar, mat)


def bloco(nome, tamanho, centro, mat, chanfro=0.0):
    def montar(bm):
        bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation(centro) @ Matrix.Diagonal((*tamanho, 1)))
        if chanfro:
            bmesh.ops.bevel(bm, geom=bm.edges[:], offset=chanfro, segments=3, affect="EDGES")
    return _objeto(nome, montar, mat)


def juntar(nome, partes):
    bpy.ops.object.select_all(action="DESELECT")
    for parte in partes:
        parte.select_set(True)
    bpy.context.view_layer.objects.active = partes[0]
    bpy.ops.object.join()
    partes[0].name = nome
    return partes[0]


def barra_com_anilhas(anilhas=((0.225, 0.035), (0.16, 0.025)), comprimento=COMPRIMENTO_BARRA,
                      inicio_luva=INICIO_LUVA):
    """Barra no eixo X, com a origem no centro. Anilhas: (raio, espessura) de dentro para fora."""
    partes = [cilindro("Eixo", RAIO_BARRA, inicio_luva * 2, 0, aco(), 20)]
    luva = comprimento / 2 - inicio_luva
    for lado in (-1, 1):
        partes.append(cilindro("Luva", RAIO_LUVA, luva, lado * (inicio_luva + luva / 2), aco(), 24))
        x = inicio_luva + 0.012
        partes.append(cilindro("Colar", 0.036, 0.014, lado * (x - 0.006), aco(), 24))
        for raio, espessura in anilhas:
            partes.append(cilindro("Anilha", raio, espessura, lado * (x + espessura / 2), ferro(), 48, 0.006))
            x += espessura + 0.002
    return movel(juntar("Barra", partes))


def movel(obj):
    obj.rotation_mode = "QUATERNION"
    return obj


class Puxador:
    """Máquina de puxada: barra, cabo que acompanha a barra e pilha de pesos que sobe junto."""

    PLACAS, PLACAS_USADAS, ALTURA_PLACA = 14, 6, 0.045
    ALTURA_POLIA = 2.32
    BASE_PILHA = 0.12
    MEIA_COLUNA = 0.24

    def __init__(self, alto, altura_assento, y_quadril, coxa):
        self.alto = alto.copy()
        self.polia = Vector((0, alto.y, self.ALTURA_POLIA))
        self.y_coluna = y_quadril - 0.95
        self.barra, self.cabo = self._barra(), self._cabo()
        self.pilha = self._placas("Pilha", self.PLACAS - self.PLACAS_USADAS, self.PLACAS)
        self.moveis = [self.barra, self.cabo, self.pilha]
        self.fixos = [self._estrutura(altura_assento, y_quadril, coxa)]
        self.mover(alto)

    def _barra(self):
        partes = [cilindro("Eixo", RAIO_BARRA, 1.06, 0, aco(), 20)]
        for lado in (-1, 1):
            ponta = cilindro("Ponta", RAIO_BARRA, 0.16, lado * 0.08, aco(), 20)
            ponta.matrix_world = Matrix.Translation((lado * 0.525, 0, 0)) @ Matrix.Rotation(lado * math.radians(28), 4, "Y")
            partes.append(ponta)
        partes.append(bloco("Engate", (0.03, 0.022, 0.07), (0, 0, 0.035), aco(), 0.004))
        return movel(juntar("Barra", partes))

    def _cabo(self):
        def montar(bm):
            bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.004, radius2=0.004, depth=1,
                                  matrix=Matrix.Translation((0, 0, -0.5)))
        cabo = _objeto("Cabo", montar, ferro())
        cabo.location = self.polia
        return movel(cabo)

    def _placas(self, nome, de, ate):
        """As placas usadas são as de cima; a contagem vem de baixo."""
        partes = [bloco("Placa", (0.34, 0.12, self.ALTURA_PLACA - 0.005),
                        (0, self.y_coluna, self.BASE_PILHA + (i + 0.5) * self.ALTURA_PLACA), ferro(), 0.004)
                  for i in range(de, ate)]
        return movel(juntar(nome, partes))

    def _estrutura(self, altura_assento, y_quadril, coxa):
        y, topo = self.y_coluna, self.ALTURA_POLIA + 0.10
        partes = [self._placas("Resto", 0, self.PLACAS - self.PLACAS_USADAS)]
        for lado in (-1, 1):
            x = lado * self.MEIA_COLUNA
            partes.append(bloco("Coluna", (0.06, 0.08, topo), (x, y, topo / 2), ferro(), 0.006))
            partes.append(bloco("Guia", (0.012, 0.012, topo - 0.1), (lado * 0.12, y, topo / 2), aco()))
            partes.append(bloco("Pe", (0.07, 0.55, 0.05), (x, y + 0.12, 0.025), ferro(), 0.008))
        partes.append(bloco("Topo", (self.MEIA_COLUNA * 2 + 0.06, 0.08, 0.07), (0, y, topo), ferro(), 0.006))
        braco = self.polia.y - y + 0.10
        partes.append(bloco("Braco", (0.06, braco, 0.07), (0, y + braco / 2, topo), ferro(), 0.006))
        partes.append(cilindro("Polia", 0.05, 0.025, 0, aco(), 28))
        partes[-1].location = self.polia + Vector((0, 0.05, 0.02))
        partes.append(bloco("Trilho", (0.07, y_quadril - y + 0.15, 0.05), (0, (y_quadril + y + 0.15) / 2, 0.06), ferro(), 0.006))
        partes.append(bloco("Assento", (0.34, 0.36, 0.07), (0, y_quadril - 0.03, altura_assento - 0.035), estofado(), 0.018))
        altura = altura_assento - 0.07
        partes.append(bloco("Pedestal", (0.07, 0.07, altura - 0.06), (0, y_quadril - 0.03, 0.06 + (altura - 0.06) / 2), ferro(), 0.006))
        y_rolo, z_rolo = coxa
        partes.append(cilindro("Rolo", 0.055, 0.56, 0, estofado(), 32, 0.012))
        partes[-1].location = (0, y_rolo, z_rolo + 0.050)
        haste = y_rolo - y
        partes.append(bloco("Haste", (0.045, haste, 0.045), (0, y + haste / 2, z_rolo + 0.050), ferro(), 0.005))
        partes.append(bloco("Suporte", (self.MEIA_COLUNA * 2, 0.04, 0.045), (0, y + 0.06, z_rolo + 0.050), ferro(), 0.005))
        return juntar("Maquina", partes)

    def mover(self, barra):
        self.barra.location = barra
        engate = barra + Vector((0, 0, 0.07))
        reta = engate - self.polia
        self.cabo.rotation_quaternion = Vector((0, 0, -1)).rotation_difference(reta)
        self.cabo.scale = (1, 1, reta.length)
        inicial = (self.alto + Vector((0, 0, 0.07)) - self.polia).length
        self.pilha.location.z = reta.length - inicial


def banco_supino(altura, y_quadril, y_cabeca, y_suporte):
    """Banco reto com os suportes da barra atrás da cabeça."""
    comprimento = y_cabeca - y_quadril
    meio = (y_cabeca + y_quadril) / 2
    partes = [bloco("Assento", (0.29, comprimento, 0.075), (0, meio, altura - 0.0375), estofado(), 0.018),
              bloco("Trilho", (0.07, comprimento * 0.9, 0.05), (0, meio, altura - 0.10), ferro(), 0.006)]
    for y in (y_quadril + 0.14, y_cabeca - 0.12):
        partes.append(bloco("Pe", (0.06, 0.06, altura - 0.12), (0, y, (altura - 0.12) / 2), ferro(), 0.006))
        partes.append(bloco("Base", (0.46, 0.07, 0.04), (0, y, 0.02), ferro(), 0.008))
    topo = altura + 0.47
    for lado in (-1, 1):
        x = lado * 0.56
        partes.append(bloco("Coluna", (0.055, 0.055, topo), (x, y_suporte, topo / 2), ferro(), 0.006))
        partes.append(bloco("Gancho", (0.05, 0.10, 0.02), (x, y_suporte - 0.05, topo - 0.05), aco(), 0.004))
        partes.append(bloco("Trava", (0.05, 0.015, 0.05), (x, y_suporte - 0.095, topo - 0.03), aco(), 0.004))
        partes.append(bloco("Sapata", (0.07, 0.50, 0.04), (x, y_suporte - 0.08, 0.02), ferro(), 0.008))
    partes.append(bloco("Travessa", (1.12, 0.05, 0.05), (0, y_suporte, 0.18), ferro(), 0.006))
    return juntar("Banco", partes)


# --- peças genéricas

RAIO_HALTER = 0.015
RAIO_CORDA = 0.014


def corda_trancada():
    return material("CordaTrancada", (0.16, 0.15, 0.135), 0.0, 0.85)


def borracha():
    return material("Borracha", (0.02, 0.02, 0.022), 0.0, 0.7)


def apagar(objeto):
    bpy.data.objects.remove(objeto, do_unlink=True)


def trecho_trancado(comprimento, voltas):
    """Três cordões torcidos ao longo de +X. Com voltas múltiplas de 1/3, os trechos emendam sem falha."""
    lados, aneis = 24, max(4, round(voltas * 15))

    def montar(bm):
        linhas = []
        for i in range(aneis + 1):
            t = i / aneis
            linha = []
            for j in range(lados):
                a = 2 * math.pi * j / lados
                raio = RAIO_CORDA * (0.80 + 0.22 * abs(math.cos(1.5 * (a - 2 * math.pi * voltas * t))))
                linha.append(bm.verts.new((t * comprimento, raio * math.cos(a), raio * math.sin(a))))
            linhas.append(linha)
        for de, ate in zip(linhas, linhas[1:]):
            for j in range(lados):
                k = (j + 1) % lados
                bm.faces.new((de[j], de[k], ate[k], ate[j])).smooth = True
        bm.faces.new(linhas[0][::-1])
        bm.faces.new(linhas[-1])
    return _objeto("Corda", montar, corda_trancada())


def _entre(a, b):
    a, b = Vector(a), Vector(b)
    return Matrix.Translation((a + b) / 2) @ Vector((0, 0, 1)).rotation_difference(b - a).to_matrix().to_4x4(), (b - a).length


def tubo(a, b, raio, mat=None, lados=20):
    matriz, comprimento = _entre(a, b)

    def montar(bm):
        bmesh.ops.create_cone(bm, cap_ends=True, segments=lados, radius1=raio, radius2=raio, depth=comprimento, matrix=matriz)
        for face in bm.faces:
            face.smooth = len(face.verts) == 4
    return _objeto("Tubo", montar, mat or ferro())


def viga(a, b, largura=0.06, altura=0.06, mat=None):
    matriz, comprimento = _entre(a, b)

    def montar(bm):
        bmesh.ops.create_cube(bm, size=1, matrix=matriz @ Matrix.Diagonal((largura, altura, comprimento, 1)))
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.005, segments=2, affect="EDGES")
    return _objeto("Viga", montar, mat or ferro())


def almofada(centro, ao_longo, normal, largura, comprimento, espessura=0.07):
    """Estofado com o centro da superfície em `centro`, virada para `normal`."""
    u, n = Vector(ao_longo).normalized(), Vector(normal).normalized()
    matriz = Matrix((u.cross(n), u, n)).transposed().to_4x4()
    matriz.translation = Vector(centro) - n * espessura / 2

    def montar(bm):
        bmesh.ops.create_cube(bm, size=1, matrix=matriz @ Matrix.Diagonal((largura, comprimento, espessura, 1)))
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.018, segments=3, affect="EDGES")
    return _objeto("Almofada", montar, estofado())


def rolo(centro, comprimento, raio=0.045):
    c, meio = Vector(centro), Vector((comprimento / 2, 0, 0))
    return tubo(c - meio, c + meio, raio, estofado(), 28)


def halter(raio_cabeca=0.052):
    partes = [cilindro("Cabo", RAIO_HALTER, 0.15, 0, aco(), 20)]
    for lado in (-1, 1):
        partes.append(cilindro("Cabeca", raio_cabeca, 0.075, lado * 0.105, ferro(), 28, 0.007))
    return movel(juntar("Halter", partes))


def puxador_reto(meia_largura=0.25):
    return movel(juntar("Barra", [cilindro("Eixo", RAIO_BARRA, meia_largura * 2, 0, aco(), 20)]))


def puxador_neutro(meia_largura):
    """Duas pegadas paralelas, uma em cada lado, ao longo de Y. O engate do cabo fica em +Z."""
    partes = []
    for lado in (-1, 1):
        x = lado * meia_largura
        partes.append(tubo((x, -0.07, 0), (x, 0.07, 0), RAIO_BARRA, aco()))
        for ponta in (-0.065, 0.065):
            partes.append(tubo((x, ponta, 0), (0, 0, 0.13), 0.007, aco()))
    return movel(juntar("Triangulo", partes))


def ponta_de_corda():
    """Trecho da corda dentro da mão, no eixo X, com a bola na ponta de baixo (+X)."""
    trecho = trecho_trancado(0.145, 5 / 3)
    trecho.data.transform(Matrix.Translation((-0.078, 0, 0)))
    return movel(juntar("Corda", [trecho, cilindro("Bola", 0.027, 0.045, 0.080, borracha(), 28, 0.012),
                                 cilindro("Gola", 0.019, 0.014, 0.054, borracha(), 24, 0.003)]))


def engate_da_corda():
    """Peça de metal onde as duas pontas da corda se juntam; +Z aponta para o cabo."""
    return movel(juntar("Engate", [cilindro("Luva", 0.021, 0.052, 0, aco(), 28, 0.004), tubo((0, 0, 0.012), (0, 0, 0.055), 0.008, aco())]))


def pegador():
    """Pegador de crossover: cabo no eixo X."""
    return movel(juntar("Pegador", [cilindro("Cabo", RAIO_BARRA, 0.13, 0, ferro(), 18)]))


class Cabo:
    def __init__(self, raio=0.004):
        def montar(bm):
            bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=raio, radius2=raio, depth=1,
                                  matrix=Matrix.Translation((0, 0, 0.5)))
        self.objeto = movel(_objeto("Cabo", montar, ferro()))

    def ligar(self, a, b):
        reta = Vector(b) - Vector(a)
        self.objeto.location = a
        self.objeto.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(reta)
        self.objeto.scale = (1, 1, reta.length)


class Torre:
    """Coluna de polia com pilha de pesos. `frente` é o lado (em Y) para onde o cabo sai."""

    PLACAS, USADAS, ALTURA_PLACA, BASE = 13, 5, 0.045, 0.12
    ALTURA = 2.25

    def __init__(self, y, altura_polia, frente=1, x=0.0):
        self.polia = Vector((x, y + frente * 0.13, altura_polia))
        self.cabo, self.inicial = Cabo(), None
        self.pilha = movel(self._placas(x, y, self.PLACAS - self.USADAS, self.PLACAS))
        partes = [self._placas(x, y, 0, self.PLACAS - self.USADAS)]
        for lado in (-1, 1):
            partes.append(viga((x + lado * 0.22, y, 0), (x + lado * 0.22, y, self.ALTURA), 0.05, 0.07))
            partes.append(tubo((x + lado * 0.11, y, 0.05), (x + lado * 0.11, y, self.ALTURA), 0.007, aco(), 10))
            partes.append(viga((x + lado * 0.22, y - 0.22, 0.025), (x + lado * 0.22, y + 0.22, 0.025), 0.07, 0.05))
        for z in (0.06, self.ALTURA):
            partes.append(viga((x - 0.25, y, z), (x + 0.25, y, z), 0.05, 0.05))
        partes.append(viga((x - 0.22, y + frente * 0.05, altura_polia), (x + 0.22, y + frente * 0.05, altura_polia), 0.05, 0.04))
        partes.append(tubo(self.polia + Vector((-0.014, -frente * 0.02, 0)), self.polia + Vector((0.014, -frente * 0.02, 0)), 0.042, aco(), 24))
        self.estrutura = juntar("Torre", partes)
        self.moveis = [self.cabo.objeto, self.pilha]

    def _placas(self, x, y, de, ate):
        return juntar("Placas", [bloco("Placa", (0.32, 0.11, self.ALTURA_PLACA - 0.005),
                                       (x, y, self.BASE + (i + 0.5) * self.ALTURA_PLACA), ferro(), 0.004)
                                 for i in range(de, ate)])

    def puxar(self, ponto):
        self.cabo.ligar(self.polia, ponto)
        comprimento = (Vector(ponto) - self.polia).length
        if self.inicial is None:
            self.inicial = comprimento
        self.pilha.location.z = comprimento - self.inicial


class Alavanca:
    """Braço de máquina que gira num eixo X. As peças são montadas na posição inicial, no mundo."""

    def __init__(self, pivo, partes):
        self.pivo = Vector(pivo)
        obj = juntar("Alavanca", partes)
        obj.data.transform(Matrix.Translation(-self.pivo) @ obj.matrix_basis)
        obj.matrix_basis = Matrix.Translation(self.pivo)
        self.objeto = movel(obj)

    def girar(self, angulo):
        self.objeto.rotation_quaternion = (math.cos(angulo / 2), math.sin(angulo / 2), 0, 0)

    def ponto(self, inicial, angulo):
        return self.pivo + Matrix.Rotation(angulo, 3, "X") @ (Vector(inicial) - self.pivo)
