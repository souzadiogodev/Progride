"""Gera a animação de um exercício.

blender -b -noaudio --python-exit-code 1 -P assets-3d/gerador/gerar.py -- <exercicio> [fotos|video|glb ...]
"""
import importlib
import json
import re
import sys
from pathlib import Path

PASTA = Path(__file__).resolve().parent
sys.path[:0] = [str(PASTA), str(PASTA / "exercicios"), str(PASTA / "familias")]

import bpy  # noqa: E402

import cena  # noqa: E402
import manequim  # noqa: E402
import musculos  # noqa: E402
from pose import Pose  # noqa: E402

SAIDA = PASTA.parent / "saida"
ERRO_MAXIMO_PUNHO = 0.003  # metros
GIRO_MAXIMO = 9  # graus por quadro


CATALOGO = PASTA.parents[1] / "src/Modules/Catalogo/Catalogo.Domain/CatalogoOficial.cs"
FAMILIAS = ("empurrar", "bracos", "puxar", "pernas", "maquinas_de_perna", "solo")


def musculos_do_catalogo(codigo):
    """(principais, secundários) do catálogo do app, para o vídeo e a tela nunca discordarem."""
    linha = re.search(rf'new\("{codigo}", .*', CATALOGO.read_text(encoding="utf-8")).group()
    principais, secundarios = re.findall(r"\[(.*?)\]", linha)[:2]
    return tuple(re.findall(r'"(\w+)"', principais)), tuple(re.findall(r'"(\w+)"', secundarios))


def carregar(codigo):
    """(ritmo, função que cria a animação). Procura nas famílias e depois nos módulos próprios."""
    for familia in FAMILIAS:
        exercicios = importlib.import_module(familia).EXERCICIOS
        if codigo in exercicios:
            classe, ritmo, opcoes = exercicios[codigo]
            return ritmo, lambda malha, pose: classe(malha, pose, ritmo, **opcoes)
    modulo = importlib.import_module(codigo)
    return modulo.RITMO, modulo.Animacao


def montar(codigo, ritmo, criar, destino):
    c = cena.limpar()
    destino.mkdir(parents=True, exist_ok=True)
    malha, esqueleto = manequim.criar()
    textura = musculos.pintar(malha, esqueleto, *musculos_do_catalogo(codigo), destino)
    malha.data.materials.clear()
    malha.data.materials.append(cena.material_corpo(textura))
    animacao = criar(malha, Pose(esqueleto))

    c.frame_start, c.frame_end = 0, round(ritmo.duracao() * cena.QUADROS_POR_SEGUNDO)
    pior = max(animacao.quadro(q, q / cena.QUADROS_POR_SEGUNDO) for q in range(c.frame_end + 1))
    print(f"MEDIDA erro do punho: {pior * 1000:.1f} mm")
    giro, osso, quadro = animacao.maior_giro
    print(f"MEDIDA maior giro entre quadros: {giro:.1f}° ({osso}, quadro {quadro})")
    if giro > GIRO_MAXIMO:
        print("AVISO há um tranco no movimento")
    if pior > ERRO_MAXIMO_PUNHO:
        print("AVISO a mão não alcança a barra em algum quadro")
    return malha, esqueleto, animacao


def vista_do_glb(posicao, alvo, _lente):
    """Câmera do vídeo no sistema do GLB, que usa Y para cima."""
    x, y, z = (a - b for a, b in zip(posicao, alvo))
    return {"alvo": [alvo[0], alvo[2], -alvo[1]], "afastamento": [x, z, -y]}


def principal():
    codigo, *etapas = sys.argv[sys.argv.index("--") + 1:]
    etapas = etapas or ["fotos"]
    ritmo, criar = carregar(codigo)
    destino = SAIDA / codigo
    malha, esqueleto, animacao = montar(codigo, ritmo, criar, destino)

    if "glb" in etapas:
        cena.exportar_glb([malha, esqueleto, *animacao.objetos()], destino / f"{codigo}.glb")

    posicao, alvo, _ = animacao.cameras()["principal"]
    vistas = {n: vista_do_glb(*animacao.cameras()[c]) for n, c in (("geral", "principal"), ("frente", "frente"))}
    (destino / "vista.json").write_text(json.dumps(vistas))

    cameras = {n: cena.camera(n, *dados) for n, dados in animacao.cameras().items()}
    cena.iluminar(alvo, posicao)
    fundo = round(ritmo.ida * cena.QUADROS_POR_SEGUNDO)
    if "rascunho" in etapas:
        cena.configurar_render(400, 400, 8)
        for nome in ("principal", "lado"):
            for rotulo, quadro in (("inicio", 0), ("fim", fundo)):
                cena.foto(cameras[nome], quadro, destino / f"r_{nome}_{rotulo}.png")
    if "fotos" in etapas:
        cena.configurar_render(640, 640, 16)
        for nome, cam in cameras.items():
            for rotulo, quadro in (("inicio", 0), ("meio", fundo // 2), ("fim", fundo)):
                cena.foto(cam, quadro, destino / f"{nome}_{rotulo}.png")
    if "video" in etapas:
        cena.configurar_render(720, 720, 64)
        bpy.context.scene.frame_end -= 1  # o último quadro repete o primeiro
        cena.video(cameras["principal"], destino / f"{codigo}.mp4")


principal()
