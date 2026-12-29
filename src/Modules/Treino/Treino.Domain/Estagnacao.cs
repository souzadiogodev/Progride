namespace Treino.Domain;

/// <summary>Resultado de um treino do exercício: a melhor força estimada; sem carga, o tempo ou as repetições.</summary>
public record ResultadoDoTreino(decimal Valor, bool Deload, string Fase);

/// <summary>RN-056A: exercício parado há treinos demais.</summary>
public static class Estagnacao
{
    public const int TreinosSemMelhorar = 3;

    /// <summary>
    /// Nenhum dos últimos treinos passou do melhor resultado anterior. Deload e fase secar não contam,
    /// e quem está em secar não recebe o aviso (RN-048).
    /// </summary>
    /// <param name="treinos">Do mais antigo ao mais novo.</param>
    public static bool Detectar(IReadOnlyList<ResultadoDoTreino> treinos)
    {
        if (treinos.Count == 0 || treinos[^1].Fase == Fases.Secar) return false;
        var contam = treinos.Where(t => !t.Deload && t.Fase != Fases.Secar).Select(t => t.Valor).ToList();
        if (contam.Count <= TreinosSemMelhorar) return false;
        var melhorAntes = contam.SkipLast(TreinosSemMelhorar).Max();
        return contam.TakeLast(TreinosSemMelhorar).All(v => v <= melhorAntes);
    }
}
