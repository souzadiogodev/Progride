using Avaliacao.Domain;

namespace Avaliacao.Application;

public record RestricaoDto(Guid Id, Guid? GrupoMuscularId, string? Regiao, string Descricao, string? Orientacao, string Status, DateTimeOffset InicioEm, DateTimeOffset? ResolvidaEm);
public record NovaRestricao(Guid? GrupoMuscularId, string? Regiao, string Descricao, string? Orientacao);

public interface IRepositorioRestricoes
{
    Task<List<Restricao>> ListarAsync(Guid usuarioId, bool somenteAtivas, CancellationToken ct);
    Task<Restricao?> ObterAsync(Guid usuarioId, Guid id, CancellationToken ct);
    void Adicionar(Restricao r);
    Task SalvarAsync(CancellationToken ct);
}

/// <summary>Usado pelos módulos Treino e Progressao (RN-030, RN-045, RN-047).</summary>
public interface IConsultaRestricoes
{
    Task<IReadOnlyList<RestricaoDto>> AtivasAsync(Guid usuarioId, CancellationToken ct);
}

public class ServicoRestricoes(IRepositorioRestricoes repo, TimeProvider relogio) : IConsultaRestricoes
{
    public async Task<IReadOnlyList<RestricaoDto>> ListarAsync(Guid usuarioId, CancellationToken ct) =>
        (await repo.ListarAsync(usuarioId, false, ct)).Select(Mapear).ToList();

    public async Task<IReadOnlyList<RestricaoDto>> AtivasAsync(Guid usuarioId, CancellationToken ct) =>
        (await repo.ListarAsync(usuarioId, true, ct)).Select(Mapear).ToList();

    public async Task<RestricaoDto> CriarAsync(Guid usuarioId, NovaRestricao n, CancellationToken ct)
    {
        var r = new Restricao(usuarioId, n.GrupoMuscularId, n.Regiao, n.Descricao, n.Orientacao, relogio.GetUtcNow());
        repo.Adicionar(r);
        await repo.SalvarAsync(ct);
        return Mapear(r);
    }

    public async Task<RestricaoDto?> ResolverAsync(Guid usuarioId, Guid id, CancellationToken ct)
    {
        var r = await repo.ObterAsync(usuarioId, id, ct);
        if (r is null) return null;
        r.Resolver(usuarioId, relogio.GetUtcNow());
        await repo.SalvarAsync(ct);
        return Mapear(r);
    }

    private static RestricaoDto Mapear(Restricao r) =>
        new(r.Id, r.GrupoMuscularId, r.Regiao, r.Descricao, r.Orientacao, r.Status, r.InicioEm, r.ResolvidaEm);
}
