using System.Text.Json.Nodes;

namespace Progride.Mcp;

/// <summary>
/// Escolhe o que vai para a IA: só o necessário para a conversa e nada que identifique a pessoa (RN-076).
/// </summary>
internal static class Resumos
{
    private static IEnumerable<JsonNode> Itens(JsonNode? lista) => (lista as JsonArray ?? []).OfType<JsonNode>();
    private static JsonArray Lista(IEnumerable<JsonNode?> itens) => new([.. itens]);
    private static JsonNode? Campo(JsonNode? origem, string nome) => origem?[nome]?.DeepClone();

    private static JsonObject Copiar(JsonNode origem, params string[] campos) =>
        new(campos.Select(c => KeyValuePair.Create(c, Campo(origem, c))));

    public static JsonNode? Primeiros(JsonNode? lista, int quantos) => lista is null ? null : Lista(Itens(lista).Take(quantos).Select(x => x.DeepClone()));

    /// <summary>Sem data de nascimento.</summary>
    public static JsonNode? Atleta(JsonNode? dados) => dados is null ? null : Copiar(dados, "objetivo", "experiencia", "diasPorSemana", "sexo");

    public static JsonNode? Mesociclo(JsonNode? m, bool consentiuSaude)
    {
        if (m is null) return null;
        var semana = (int?)m["semanaAtual"] ?? 1;
        var resumo = Copiar(m, "numero", "fase", "semanasTotal", "dataInicio", "semanaAtual", "briefing", "semanas");
        resumo["sessoes"] = Lista(Itens(m["sessoes"]).Select(s =>
        {
            var sessao = Copiar(s, "nome", "diaSemanaSugerido", "observacao");
            sessao["exercicios"] = Lista(Itens(s["exercicios"]).Select(e => Exercicio(e, semana, consentiuSaude)));
            return sessao;
        }));
        return resumo;
    }

    private static JsonObject Exercicio(JsonNode e, int semana, bool consentiuSaude)
    {
        var resumo = Copiar(e, "exercicioId", "nome", "grupoSuperset", "repsMin", "repsMax", "tempoMinSeg", "tempoMaxSeg", "descansoSeg", "limiteEsforco", "observacao", "substitutoId");
        resumo["cargasDaSemana"] = Lista(Itens(e["series"]).Where(x => (int?)x["semana"] == semana).Select(x => Campo(x, "cargaKg")));
        // O alerta é o texto da restrição: dado de saúde (RN-079).
        if (consentiuSaude && Itens(e["alertas"]).Any()) resumo["alertas"] = Campo(e, "alertas");
        return resumo;
    }

    public static JsonNode Estagnados(JsonNode? treinados) =>
        Lista(Itens(treinados).Where(t => (bool?)t["estagnado"] == true).Select(t => Copiar(t, "exercicioId", "nome", "sessoes", "ultimaEm")));

    public static JsonNode? Musculos(JsonNode? mapa) => mapa is null ? null : new JsonObject
    {
        ["semana"] = Campo(mapa, "semana"),
        ["seriesPorGrupo"] = new JsonObject(Itens(mapa["grupos"]).Select(g => KeyValuePair.Create((string)g["nome"]!, Campo(g, "series")))),
    };

    public static JsonNode Treinos(JsonNode? recentes, JsonNode? mesociclo, JsonNode? treinados)
    {
        var sessoes = Itens(mesociclo?["sessoes"]).ToDictionary(s => (string)s["id"]!, s => (string)s["nome"]!);
        var nomes = Itens(treinados).ToDictionary(t => (string)t["exercicioId"]!, t => (string)t["nome"]!);
        return Lista(Itens(recentes).Select(r => new JsonObject
        {
            ["data"] = Campo(r["sessao"], "iniciadaEm"),
            ["sessao"] = sessoes.GetValueOrDefault((string)r["sessao"]!["sessaoId"]!, "(outro mesociclo)"),
            ["semana"] = Campo(r["sessao"], "semanaNumero"),
            ["status"] = Campo(r["sessao"], "status"),
            ["exercicios"] = new JsonObject(Itens(r["series"]).GroupBy(s => (string)s["exercicioId"]!)
                .Select(g => KeyValuePair.Create<string, JsonNode?>(nomes.GetValueOrDefault(g.Key, g.Key), string.Join(" | ", g.Select(Serie))))),
        }));
    }

    /// <summary>"40 kg x 10 (apertado)"; série pulada vem sem o motivo, que pode citar dor.</summary>
    private static string Serie(JsonNode s)
    {
        if ((string?)s["status"] != "realizada") return "não feita";
        var feito = s["tempoSeg"] is { } tempo ? $"{tempo} s" : $"{s["reps"]} reps";
        return $"{(s["cargaKg"] is { } kg ? $"{kg} kg x " : "")}{feito} ({s["esforcoValor"]})";
    }

    public static JsonNode? Restricoes(JsonNode? restricoes) => restricoes is null ? null :
        Lista(Itens(restricoes).Where(r => (string?)r["status"] == "ativa").Select(r => Copiar(r, "descricao", "regiao", "orientacao", "inicioEm")));

    public static JsonNode Catalogo(JsonNode? exercicios, int limite)
    {
        var todos = Itens(exercicios).ToList();
        static JsonArray Nomes(JsonNode? grupos) => Lista(Itens(grupos).Select(g => Campo(g, "nome")));
        return new JsonObject
        {
            ["encontrados"] = todos.Count,
            ["exercicios"] = Lista(todos.Take(limite).Select(e =>
            {
                var resumo = Copiar(e, "id", "nome", "tipoEquipamento", "tipoMedida", "dicasTecnicas", "substitutos");
                resumo["principais"] = Nomes(e["principais"]);
                resumo["secundarios"] = Nomes(e["secundarios"]);
                return resumo;
            })),
        };
    }
}
