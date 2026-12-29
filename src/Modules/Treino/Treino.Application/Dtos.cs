using System.Text.Json;

namespace Treino.Application;

// ---- Entrada: criação de mesociclo (editor, importação da planilha e, no futuro, IA) ----

public record NovoMesociclo(
    int Numero,
    string Fase,
    int SemanasTotal,
    DateOnly DataInicio,
    string? Briefing,
    JsonElement? Metas,
    List<NovaSemana> Semanas,
    List<NovaSessao> Sessoes,
    string Origem = "manual");

public record NovaSemana(int Numero, string Tipo, string? Observacao);

/// <summary>Id informado = sessão existente (edição, RN-028); sem id = nova.</summary>
public record NovaSessao(string Nome, int? DiaSemanaSugerido, string? Observacao, List<NovoExercicioPrescrito> Exercicios, Guid? Id = null);

public record NovoExercicioPrescrito(
    Guid ExercicioId,
    string? GrupoSuperset,
    int? RepsMin,
    int? RepsMax,
    int? TempoMinSeg,
    int? TempoMaxSeg,
    int? DescansoSeg,
    string? LimiteEsforco,
    string? Observacao,
    Guid? SubstitutoId,
    List<NovaSerie> Series,
    Guid? Id = null);

public record NovaSerie(int Semana, int Numero, string? Tipo, decimal? CargaKg);

/// <summary>Edição do mesociclo (T08). O número não muda; a prescrição das semanas iniciadas é preservada (RN-028).</summary>
public record EdicaoMesocicloDto(
    string Fase,
    int SemanasTotal,
    DateOnly DataInicio,
    string? Briefing,
    JsonElement? Metas,
    List<NovaSemana> Semanas,
    List<NovaSessao> Sessoes,
    /// <summary>Versão que o editor abriu. Se o mesociclo mudou depois disso, a edição é recusada em vez de sobrescrever.</summary>
    int? Versao = null);

// ---- Saída ----

public record MesocicloResumoDto(Guid Id, int Numero, string Fase, int SemanasTotal, DateOnly DataInicio, string Status, int Versao, string Origem);

public record MesocicloCriadoDto(MesocicloResumoDto Mesociclo, IReadOnlyList<string> Avisos);

public record MesocicloDto(
    Guid Id,
    int Numero,
    string Fase,
    int SemanasTotal,
    DateOnly DataInicio,
    int? SemanaAtual,
    /// <summary>RN-028: semanas 1..N não podem ser editadas (0 = nenhuma).</summary>
    int UltimaSemanaTravada,
    string? Briefing,
    JsonElement? Metas,
    string EscalaEsforco,
    string Status,
    int Versao,
    IReadOnlyList<SemanaDto> Semanas,
    IReadOnlyList<SessaoDto> Sessoes);

public record SemanaDto(int Numero, string Tipo, string? Observacao);

public record SessaoDto(Guid Id, string Nome, int Ordem, int? DiaSemanaSugerido, string? Observacao, IReadOnlyList<ExercicioPrescritoDto> Exercicios);

public record ExercicioPrescritoDto(
    Guid Id,
    Guid ExercicioId,
    string Nome,
    string TipoEquipamento,
    string TipoMedida,
    int Ordem,
    string? GrupoSuperset,
    int? RepsMin,
    int? RepsMax,
    int? TempoMinSeg,
    int? TempoMaxSeg,
    int? DescansoSeg,
    string LimiteEsforco,
    string? Observacao,
    string? DicasTecnicas,
    Guid? SubstitutoId,
    IReadOnlyList<SubstitutoDto> Substitutos,
    IReadOnlyList<string> Alertas,
    IReadOnlyList<SeriePrescritaDto> Series);

/// <summary>Opção de troca na execução (T04, RN-041). Vai no cache do mesociclo para funcionar offline.</summary>
public record SubstitutoDto(Guid Id, string Nome, string TipoEquipamento, string TipoMedida);

public record SeriePrescritaDto(Guid Id, int Semana, int Numero, string Tipo, string IntensidadeTipo, decimal? CargaKg);

public class ErroValidacao(string mensagem) : Exception(mensagem);
