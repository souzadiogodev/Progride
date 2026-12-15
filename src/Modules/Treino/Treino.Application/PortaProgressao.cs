using Treino.Domain;

namespace Treino.Application;

/// <summary>O que o módulo Progressao usa do Treino (comunicação entre módulos pela Application, ADR-001).</summary>
public interface ITreinoParaProgressao
{
    /// <summary>Mesociclo do cliente; sem id, o ativo.</summary>
    Task<MesocicloDto?> MesocicloAsync(Guid clienteId, Guid? mesocicloId, CancellationToken ct);
    /// <summary>Sessões executadas do mesociclo, mais recente primeiro, com as séries efetivas.</summary>
    Task<List<SessaoComSeriesDto>> ExecucoesAsync(Guid clienteId, Guid mesocicloId, CancellationToken ct);
    /// <summary>RN-028B: grava as cargas aprovadas (por id da série prescrita) na semana.</summary>
    Task AjustarCargasAsync(Guid clienteId, Guid mesocicloId, int semana, IReadOnlyDictionary<Guid, decimal?> cargas, CancellationToken ct);
    Task<int> ProximoNumeroAsync(Guid clienteId, CancellationToken ct);
    Task<MesocicloCriadoDto> CriarAsync(Guid clienteId, NovoMesociclo novo, CancellationToken ct);
}

public sealed class PortaProgressao(
    ServicoMesociclos mesociclos,
    ServicoExecucao execucao,
    IRepositorioMesociclos repo,
    TimeProvider relogio) : ITreinoParaProgressao
{
    public Task<MesocicloDto?> MesocicloAsync(Guid clienteId, Guid? mesocicloId, CancellationToken ct) =>
        mesocicloId is { } id ? mesociclos.ObterAsync(clienteId, id, ct) : mesociclos.AtivoAsync(clienteId, ct);

    public Task<List<SessaoComSeriesDto>> ExecucoesAsync(Guid clienteId, Guid mesocicloId, CancellationToken ct) =>
        execucao.DoMesocicloAsync(clienteId, mesocicloId, ct);

    public async Task AjustarCargasAsync(Guid clienteId, Guid mesocicloId, int semana, IReadOnlyDictionary<Guid, decimal?> cargas, CancellationToken ct)
    {
        var m = await repo.ObterAsync(clienteId, mesocicloId, ct) ?? throw new ErroValidacao("Mesociclo não encontrado.");
        var exercicioDaSerie = m.Sessoes.SelectMany(s => s.Exercicios).SelectMany(e => e.Series.Select(x => (x.Id, e.Id)))
            .ToDictionary(p => p.Item1, p => p.Item2);
        var executados = (await execucao.DoMesocicloAsync(clienteId, mesocicloId, ct))
            .Where(s => s.Sessao.SemanaNumero == semana)
            .SelectMany(s => s.Series)
            .Where(x => x.Status == StatusSerieExecutada.Realizada && x.SeriePrescritaId is { } id && exercicioDaSerie.ContainsKey(id))
            .Select(x => exercicioDaSerie[x.SeriePrescritaId!.Value])
            .ToHashSet();
        try
        {
            m.AjustarCargas(semana, cargas, executados, DateOnly.FromDateTime(relogio.GetLocalNow().DateTime));
        }
        catch (ArgumentException e)
        {
            throw new ErroValidacao(e.Message);
        }
        await repo.SalvarAsync(ct);
    }

    public async Task<int> ProximoNumeroAsync(Guid clienteId, CancellationToken ct) =>
        (await repo.ListarAsync(clienteId, ct)).Select(m => m.Numero).DefaultIfEmpty(0).Max() + 1;

    public Task<MesocicloCriadoDto> CriarAsync(Guid clienteId, NovoMesociclo novo, CancellationToken ct) =>
        mesociclos.CriarAsync(clienteId, novo, ct);
}
