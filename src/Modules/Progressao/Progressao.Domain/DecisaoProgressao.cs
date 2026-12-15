namespace Progressao.Domain;

public static class StatusDecisao
{
    public const string Sugerida = "sugerida";
    public const string Aprovada = "aprovada";
    public const string Alterada = "alterada";
    /// <summary>"Manter" na revisão (T09): fica com a carga de partida.</summary>
    public const string Rejeitada = "rejeitada";
    public static readonly string[] Todos = [Sugerida, Aprovada, Alterada, Rejeitada];
}

/// <summary>
/// RN-049: toda decisão do motor é gravada, com regra, motivo e quem aprovou.
/// Cargas alinhadas a <see cref="SeriesDestino"/> (uma por série prescrita da semana de destino).
/// </summary>
public class DecisaoProgressao
{
    public const int MotivoMax = 500;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid ClienteId { get; private set; }
    public Guid MesocicloId { get; private set; }
    public Guid ExercicioPrescritoId { get; private set; }
    public Guid ExercicioId { get; private set; }
    public int SemanaOrigem { get; private set; }
    public int SemanaDestino { get; private set; }
    public Guid[] SeriesDestino { get; private set; } = [];
    public decimal?[] CargasAntes { get; private set; } = [];
    public decimal?[] CargasDepois { get; private set; } = [];
    public string RegraAplicada { get; private set; } = "";
    public string Motivo { get; private set; } = "";
    public string Status { get; private set; } = StatusDecisao.Sugerida;
    public Guid? DecididoPorId { get; private set; }
    public DateTimeOffset? DecididoEm { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    private DecisaoProgressao() { }

    public DecisaoProgressao(Guid clienteId, Guid mesocicloId, Guid exercicioPrescritoId, Guid exercicioId,
        int semanaOrigem, int semanaDestino, IReadOnlyList<Guid> seriesDestino, Sugestao sugestao)
    {
        ClienteId = clienteId;
        MesocicloId = mesocicloId;
        ExercicioPrescritoId = exercicioPrescritoId;
        ExercicioId = exercicioId;
        SemanaOrigem = semanaOrigem;
        SemanaDestino = semanaDestino;
        Aplicar(seriesDestino, sugestao);
    }

    public bool Pendente => Status == StatusDecisao.Sugerida;

    /// <summary>Nova execução chegou: recalcula enquanto ninguém decidiu. Devolve true se mudou.</summary>
    public bool Recalcular(IReadOnlyList<Guid> seriesDestino, Sugestao sugestao)
    {
        if (!Pendente) return false;
        if (RegraAplicada == sugestao.Regra && Motivo == Limitar(sugestao.Motivo)
            && SeriesDestino.SequenceEqual(seriesDestino)
            && CargasAntes.SequenceEqual(sugestao.Antes) && CargasDepois.SequenceEqual(sugestao.Depois))
            return false;
        Aplicar(seriesDestino, sugestao);
        AtualizadoEm = DateTimeOffset.UtcNow;
        return true;
    }

    /// <summary>Cargas que valerão na semana de destino conforme a ação (RN-049E).</summary>
    public IReadOnlyList<decimal?> Aceitar(Guid usuarioId, DateTimeOffset agora)
    {
        Decidir(StatusDecisao.Aprovada, usuarioId, agora);
        return CargasDepois;
    }

    public IReadOnlyList<decimal?> Manter(Guid usuarioId, DateTimeOffset agora)
    {
        CargasDepois = [.. CargasAntes];
        Decidir(StatusDecisao.Rejeitada, usuarioId, agora);
        return CargasDepois;
    }

    /// <param name="cargas">Já arredondadas pelos degraus do equipamento (RN-011).</param>
    public IReadOnlyList<decimal?> Alterar(IReadOnlyList<decimal?> cargas, Guid usuarioId, DateTimeOffset agora)
    {
        if (cargas.Count != SeriesDestino.Length)
            throw new ArgumentException($"Informe {SeriesDestino.Length} cargas, uma por série.");
        if (cargas.Any(c => c is < 0))
            throw new ArgumentException("Carga não pode ser negativa.");
        CargasDepois = [.. cargas];
        Decidir(StatusDecisao.Alterada, usuarioId, agora);
        return CargasDepois;
    }

    private void Decidir(string status, Guid usuarioId, DateTimeOffset agora)
    {
        if (!Pendente) throw new InvalidOperationException("Esta sugestão já foi decidida.");
        Status = status;
        DecididoPorId = usuarioId;
        DecididoEm = agora;
        AtualizadoEm = agora;
    }

    private void Aplicar(IReadOnlyList<Guid> seriesDestino, Sugestao s)
    {
        if (s.Antes.Count != seriesDestino.Count || s.Depois.Count != seriesDestino.Count)
            throw new ArgumentException("Cargas desalinhadas com as séries de destino.");
        SeriesDestino = [.. seriesDestino];
        CargasAntes = [.. s.Antes];
        CargasDepois = [.. s.Depois];
        RegraAplicada = s.Regra;
        Motivo = Limitar(s.Motivo);
    }

    private static string Limitar(string motivo) => motivo.Length <= MotivoMax ? motivo : motivo[..MotivoMax];
}
