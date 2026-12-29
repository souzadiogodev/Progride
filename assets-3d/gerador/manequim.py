"""Manequim do MakeHuman (CC0), gerado pela extensão MPFB e enxugado para o app."""
import importlib
import sys

import addon_utils
import bmesh
import bpy

PROPORCOES = {"gender": 1.0, "age": 0.5, "muscle": 0.9, "weight": 0.5, "proportions": 0.85}


def _servico(modulo, nome):
    # O caminho do módulo muda conforme o repositório de onde a extensão foi instalada.
    for carregado in list(sys.modules):
        if carregado.endswith(modulo):
            return getattr(importlib.import_module(carregado), nome)
    raise RuntimeError(f"MPFB não encontrado ({modulo}). Veja assets-3d/README.md.")


def _ativar_mpfb():
    for modulo in addon_utils.modules():
        if modulo.__name__.endswith(".mpfb"):
            addon_utils.enable(modulo.__name__)


def criar():
    """Devolve (malha, esqueleto) em pé, de frente para -Y, com os pés no chão."""
    _ativar_mpfb()
    humano = _servico("mpfb.services.humanservice", "HumanService")
    alvos = _servico("mpfb.services.targetservice", "TargetService")
    propriedades = _servico("mpfb.entities.objectproperties", "HumanObjectProperties")

    malha = humano.create_human()
    for nome, valor in PROPORCOES.items():
        propriedades.set_value(nome, valor, entity_reference=malha)
    alvos.reapply_macro_details(malha)
    esqueleto = humano.add_builtin_rig(malha, "default")
    malha.name, esqueleto.name = "Manequim", "Esqueleto"

    _aplicar_formas(malha)
    _remover_auxiliares(malha)
    _remover_ossos_do_rosto(malha, esqueleto)
    for face in malha.data.polygons:
        face.use_smooth = True
    return malha, esqueleto


def _aplicar_formas(malha):
    bpy.context.view_layer.objects.active = malha
    malha.shape_key_add(name="final", from_mix=True)
    finais = [p.co.copy() for p in malha.data.shape_keys.key_blocks["final"].data]
    malha.shape_key_clear()
    for vertice, posicao in zip(malha.data.vertices, finais):
        vertice.co = posicao


def _remover_auxiliares(malha):
    """A malha base traz moldes de roupa e cubos de junta que não fazem parte do corpo."""
    corpo = malha.vertex_groups["body"].index
    descartar = [v.index for v in malha.data.vertices if all(g.group != corpo for g in v.groups)]
    bm = bmesh.new()
    bm.from_mesh(malha.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in descartar], context="VERTS")
    bm.to_mesh(malha.data)
    bm.free()
    for modificador in [m for m in malha.modifiers if m.type == "MASK"]:
        malha.modifiers.remove(modificador)


def _remover_ossos_do_rosto(malha, esqueleto):
    """O rosto não se mexe: o peso vai para a cabeça e o arquivo fica menor."""
    ossos = esqueleto.data.bones
    rosto = {o.name for o in ossos["head"].children_recursive}
    nomes = {g.index: g.name for g in malha.vertex_groups}
    cabeca = malha.vertex_groups["head"]
    for vertice in malha.data.vertices:
        peso = sum(g.weight for g in vertice.groups if nomes[g.group] in rosto)
        if peso:
            cabeca.add([vertice.index], peso, "ADD")

    manter = {o.name for o in ossos} - rosto
    for grupo in [g for g in malha.vertex_groups if g.name not in manter]:
        malha.vertex_groups.remove(grupo)

    bpy.context.view_layer.objects.active = esqueleto
    bpy.ops.object.mode_set(mode="EDIT")
    for nome in rosto:
        esqueleto.data.edit_bones.remove(esqueleto.data.edit_bones[nome])
    bpy.ops.object.mode_set(mode="OBJECT")
