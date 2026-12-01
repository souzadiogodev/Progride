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

public record NovaSessao(string Nome, int? DiaSemanaSugerido, string? Observacao, List<NovoExercicioPrescrito> Exercicios);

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
    List<NovaSerie> Series);

public record NovaSerie(int Semana, int Numero, string? Tipo, decimal? CargaKg);

// ---- Saída ----

public record MesocicloResumoDto(Guid Id, int Numero, string Fase, int SemanasTotal, DateOnly DataInicio, string Status, int Versao);

public record MesocicloCriadoDto(MesocicloResumoDto Mesociclo, IReadOnlyList<string> Avisos);

public record MesocicloDto(
    Guid Id,
    int Numero,
    string Fase,
    int SemanasTotal,
    DateOnly DataInicio,
    int? SemanaAtual,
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
    IReadOnlyList<string> Alertas,
    IReadOnlyList<SeriePrescritaDto> Series);

public record SeriePrescritaDto(Guid Id, int Semana, int Numero, string Tipo, string IntensidadeTipo, decimal? CargaKg);

public class ErroValidacao(string mensagem) : Exception(mensagem);
