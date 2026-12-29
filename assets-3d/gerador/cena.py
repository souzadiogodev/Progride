"""Luz, fundo, câmeras, render e exportação."""
import math

import bpy
from mathutils import Matrix, Vector

QUADROS_POR_SEGUNDO = 30
FUNDO = (0.0, 0.0, 0.0)
AZIMUTE_PADRAO = math.radians(-127)  # câmera em que as luzes foram ajustadas


def limpar():
    bpy.ops.wm.read_homefile(use_empty=True)
    cena = bpy.context.scene
    cena.render.fps = QUADROS_POR_SEGUNDO
    return cena


def material_corpo(imagem):
    mat = bpy.data.materials.new("Corpo")
    mat.use_nodes = True
    nos = mat.node_tree
    bsdf = next(n for n in nos.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 0.5
    cor = nos.nodes.new("ShaderNodeTexImage")
    cor.image = imagem
    nos.links.new(cor.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def _luz(nome, energia, tamanho, posicao, alvo, cor=(1, 1, 1)):
    dados = bpy.data.lights.new(nome, "AREA")
    dados.energy, dados.size, dados.color = energia, tamanho, cor
    obj = bpy.data.objects.new(nome, dados)
    obj.location = posicao
    obj.rotation_euler = (Vector(alvo) - obj.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(obj)


def iluminar(alvo, camera_em):
    """Fundo escuro com contraluz (doc 02). As luzes giram com a câmera, para o lado filmado ficar claro."""
    mundo = bpy.data.worlds.new("Mundo")
    bpy.context.scene.world = mundo
    mundo.use_nodes = True
    no = next(n for n in mundo.node_tree.nodes if n.type == "BACKGROUND")
    no.inputs["Color"].default_value = (*FUNDO, 1)
    a = Vector(alvo)
    para_camera = Vector(camera_em) - a
    giro = Matrix.Rotation(math.atan2(para_camera.y, para_camera.x) - AZIMUTE_PADRAO, 3, "Z")
    _luz("Principal", 125, 1.6, a + giro @ Vector((-2.0, -2.0, 1.9)), a)
    _luz("Preenchimento", 40, 2.5, a + giro @ Vector((2.6, -1.2, 1.2)), a, (0.85, 0.92, 1))
    _luz("Contraluz", 130, 1.0, a + giro @ Vector((1.4, 2.4, 1.9)), a, (0.8, 0.9, 1))
    _luz("Topo", 45, 2.0, a + Vector((0, 0, 2.6)), a)

    bpy.ops.mesh.primitive_plane_add(size=200)
    chao = bpy.context.object
    chao.name = "Chao"
    mat = bpy.data.materials.new("Chao")
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (0.03, 0.032, 0.037, 1)
    bsdf.inputs["Roughness"].default_value = 0.7
    chao.data.materials.append(mat)


def camera(nome, posicao, alvo, lente=50):
    dados = bpy.data.cameras.new(nome)
    dados.lens = lente
    dados.clip_start = 0.02
    obj = bpy.data.objects.new(nome, dados)
    obj.location = posicao
    obj.rotation_euler = (Vector(alvo) - obj.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(obj)
    return obj


def configurar_render(largura, altura, amostras):
    r = bpy.context.scene.render
    r.engine = "BLENDER_EEVEE"
    r.resolution_x, r.resolution_y, r.resolution_percentage = largura, altura, 100
    bpy.context.scene.eevee.taa_render_samples = amostras
    bpy.context.scene.view_settings.view_transform = "Standard"


def foto(cam, quadro, caminho):
    cena = bpy.context.scene
    cena.camera = cam
    cena.frame_set(quadro)
    cena.render.image_settings.file_format = "PNG"
    cena.render.filepath = str(caminho)
    bpy.ops.render.render(write_still=True)


def video(cam, caminho):
    cena = bpy.context.scene
    cena.camera = cam
    imagem = cena.render.image_settings
    if hasattr(imagem, "media_type"):
        imagem.media_type = "VIDEO"
    imagem.file_format = "FFMPEG"
    f = cena.render.ffmpeg
    f.format, f.codec, f.constant_rate_factor, f.gopsize = "MPEG4", "H264", "MEDIUM", 30
    cena.render.filepath = str(caminho)
    bpy.ops.render.render(animation=True)
    if hasattr(imagem, "media_type"):
        imagem.media_type = "IMAGE"


def exportar_glb(objetos, caminho):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objetos:
        obj.select_set(True)
    bpy.ops.export_scene.gltf(
        filepath=str(caminho), export_format="GLB", use_selection=True, export_animations=True,
        export_animation_mode="SCENE", export_yup=True)
