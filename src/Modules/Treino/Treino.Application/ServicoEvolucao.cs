using Catalogo.Application;
using Treino.Domain;

namespace Treino.Application;

public record ExercicioTreinadoDto(Guid ExercicioId, string Nome, int Sessoes, DateTimeOffset UltimaEm, bool Estagnado);

public record SerieEvolucaoDto(int NumeroSerie, decimal? CargaKg, int? Reps, int? TempoSeg, string? EsforcoValor);

/// <summary>Um ponto do gráfico. Medida que não se aplica (ex.: carga na prancha) vem nula.</summary>
public record PontoEvolucaoDto(
    Guid SessaoExecutadaId, DateTimeOffset Data, int MesocicloNumero, int SemanaNumero, bool Deload,
    decimal? CargaMaxKg, decimal? ForcaEstimadaKg, decimal? VolumeKg, int? RepsMax, int? TempoMaxSeg,
    IReadOnlyList<SerieEvolucaoDto> Series);

public record EvolucaoExercicioDto(Guid ExercicioId, string Nome, bool Estagnado, IReadOnlyList<PontoEvolucaoDto> Pontos);

/// <summary>Série que conta para a evolução, com o contexto da sessão em que foi feita.</summary>
public record SerieDaEvolucao(
    Guid ExercicioId, Guid SessaoExecutadaId, DateTimeOffset IniciadaEm, int MesocicloNumero, string Fase, int SemanaNumero, bool Deload,
    int NumeroSerie, decimal? CargaKg, int? Reps, int? TempoSeg, string? EsforcoValor);

public record SeriesDoExercicio(Guid ExercicioId, int Series);

/// <summary>
/// RN-056: só séries realizadas do cliente, com a correção no lugar da original e sem aquecimento,
/// de todos os mesociclos, pelo exercício realmente feito.
/// </summary>
public interface IRepositorioEvolucao
{
    /// <summary>Sem exercício, as de todos.</summary>
    Task<List<SerieDaEvolucao>> SeriesAsync(Guid clienteId, Guid? exercicioId, CancellationToken ct);
    Task<List<SeriesDoExercicio>> SeriesDaSemanaAsync(Guid clienteId, Guid mesocicloId, int semana, CancellationToken ct);
}

/// <summary>T10: evolução por exercício, atravessando os mesociclos (RN-056).</summary>
public class ServicoEvolucao(IRepositorioEvolucao repo, IConsultaCatalogo catalogo)
{
    private const string SemNome = "Exercício fora do catálogo";

    /// <summary>Exercícios já treinados, do mais recente ao mais antigo.</summary>
    public async Task<IReadOnlyList<ExercicioTreinadoDto>> ExerciciosAsync(Guid clienteId, CancellationToken ct)
    {
        var porExercicio = (await repo.SeriesAsync(clienteId, null, ct)).ToLookup(s => s.ExercicioId);
        var nomes = await catalogo.ObterAsync(porExercicio.Select(g => g.Key), ct);
        return porExercicio
            .Select(g => (Id: g.Key, Treinos: Treinos(g)))
            .Select(x => new ExercicioTreinadoDto(x.Id, nomes.GetValueOrDefault(x.Id)?.Nome ?? SemNome, x.Treinos.Count,
                x.Treinos[^1].Ponto.Data, Estagnado(x.Treinos)))
            .OrderByDescending(t => t.UltimaEm).ThenBy(t => t.Nome)
            .ToList();
    }

    /// <summary>Um ponto por sessão, em ordem de data. Null quando o cliente nunca fez o exercício.</summary>
    public async Task<EvolucaoExercicioDto?> DoExercicioAsync(Guid clienteId, Guid exercicioId, CancellationToken ct)
    {
        var series = await repo.SeriesAsync(clienteId, exercicioId, ct);
        if (series.Count == 0) return null;
        var nomes = await catalogo.ObterAsync([exercicioId], ct);
        var treinos = Treinos(series);
        return new EvolucaoExercicioDto(exercicioId, nomes.GetValueOrDefault(exercicioId)?.Nome ?? SemNome, Estagnado(treinos), treinos.Select(t => t.Ponto).ToList());
    }

    private static List<(PontoEvolucaoDto Ponto, string Fase)> Treinos(IEnumerable<SerieDaEvolucao> series) =>
        series.GroupBy(s => s.SessaoExecutadaId).Select(g => (Ponto: ParaPonto(g), g.First().Fase)).OrderBy(t => t.Ponto.Data).ToList();

    private static bool Estagnado(List<(PontoEvolucaoDto Ponto, string Fase)> treinos) => Estagnacao.Detectar(treinos
        .Select(t => new ResultadoDoTreino(t.Ponto.ForcaEstimadaKg ?? t.Ponto.TempoMaxSeg ?? t.Ponto.RepsMax ?? 0, t.Ponto.Deload, t.Fase)).ToList());

    private static PontoEvolucaoDto ParaPonto(IGrouping<Guid, SerieDaEvolucao> sessao)
    {
        var primeira = sessao.First();
        // Série com zero repetição é tentativa que falhou: não vira carga máxima nem recorde.
        var comCarga = sessao.Where(s => s is { CargaKg: > 0, Reps: > 0 }).Select(s => (Carga: s.CargaKg!.Value, Reps: s.Reps!.Value)).ToList();
        return new PontoEvolucaoDto(
            sessao.Key, primeira.IniciadaEm, primeira.MesocicloNumero, primeira.SemanaNumero, primeira.Deload,
            comCarga.Count == 0 ? null : comCarga.Max(s => s.Carga),
            comCarga.Count == 0 ? null : comCarga.Max(s => ForcaEstimada.Calcular(s.Carga, s.Reps)),
            comCarga.Count == 0 ? null : comCarga.Sum(s => s.Carga * s.Reps),
            sessao.Max(s => s.Reps),
            sessao.Max(s => s.TempoSeg),
            sessao.OrderBy(s => s.NumeroSerie).Select(s => new SerieEvolucaoDto(s.NumeroSerie, s.CargaKg, s.Reps, s.TempoSeg, s.EsforcoValor)).ToList());
    }
}
