using Avaliacao.Domain;

namespace Avaliacao.Application;

public record NovaAvaliacao(DateOnly? Data, Medidas Medidas, string? Observacao);
public record AvaliacaoFisicaDto(Guid Id, DateOnly Data, Medidas Medidas, string? Observacao);

public interface IRepositorioAvaliacoes
{
    Task<List<AvaliacaoFisica>> RecentesAsync(Guid usuarioId, int limite, CancellationToken ct);
    void Adicionar(AvaliacaoFisica a);
    Task SalvarAsync(CancellationToken ct);
}

/// <summary>RN-052: avaliações físicas. Gráficos e comparação ficam para o M3.</summary>
public class ServicoAvaliacoes(IRepositorioAvaliacoes repo, TimeProvider relogio)
{
    public const int LimiteLista = 100;

    public async Task<IReadOnlyList<AvaliacaoFisicaDto>> ListarAsync(Guid usuarioId, CancellationToken ct) =>
        (await repo.RecentesAsync(usuarioId, LimiteLista, ct)).Select(Mapear).ToList();

    public async Task<AvaliacaoFisicaDto> CriarAsync(Guid usuarioId, NovaAvaliacao n, CancellationToken ct)
    {
        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);
        if (n.Medidas is null) throw new ArgumentException("Informe o peso ou alguma medida.");
        if (n.Data > hoje) throw new ArgumentException("A data não pode ser no futuro.");
        var a = new AvaliacaoFisica(usuarioId, n.Data ?? hoje, n.Medidas, n.Observacao);
        repo.Adicionar(a);
        await repo.SalvarAsync(ct);
        return Mapear(a);
    }

    private static AvaliacaoFisicaDto Mapear(AvaliacaoFisica a) => new(a.Id, a.Data,
        new Medidas(a.PesoKg, a.CinturaCm, a.BarrigaCm, a.QuadrilCm, a.PeitoralCm, a.BracoCm, a.PernaCm), a.Observacao);
}
