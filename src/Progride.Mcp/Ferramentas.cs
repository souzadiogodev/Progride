using System.Runtime.Versioning;
using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Progride.Mcp;

public sealed record SessaoRascunho(
    [property: Description("Nome da sessão, ex.: Push")] string Nome,
    List<ExercicioRascunho> Exercicios,
    [property: Description("1 = segunda … 7 = domingo; vazio se não houver dia fixo")] int? DiaSemanaSugerido = null,
    string? Observacao = null);

public sealed record ExercicioRascunho(
    [property: Description("Id vindo de iniciar_acompanhamento ou buscar_exercicios")] Guid ExercicioId,
    [property: Description("Séries por semana normal, de 1 a 10")] int Series,
    int? RepsMin = null,
    int? RepsMax = null,
    [property: Description("Só para exercício por tempo")] int? TempoMinSeg = null,
    int? TempoMaxSeg = null,
    int? DescansoSeg = null,
    [property: Description("pode_no_talo, ultima_no_talo ou parar_no_apertado")] string? LimiteEsforco = null,
    [property: Description("Mesma letra nos exercícios feitos em superset")] string? GrupoSuperset = null,
    string? Observacao = null,
    Guid? SubstitutoId = null);

/// <summary>Ferramentas do personal com IA (ADR-012, RN-076 a RN-079).</summary>
[SupportedOSPlatform("windows")]
[McpServerToolType]
internal sealed class Ferramentas(ClienteApi api)
{
    private const int DiasDeTreinoRecente = 14;
    private const int AvaliacoesNaAbertura = 2;
    private const int ExerciciosNaBusca = 20;
    private static readonly JsonSerializerOptions Formato = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [McpServerTool(Name = "iniciar_acompanhamento", Title = "Iniciar acompanhamento")]
    [Description("Comece toda conversa por aqui. Devolve o roteiro a seguir, a ficha do atleta, os últimos diários, o mesociclo ativo e o que merece atenção.")]
    public Task<string> IniciarAsync(CancellationToken ct) => ResponderAsync(async () =>
    {
        // Primeiro sozinha: valida a sessão antes de abrir vários pedidos.
        var eu = await api.ObterAsync("eu", ct);
        var consentiu = (bool?)eu?["consentiuSaude"] ?? false;
        var memoria = await api.EnviarAsync("ia/acompanhamentos", null, ct);

        var dados = api.ObterAsync("eu/dados", ct);
        var ativo = api.ObterAsync("mesociclos/ativo", ct);
        var treinados = api.ObterAsync("treino/evolucao", ct);
        var mapa = api.ObterAsync("treino/evolucao/mapa-muscular", ct);
        var pendente = api.ObterAsync("progressao/pendente", ct);
        var recentes = api.ObterAsync($"treino/execucoes/recentes?dias={DiasDeTreinoRecente}", ct);
        // RN-079: dado de saúde nem é buscado sem consentimento.
        var restricoes = consentiu ? api.ObterAsync("restricoes", ct) : Task.FromResult<JsonNode?>(null);
        var avaliacoes = consentiu ? api.ObterAsync("avaliacoes", ct) : Task.FromResult<JsonNode?>(null);
        await Task.WhenAll(dados, ativo, treinados, mapa, pendente, recentes, restricoes, avaliacoes);

        return new JsonObject
        {
            ["roteiro"] = Roteiro.Texto,
            ["memoria"] = memoria,
            ["consentimentoSaude"] = consentiu,
            ["atleta"] = Resumos.Atleta(await dados),
            ["mesocicloAtivo"] = Resumos.Mesociclo(await ativo, consentiu),
            ["exerciciosEstagnados"] = Resumos.Estagnados(await treinados),
            ["musculosDaSemana"] = Resumos.Musculos(await mapa),
            ["cargasParaRevisarNoApp"] = await pendente,
            ["treinosRecentes"] = Resumos.Treinos(await recentes, await ativo, await treinados),
            ["restricoesAtivas"] = Resumos.Restricoes(await restricoes),
            ["ultimasAvaliacoes"] = Resumos.Primeiros(await avaliacoes, AvaliacoesNaAbertura),
        };
    });

    [McpServerTool(Name = "historico_exercicio", Title = "Histórico de um exercício", ReadOnly = true)]
    [Description("Evolução de um exercício em todos os mesociclos: carga máxima, força estimada, volume e séries por treino, com deload marcado.")]
    public Task<string> HistoricoAsync([Description("Id do exercício")] Guid exercicioId, CancellationToken ct) => ResponderAsync(async () =>
        await api.ObterAsync($"treino/evolucao/{exercicioId}", ct) ?? new JsonObject { ["aviso"] = "O atleta ainda não registrou este exercício." });

    [McpServerTool(Name = "buscar_exercicios", Title = "Buscar exercícios", ReadOnly = true)]
    [Description("Procura exercícios do catálogo pelo nome, já sem os que o atleta não faz. Traz músculos e ids dos substitutos.")]
    public Task<string> BuscarAsync([Description("Parte do nome; vazio lista os primeiros")] string? busca = null, CancellationToken ct = default) => ResponderAsync(async () =>
        Resumos.Catalogo(await api.ObterAsync($"catalogo/exercicios?busca={Uri.EscapeDataString(busca ?? "")}", ct), ExerciciosNaBusca));

    [McpServerTool(Name = "criar_rascunho_mesociclo", Title = "Criar rascunho de mesociclo", Destructive = false)]
    [Description("Cria um mesociclo novo como RASCUNHO, só depois de o atleta concordar. Mande o treino completo. Não há campo de carga: o app usa a última carga real de cada exercício. O treino atual não muda.")]
    public Task<string> CriarRascunhoAsync(
        [Description("hipertrofia, secar, manutencao ou forca")] string fase,
        [Description("De 1 a 16")] int semanasTotal,
        [Description("Por que este treino, em uma ou duas frases")] string motivo,
        List<SessaoRascunho> sessoes,
        [Description("Números das semanas de deload; vazio se não houver")] List<int>? semanasDeload = null,
        [Description("AAAA-MM-DD; vazio começa quando o mesociclo ativo terminar")] DateOnly? dataInicio = null,
        CancellationToken ct = default) => ResponderAsync(() =>
        api.EnviarAsync("ia/rascunhos", new { fase, semanasTotal, dataInicio, motivo, semanasDeload, sessoes }, ct));

    [McpServerTool(Name = "encerrar_acompanhamento", Title = "Encerrar acompanhamento", Destructive = false)]
    [Description("Chame antes de se despedir. Grava o diário da conversa e a ficha reescrita; a ficha anterior fica guardada.")]
    public Task<string> EncerrarAsync(
        [Description("acompanhamentoId devolvido por iniciar_acompanhamento")] Guid acompanhamentoId,
        [Description("O que foi conversado, combinado e o que conferir na próxima. Até 2000 caracteres")] string diario,
        [Description("A ficha inteira reescrita, até 3000 caracteres")] string ficha,
        CancellationToken ct) => ResponderAsync(() =>
        api.EnviarAsync($"ia/acompanhamentos/{acompanhamentoId}/encerrar", new { diario, ficha }, ct));

    private static async Task<string> ResponderAsync(Func<Task<JsonNode>> acao)
    {
        try { return (await acao()).ToJsonString(Formato); }
        catch (ErroApi e) { throw new McpException(e.Message); }
    }
}
