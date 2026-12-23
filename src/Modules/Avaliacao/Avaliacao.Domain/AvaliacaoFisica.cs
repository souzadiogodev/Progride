namespace Avaliacao.Domain;

/// <summary>RN-052: peso e medidas do usuário numa data. Todas as medidas são opcionais, mas alguma precisa existir.</summary>
public class AvaliacaoFisica
{
    public const decimal PesoMinKg = 20m;
    public const decimal PesoMaxKg = 400m;
    public const decimal MedidaMaxCm = 300m;
    public const int ObservacaoMax = 500;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public DateOnly Data { get; private set; }
    public decimal? PesoKg { get; private set; }
    public decimal? CinturaCm { get; private set; }
    public decimal? BarrigaCm { get; private set; }
    public decimal? QuadrilCm { get; private set; }
    public decimal? PeitoralCm { get; private set; }
    public decimal? BracoCm { get; private set; }
    public decimal? PernaCm { get; private set; }
    public string? Observacao { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    private AvaliacaoFisica() { }

    public AvaliacaoFisica(Guid usuarioId, DateOnly data, Medidas m, string? observacao)
    {
        if (m.PesoKg is < PesoMinKg or > PesoMaxKg) throw new ArgumentException($"Peso deve ficar entre {PesoMinKg} e {PesoMaxKg} kg.");
        decimal?[] medidas = [m.CinturaCm, m.BarrigaCm, m.QuadrilCm, m.PeitoralCm, m.BracoCm, m.PernaCm];
        if (medidas.Any(x => x is <= 0 or > MedidaMaxCm)) throw new ArgumentException("Medida inválida.");
        if (m.PesoKg is null && medidas.All(x => x is null)) throw new ArgumentException("Informe o peso ou alguma medida.");
        if (observacao?.Length > ObservacaoMax) throw new ArgumentException($"Observação muito longa (máx. {ObservacaoMax}).");
        UsuarioId = usuarioId;
        Data = data;
        (PesoKg, CinturaCm, BarrigaCm, QuadrilCm, PeitoralCm, BracoCm, PernaCm) =
            (m.PesoKg, m.CinturaCm, m.BarrigaCm, m.QuadrilCm, m.PeitoralCm, m.BracoCm, m.PernaCm);
        Observacao = observacao?.Trim();
    }
}

public sealed record Medidas(decimal? PesoKg, decimal? CinturaCm = null, decimal? BarrigaCm = null, decimal? QuadrilCm = null,
    decimal? PeitoralCm = null, decimal? BracoCm = null, decimal? PernaCm = null);
