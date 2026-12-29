using Academia.Application;
using Academia.Domain;
using Avaliacao.Application;
using Catalogo.Application;
using Treino.Application;
using Treino.Domain;

namespace Treino.Tests;

// Dublês compartilhados pelos testes do módulo Treino.


internal class RepoFalso : IRepositorioMesociclos
{
    public List<Mesociclo> Itens { get; } = [];
    public Task<Mesociclo?> ObterAsync(Guid c, Guid id, CancellationToken ct) => Task.FromResult(Itens.FirstOrDefault(m => m.ClienteId == c && m.Id == id));
    public Task<Mesociclo?> AtivoAsync(Guid c, CancellationToken ct) => Task.FromResult(Itens.FirstOrDefault(m => m.ClienteId == c && m.Status == StatusMesociclo.Ativo));
    public Task<List<Mesociclo>> ListarAsync(Guid c, CancellationToken ct) => Task.FromResult(Itens.Where(m => m.ClienteId == c).ToList());
    public Task<bool> NumeroExisteAsync(Guid c, int n, CancellationToken ct) => Task.FromResult(Itens.Any(m => m.ClienteId == c && m.Numero == n));
    public void Adicionar(Mesociclo m) => Itens.Add(m);
    public void Remover(Mesociclo m) => Itens.Remove(m);
    public HashSet<Guid> ComExecucao { get; } = [];
    public Task<bool> TemExecucaoAsync(Guid id, CancellationToken ct) => Task.FromResult(ComExecucao.Contains(id));
    public Task SalvarAsync(CancellationToken ct) => Task.CompletedTask;
    public Task EmTransacaoAsync(Func<Task> acao, CancellationToken ct) => acao();
}

internal class CatalogoFalso(params ExercicioDto[] exs) : IConsultaCatalogo
{
    public Task<IReadOnlyList<ExercicioDto>> ListarAsync(string? b, Guid? u, CancellationToken ct) => Task.FromResult<IReadOnlyList<ExercicioDto>>(exs);
    public Task<IReadOnlyDictionary<Guid, ExercicioDto>> ObterAsync(IEnumerable<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, ExercicioDto>>(exs.Where(e => ids.Contains(e.Id)).ToDictionary(e => e.Id));
    public Task<IReadOnlyList<GrupoMuscularDto>> GruposAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<GrupoMuscularDto>>([]);
}

internal class AcademiaFalsa : IConsultaAcademia
{
    public HashSet<Guid> Evitados { get; } = [];
    public Task<IReadOnlyDictionary<string, Degraus>> DegrausAsync(Guid u, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, Degraus>>(PerfilAcademia.CriarPadrao(u).Incrementos.ToDictionary(i => i.TipoEquipamento, Degraus.De));
    public Task<IReadOnlySet<Guid>> ExerciciosEvitadosAsync(Guid u, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(Evitados);
}

internal class RestricoesFalsas : IConsultaRestricoes
{
    public List<RestricaoDto> Ativas { get; } = [];
    public Task<IReadOnlyList<RestricaoDto>> AtivasAsync(Guid u, CancellationToken ct) => Task.FromResult<IReadOnlyList<RestricaoDto>>(Ativas);
}
