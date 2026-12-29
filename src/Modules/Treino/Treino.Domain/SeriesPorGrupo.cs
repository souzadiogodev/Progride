namespace Treino.Domain;

/// <summary>Séries de um exercício na semana e os músculos que ele trabalha.</summary>
public record ExercicioDaSemana(Guid ExercicioId, int Series, IReadOnlyCollection<Guid> Principais, IReadOnlyCollection<Guid> Secundarios);

public record ContribuicaoExercicio(Guid ExercicioId, decimal Series, bool Principal);

/// <summary>RN-057: cada série vale 1 para o músculo principal e 0,5 para o secundário.</summary>
public static class SeriesPorGrupo
{
    public const decimal PesoPrincipal = 1m;
    public const decimal PesoSecundario = 0.5m;

    /// <summary>Só os grupos trabalhados, cada um com os exercícios que contaram, do que mais pesou ao que menos pesou.</summary>
    public static IReadOnlyDictionary<Guid, IReadOnlyList<ContribuicaoExercicio>> Calcular(IEnumerable<ExercicioDaSemana> exercicios) =>
        exercicios
            .Where(e => e.Series > 0)
            .SelectMany(e => e.Principais.Distinct().Select(g => (Grupo: g, Parte: new ContribuicaoExercicio(e.ExercicioId, e.Series * PesoPrincipal, true)))
                // Músculo cadastrado nos dois papéis conta uma vez, como principal.
                .Concat(e.Secundarios.Except(e.Principais).Select(g => (Grupo: g, Parte: new ContribuicaoExercicio(e.ExercicioId, e.Series * PesoSecundario, false)))))
            .GroupBy(x => x.Grupo, x => x.Parte)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<ContribuicaoExercicio>)g.OrderByDescending(p => p.Series).ToList());
}
