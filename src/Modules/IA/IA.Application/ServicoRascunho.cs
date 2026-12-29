using Treino.Application;
using Treino.Domain;

namespace IA.Application;

/// <summary>Treino proposto pelo personal. Não tem campo de carga: ela vem do histórico (RN-078).</summary>
public record PedidoRascunho(string Fase, int SemanasTotal, DateOnly? DataInicio, string? Motivo, List<int>? SemanasDeload, List<SessaoProposta>? Sessoes);
public record SessaoProposta(string Nome, int? DiaSemanaSugerido, string? Observacao, List<ExercicioProposto>? Exercicios);
public record ExercicioProposto(
    Guid ExercicioId, int Series, int? RepsMin, int? RepsMax, int? TempoMinSeg, int? TempoMaxSeg, int? DescansoSeg,
    string? LimiteEsforco, string? GrupoSuperset, string? Observacao, Guid? SubstitutoId);

/// <summary>RN-070: o personal com IA só cria rascunho; ativar é decisão do atleta, no app.</summary>
public class ServicoRascunho(ServicoMesociclos mesociclos, ITreinoParaProgressao treino, ServicoEvolucao evolucao, TimeProvider relogio)
{
    public const int SeriesMax = 10;
    public const int ExerciciosMax = 100;
    private const int DiasPorSemana = 7;

    public async Task<MesocicloCriadoDto> CriarAsync(Guid usuarioId, PedidoRascunho p, CancellationToken ct)
    {
        // Antes de montar as séries: o resto da validação é a mesma do editor, no Treino.
        if (p.SemanasTotal is < Mesociclo.SemanasMin or > Mesociclo.SemanasMax)
            throw new ErroValidacao($"O mesociclo deve ter de {Mesociclo.SemanasMin} a {Mesociclo.SemanasMax} semanas.");
        var propostos = (p.Sessoes ?? []).SelectMany(s => s.Exercicios ?? []).ToList();
        if (propostos.Count == 0) throw new ErroValidacao("O rascunho precisa de pelo menos uma sessão com exercícios.");
        if (propostos.Count > ExerciciosMax) throw new ErroValidacao($"O rascunho pode ter no máximo {ExerciciosMax} exercícios.");
        if (propostos.Any(e => e.Series is < 1 or > SeriesMax)) throw new ErroValidacao($"Cada exercício deve ter de 1 a {SeriesMax} séries.");
        var deload = (p.SemanasDeload ?? []).ToHashSet();

        var cargas = await UltimasCargasAsync(usuarioId, propostos.Select(e => e.ExercicioId).Distinct(), ct);
        var sessoes = p.Sessoes!.Select(s => new NovaSessao(s.Nome, s.DiaSemanaSugerido, s.Observacao, (s.Exercicios ?? []).Select(e =>
            new NovoExercicioPrescrito(e.ExercicioId, e.GrupoSuperset, e.RepsMin, e.RepsMax, e.TempoMinSeg, e.TempoMaxSeg, e.DescansoSeg,
                e.LimiteEsforco, e.Observacao, e.SubstitutoId, Series(e, p.SemanasTotal, deload, cargas.GetValueOrDefault(e.ExercicioId)))).ToList())).ToList();

        var criado = await treino.CriarAsync(usuarioId, new NovoMesociclo(
            await treino.ProximoNumeroAsync(usuarioId, ct), p.Fase, p.SemanasTotal, p.DataInicio ?? await InicioPadraoAsync(usuarioId, ct), p.Motivo, null,
            deload.Select(n => new NovaSemana(n, "deload", null)).ToList(), sessoes, Origem: "ia"), ct);
        return criado with { Avisos = [.. criado.Avisos, .. await AvisosAsync(usuarioId, criado.Mesociclo.Id, ct)] };
    }

    /// <summary>
    /// RN-078: carga da última sessão normal de cada exercício, série a série (deload não é base, RN-045A).
    /// Quem ajusta as semanas seguintes é o motor de progressão.
    /// </summary>
    private async Task<Dictionary<Guid, List<decimal>>> UltimasCargasAsync(Guid usuarioId, IEnumerable<Guid> exercicios, CancellationToken ct)
    {
        var cargas = new Dictionary<Guid, List<decimal>>();
        foreach (var id in exercicios)
        {
            var ultima = (await evolucao.DoExercicioAsync(usuarioId, id, ct))?.Pontos.LastOrDefault(p => !p.Deload && p.CargaMaxKg is not null);
            if (ultima is not null) cargas[id] = ultima.Series.Select(s => s.CargaKg).OfType<decimal>().ToList();
        }
        return cargas;
    }

    /// <summary>Deload tira uma série e mantém a carga (RN-045).</summary>
    private static List<NovaSerie> Series(ExercicioProposto e, int semanas, HashSet<int> deload, List<decimal>? cargas) =>
        Enumerable.Range(1, semanas)
            .SelectMany(semana => Enumerable.Range(1, deload.Contains(semana) && e.Series > 1 ? e.Series - 1 : e.Series)
                .Select(n => new NovaSerie(semana, n, null, cargas?[Math.Min(n, cargas.Count) - 1])))
            .ToList();

    /// <summary>Logo depois do mesociclo ativo; sem ativo, ou com ele já terminado, hoje.</summary>
    private async Task<DateOnly> InicioPadraoAsync(Guid usuarioId, CancellationToken ct)
    {
        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);
        var fim = (await mesociclos.AtivoAsync(usuarioId, ct)) is { } m ? m.DataInicio.AddDays(DiasPorSemana * m.SemanasTotal) : hoje;
        return fim > hoje ? fim : hoje;
    }

    /// <summary>RN-071: o que o personal precisa contar ao atleta sobre o rascunho.</summary>
    private async Task<List<string>> AvisosAsync(Guid usuarioId, Guid mesocicloId, CancellationToken ct)
    {
        var exercicios = (await mesociclos.ObterAsync(usuarioId, mesocicloId, ct))!.Sessoes.SelectMany(s => s.Exercicios).DistinctBy(e => e.ExercicioId).ToList();
        var semCarga = exercicios.Where(e => e.TipoMedida == "carga_reps" && e.Series.All(s => s.CargaKg is null)).Select(e => $"{e.Nome}: sem histórico, o atleta escolhe o peso no primeiro treino.");
        var restritos = exercicios.Where(e => e.Alertas.Count > 0).Select(e => $"{e.Nome}: trabalha um grupo com restrição ativa.");
        return [.. semCarga, .. restritos];
    }
}
