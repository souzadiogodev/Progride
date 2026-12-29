namespace Treino.Domain;

/// <summary>RN-049F: força estimada (1RM) de uma série pela fórmula de Epley, para comparar cargas e repetições diferentes.</summary>
public static class ForcaEstimada
{
    public static decimal Calcular(decimal cargaKg, int reps) => decimal.Round(cargaKg * (1 + reps / 30m), 1, MidpointRounding.AwayFromZero);
}
