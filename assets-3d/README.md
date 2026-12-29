# Animações 3D

As animações são geradas por script no Blender, sem captura de movimento (ADR-011).

## Preparar (uma vez)
1. Blender 5.3 ou mais novo.
2. Extensão do manequim: `blender --online-mode --command extension sync` e depois
   `blender --online-mode --command extension install mpfb --enable`.
3. Visualizador: `npm install` em `assets-3d/visualizador`.

## Gerar e conferir
```
blender -b -noaudio --python-exit-code 1 -P assets-3d/gerador/gerar.py -- supino_reto_barra fotos glb video
cd assets-3d/visualizador && npm run montar -- supino_reto_barra
```
Os arquivos saem em `assets-3d/saida/<exercicio>/` (fora do git). Abra `ver.html` para girar e conferir.
`npm run revisao` monta `saida/revisao.html`, com todos os vídeos e botões para aprovar ou pedir correção.
A etapa `rascunho` gera só 4 imagens pequenas: use para acertar a pose.

O gerador avisa (`AVISO`) se a mão não alcança a barra ou se há um tranco entre dois quadros.
Os músculos destacados são lidos do `CatalogoOficial.cs`.
O exercício só entra no catálogo depois da aprovação humana (RN-096C).

## Organização
| Arquivo | Papel |
|---|---|
| `gerador/manequim.py` | Corpo e esqueleto |
| `gerador/pose.py` | Braços, pernas e dedos |
| `gerador/movimento.py` | Ritmo, pegada e medidas comuns aos exercícios |
| `gerador/pele.py` | Pele deformada, para encostar o corpo no equipamento |
| `gerador/musculos.py` | Destaque dos músculos |
| `gerador/equipamentos.py` | Barra, halter, polia, bancos e peças de máquina |
| `gerador/cena.py` | Luz, câmera, render e exportação |
| `gerador/corda.py` | Corda de polia |
| `gerador/familias/` | Exercícios agrupados por movimento; cada arquivo termina com a lista `EXERCICIOS` |
| `gerador/exercicios/` | Os três primeiros, com módulo próprio |

Exercício novo: acrescente uma linha em `EXERCICIOS` da família parecida, ou uma classe nova com `montar` e `posicionar`.

O GLB traz uma animação para o corpo e outra por equipamento: o app precisa tocar todas juntas.

## Licenças
Manequim do MakeHuman: CC0. A extensão MPFB (GPL) só roda na produção e não vai para o app.
Equipamentos e movimentos são próprios. Não usar arquivos do Mixamo nem do openGym.

## Destaque dos músculos
Os músculos vão na textura do GLB. `corpo.png` é a mesma pele sem destaque, igual em todos os exercícios:
para desligar o destaque, o app troca uma textura pela outra.

## Levar para o app

Em `visualizador/`: `npm run aprovar -- <codigo ...>` registra a aprovação humana em `aprovadas.json` (RN-096C) e
`npm run publicar` copia para `app/public/animacoes`. Animação gerada de novo perde a aprovação até ser revista.
