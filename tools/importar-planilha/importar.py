"""
Importa a planilha de treino (formato "Treino_<nome>_Mes<N>.xlsx") para o Progride.

Uso único na F1 (roadmap M1): lê as abas "Como usar" e "Semana XX", monta o mesociclo
e envia para a API. Também cadastra a restrição do peito e o exercício evitado
(elevação pélvica), que estão descritos na planilha/CLAUDE.md.

    pip install openpyxl
    python importar.py caminho/da/planilha.xlsx --api http://localhost:8080 --email voce@email.com
    python importar.py planilha.xlsx --simular        # só mostra o JSON, não envia

A senha é pedida no terminal (ou lida de PROGRIDE_SENHA).
"""

import argparse
import getpass
import json
import os
import re
import sys
import unicodedata
import urllib.error
import urllib.request

import openpyxl

# Nome na planilha -> nome no catálogo oficial do Progride
NOMES = {
    "supino reto com barra": "Supino reto com barra",
    "desenvolvimento com halteres": "Desenvolvimento com halteres",
    "supino inclinado com halteres": "Supino inclinado com halteres",
    "elevacao lateral": "Elevação lateral",
    "triceps na polia (corda)": "Tríceps na polia (corda)",
    "triceps frances": "Tríceps francês",
    "puxada frontal": "Puxada frontal",
    "remada curvada com barra": "Remada curvada com barra",
    "remada baixa na polia": "Remada baixa na polia",
    "face pull": "Face pull",
    "rosca direta": "Rosca direta",
    "rosca martelo": "Rosca martelo",
    "agachamento livre": "Agachamento livre",
    "leg press": "Leg press",
    "levantamento terra romeno": "Levantamento terra romeno",
    "cadeira flexora": "Cadeira flexora",
    "panturrilha em pe": "Panturrilha em pé",
    "supino inclinado com barra": "Supino inclinado com barra",
    "puxada pegada neutra": "Puxada pegada neutra",
    "desenvolvimento na maquina": "Desenvolvimento na máquina",
    "remada unilateral com halter": "Remada unilateral com halter",
    "crossover / crucifixo / peck deck": "Crossover / crucifixo / peck deck",
    "rosca (biceps) - superserie": "Rosca (bíceps) na polia",
    "triceps a escolha - superserie": "Tríceps à escolha",
    "agachamento hack ou bulgaro": "Agachamento hack ou búlgaro",
    "hiperextensao / pull-through na polia": "Hiperextensão / pull-through na polia",
    "cadeira extensora": "Cadeira extensora",
    "mesa flexora": "Mesa flexora",
    "panturrilha sentado": "Panturrilha sentado",
    "prancha": "Prancha",
    "elevacao de pernas": "Elevação de pernas",
}

DIAS = {"SEGUNDA": 1, "TERCA": 2, "QUARTA": 3, "QUINTA": 4, "SEXTA": 5, "SABADO": 6, "DOMINGO": 7}

SESSOES = {"PUSH": "Push", "PULL": "Pull", "PERNAS": "Pernas", "UPPER": "Upper", "LOWER + CORE": "Lower + Core"}

# RN-026: multiarticulares grandes param no apertado na fase secar (a planilha pede isso também para o supino)
GRANDES = {"Supino reto com barra", "Agachamento livre", "Levantamento terra romeno", "Remada curvada com barra"}

SUBSTITUTOS = {"Supino reto com barra": "Supino na máquina"}

# Série mais leve que isso em relação à maior carga anterior = back-off (ex.: 22/24/26/16)
LIMIAR_BACK_OFF = 0.75


def normalizar(texto):
    sem_acento = unicodedata.normalize("NFKD", str(texto)).encode("ascii", "ignore").decode()
    return re.sub(r"\s+", " ", sem_acento).strip().lower()


def numero(valor):
    if valor is None:
        return None
    if isinstance(valor, (int, float)):
        return float(valor)
    texto = str(valor).strip().replace(",", ".")
    if texto in ("", "-"):
        return None
    return float(texto)


def faixa(texto):
    """'6-8' -> (6, 8); '15' -> (15, 15); '45-60 seg' -> segundos."""
    t = str(texto).strip().lower()
    segundos = "seg" in t
    nums = [int(n) for n in re.findall(r"\d+", t)]
    if not nums:
        raise ValueError(f"Faixa inválida: {texto!r}")
    minimo, maximo = nums[0], nums[-1]
    return minimo, maximo, segundos


def limite_esforco(nome, observacao):
    obs = normalizar(observacao or "")
    if "pare no apertado" in obs or nome in GRANDES:
        return "parar_no_apertado"
    if "talo na ultima serie" in obs:
        return "ultima_no_talo"
    return "pode_no_talo"


def ler_briefing(planilha):
    aba = planilha["Como usar"]
    linhas = [str(r[0]).strip() for r in aba.iter_rows(values_only=True) if r and r[0]]
    return "\n".join(linhas)


def ler_semanas(planilha):
    abas = [a for a in planilha.worksheets if a.title.lower().startswith("semana")]
    abas.sort(key=lambda a: int(re.findall(r"\d+", a.title)[0]))
    semanas = []
    for indice, aba in enumerate(abas, start=1):
        linhas = [r for r in aba.iter_rows(values_only=True) if any(c is not None for c in r)]
        titulo = str(linhas[0][0])
        observacao = str(linhas[1][0]).strip() if len(linhas) > 1 and linhas[1][0] else None
        sessoes, atual = [], None
        for r in linhas[2:]:
            primeira = str(r[0]).strip() if r[0] is not None else ""
            cabecalho = re.match(r"^([A-ZÇ]+)\s*-\s*(.+?)(\s*\(.*\))?$", primeira)
            if cabecalho and normalizar(cabecalho.group(1)).upper() in DIAS:
                chave = cabecalho.group(2).strip().upper()
                atual = {"dia": DIAS[normalizar(cabecalho.group(1)).upper()], "nome": SESSOES.get(chave, chave.title()), "exercicios": []}
                sessoes.append(atual)
                continue
            if primeira.lower() == "exercicio" or atual is None:
                continue
            series = int(r[1])
            atual["exercicios"].append({
                "nome": primeira,
                "series": series,
                "reps": r[2],
                "cargas": [numero(c) for c in r[3:7]][:series],
                "observacao": r[9],
            })
        semanas.append({
            "numero": indice,
            "global": int(re.findall(r"\d+", aba.title)[0]),
            "tipo": "deload" if "DELOAD" in titulo.upper() else "normal",
            "observacao": observacao,
            "sessoes": sessoes,
        })
    return semanas


def montar_mesociclo(planilha, ids, numero_meso, fase, data_inicio):
    semanas = ler_semanas(planilha)
    referencia = next((s for s in semanas if s["tipo"] == "normal"), semanas[0])

    sessoes = []
    for s_ref in referencia["sessoes"]:
        exercicios = []
        for pos, e_ref in enumerate(s_ref["exercicios"]):
            nome_catalogo = NOMES.get(normalizar(e_ref["nome"]))
            if not nome_catalogo:
                sys.exit(f"Exercício sem correspondência no catálogo: {e_ref['nome']!r}. Adicione em NOMES.")
            minimo, maximo, segundos = faixa(e_ref["reps"])
            series = []
            for semana in semanas:
                sessao = next(x for x in semana["sessoes"] if x["nome"] == s_ref["nome"])
                e_sem = sessao["exercicios"][pos]
                if normalizar(e_sem["nome"]) != normalizar(e_ref["nome"]):
                    sys.exit(f"Semana {semana['global']}: ordem diferente em {s_ref['nome']} ({e_sem['nome']}).")
                maior = 0
                for n in range(1, e_sem["series"] + 1):
                    carga = e_sem["cargas"][n - 1] if n - 1 < len(e_sem["cargas"]) else None
                    tipo = "trabalho"
                    if carga is not None and n > 1 and maior and carga < maior * LIMIAR_BACK_OFF:
                        tipo = "back_off"
                    if carga is not None:
                        maior = max(maior, carga)
                    series.append({"semana": semana["numero"], "numero": n, "tipo": tipo, "cargaKg": carga})

            substituto = SUBSTITUTOS.get(nome_catalogo)
            exercicios.append({
                "exercicioId": ids[nome_catalogo],
                "grupoSuperset": "A" if "superserie" in normalizar(e_ref["nome"]) else None,
                "repsMin": None if segundos else minimo,
                "repsMax": None if segundos else maximo,
                "tempoMinSeg": minimo if segundos else None,
                "tempoMaxSeg": maximo if segundos else None,
                "descansoSeg": None,
                "limiteEsforco": limite_esforco(nome_catalogo, e_ref["observacao"]),
                "observacao": e_ref["observacao"],
                "substitutoId": ids[substituto] if substituto else None,
                "series": series,
            })
        sessoes.append({"nome": s_ref["nome"], "diaSemanaSugerido": s_ref["dia"], "observacao": None, "exercicios": exercicios})

    primeira, ultima = semanas[0]["global"], semanas[-1]["global"]
    return {
        "numero": numero_meso,
        "fase": fase,
        "semanasTotal": len(semanas),
        "dataInicio": data_inicio,
        "briefing": ler_briefing(planilha) + f"\n\n(Semanas {primeira} a {ultima} da planilha original.)",
        # RN-029: metas copiadas da aba "Como usar"
        "metas": {
            "cardio": {"vezesSemana": "2-3", "duracaoMin": "25-40", "zona": 2, "quando": "Depois do Push, Pull ou Upper, ou sábado. Nunca antes de perna."},
            "passosDia": {"min": 8000, "max": 10000},
            "kcalDia": {"min": 2100, "max": 2200},
            "proteinaGDia": 150,
        },
        "semanas": [{"numero": s["numero"], "tipo": s["tipo"], "observacao": f"Semana {s['global']}: {s['observacao']}"} for s in semanas],
        "sessoes": sessoes,
        "origem": "manual",
    }


class Api:
    def __init__(self, base):
        self.base = base.rstrip("/")
        self.token = None

    def chamar(self, metodo, caminho, corpo=None):
        dados = json.dumps(corpo).encode() if corpo is not None else None
        req = urllib.request.Request(self.base + caminho, data=dados, method=metodo)
        req.add_header("Content-Type", "application/json")
        if self.token:
            req.add_header("Authorization", f"Bearer {self.token}")
        try:
            with urllib.request.urlopen(req) as resp:
                texto = resp.read().decode()
                return json.loads(texto) if texto else None
        except urllib.error.HTTPError as e:
            detalhe = e.read().decode()
            try:
                detalhe = json.loads(detalhe).get("detail") or detalhe
            except ValueError:
                pass
            sys.exit(f"Erro {e.code} em {metodo} {caminho}: {detalhe}")


def main():
    sys.stdout.reconfigure(encoding="utf-8")  # console do Windows usa cp1252 por padrão
    sys.stderr.reconfigure(encoding="utf-8")
    p = argparse.ArgumentParser(description="Importa a planilha de treino para o Progride.")
    p.add_argument("planilha")
    p.add_argument("--api", default="http://localhost:8080")
    p.add_argument("--email")
    p.add_argument("--numero", type=int, help="Número do mesociclo (padrão: tirado do nome do arquivo, ex.: Mes4 -> 4)")
    p.add_argument("--fase", default="secar")
    p.add_argument("--data-inicio", default="2026-11-16", help="Segunda-feira da primeira semana (AAAA-MM-DD)")
    p.add_argument("--simular", action="store_true", help="Só imprime o JSON; não envia nada")
    a = p.parse_args()

    numero_meso = a.numero or int(re.search(r"mes\s*(\d+)", normalizar(os.path.basename(a.planilha))).group(1))
    planilha = openpyxl.load_workbook(a.planilha, data_only=True)

    if a.simular:
        ids = {nome: f"<{nome}>" for nome in set(NOMES.values()) | set(SUBSTITUTOS.values())}
        print(json.dumps(montar_mesociclo(planilha, ids, numero_meso, a.fase, a.data_inicio), ensure_ascii=False, indent=2))
        return

    if not a.email:
        sys.exit("Informe --email.")
    senha = os.environ.get("PROGRIDE_SENHA") or getpass.getpass("Senha: ")

    api = Api(a.api)
    api.token = api.chamar("POST", "/auth/login", {"email": a.email, "senha": senha, "dispositivo": "importador"})["accessToken"]

    catalogo = api.chamar("GET", "/catalogo/exercicios")
    ids = {e["nome"]: e["id"] for e in catalogo}
    faltando = (set(NOMES.values()) | set(SUBSTITUTOS.values())) - ids.keys()
    if faltando:
        sys.exit(f"Exercícios não encontrados no catálogo: {sorted(faltando)}")

    # RN-014: elevação pélvica é exercício evitado
    api.chamar("PUT", f"/academia/exercicios-evitados/{ids['Elevação pélvica (hip thrust)']}", {"motivo": "Exercício evitado."})

    # RN-050: pontada no peitoral direito (aba "Como usar")
    grupos = {g["nome"]: g["id"] for g in api.chamar("GET", "/catalogo/grupos-musculares")}
    restricoes = api.chamar("GET", "/restricoes/")
    descricao = "Pontada no peitoral direito"
    if not any(r["descricao"] == descricao and r["status"] == "ativa" for r in restricoes):
        api.chamar("POST", "/restricoes/", {
            "grupoMuscularId": grupos["Peitoral maior"],
            "regiao": "superior",
            "descricao": descricao,
            "orientacao": "Se a pontada voltar no treino, pare o exercício de peito na hora.",
        })

    criado = api.chamar("POST", "/mesociclos/", montar_mesociclo(planilha, ids, numero_meso, a.fase, a.data_inicio))
    meso = criado["mesociclo"]
    api.chamar("POST", f"/mesociclos/{meso['id']}/ativar")

    print(f"Mesociclo {meso['numero']} importado e ativado ({meso['semanasTotal']} semanas, início {meso['dataInicio']}).")
    for aviso in criado["avisos"]:
        print("  aviso:", aviso)


if __name__ == "__main__":
    main()
