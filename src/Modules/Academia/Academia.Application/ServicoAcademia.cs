using Academia.Domain;

namespace Academia.Application;

public record IncrementoDto(string TipoEquipamento, decimal IncrementoKg, decimal CargaMinKg, decimal? CargaMaxKg, decimal[]? ValoresEspecificos);
public record PerfilAcademiaDto(Guid Id, string Nome, IReadOnlyList<IncrementoDto> Incrementos);
public record ExercicioEvitadoDto(Guid ExercicioId, string? Motivo);

public interface IRepositorioAcademia
{
    Task<PerfilAcademia?> PerfilPadraoAsync(Guid usuarioId, CancellationToken ct);
    Task<List<ExercicioEvitado>> EvitadosAsync(Guid usuarioId, CancellationToken ct);
    void Adicionar(PerfilAcademia perfil);
    void Adicionar(ExercicioEvitado evitado);
    void Remover(ExercicioEvitado evitado);
    Task SalvarAsync(CancellationToken ct);
}

/// <summary>Consulta usada por outros módulos (Treino, Progressao) para respeitar RN-011 e RN-014.</summary>
public interface IConsultaAcademia
{
    /// <summary>Degraus por tipo de equipamento do perfil padrão do usuário (cria o perfil padrão se não existir).</summary>
    Task<IReadOnlyDictionary<string, Degraus>> DegrausAsync(Guid usuarioId, CancellationToken ct);
    Task<IReadOnlySet<Guid>> ExerciciosEvitadosAsync(Guid usuarioId, CancellationToken ct);
}

public class ServicoAcademia(IRepositorioAcademia repo) : IConsultaAcademia
{
    /// <summary>RN-010: todo usuário tem um perfil de academia; criado com os incrementos padrão na primeira consulta.</summary>
    public async Task<PerfilAcademia> ObterOuCriarPerfilAsync(Guid usuarioId, CancellationToken ct)
    {
        var perfil = await repo.PerfilPadraoAsync(usuarioId, ct);
        if (perfil is not null) return perfil;
        perfil = PerfilAcademia.CriarPadrao(usuarioId);
        repo.Adicionar(perfil);
        await repo.SalvarAsync(ct);
        return perfil;
    }

    public async Task<PerfilAcademiaDto> ObterPerfilAsync(Guid usuarioId, CancellationToken ct) =>
        Mapear(await ObterOuCriarPerfilAsync(usuarioId, ct));

    public async Task<PerfilAcademiaDto> DefinirIncrementoAsync(Guid usuarioId, IncrementoDto dto, CancellationToken ct)
    {
        var perfil = await ObterOuCriarPerfilAsync(usuarioId, ct);
        perfil.DefinirIncremento(dto.TipoEquipamento, dto.IncrementoKg, dto.CargaMinKg, dto.CargaMaxKg, dto.ValoresEspecificos);
        await repo.SalvarAsync(ct);
        return Mapear(perfil);
    }

    public async Task<IReadOnlyList<ExercicioEvitadoDto>> ListarEvitadosAsync(Guid usuarioId, CancellationToken ct) =>
        (await repo.EvitadosAsync(usuarioId, ct)).Select(e => new ExercicioEvitadoDto(e.ExercicioId, e.Motivo)).ToList();

    public async Task EvitarAsync(Guid usuarioId, Guid exercicioId, string? motivo, CancellationToken ct)
    {
        var atuais = await repo.EvitadosAsync(usuarioId, ct);
        if (atuais.Any(e => e.ExercicioId == exercicioId)) return;
        repo.Adicionar(new ExercicioEvitado(usuarioId, exercicioId, motivo));
        await repo.SalvarAsync(ct);
    }

    public async Task DeixarDeEvitarAsync(Guid usuarioId, Guid exercicioId, CancellationToken ct)
    {
        var atual = (await repo.EvitadosAsync(usuarioId, ct)).FirstOrDefault(e => e.ExercicioId == exercicioId);
        if (atual is null) return;
        repo.Remover(atual);
        await repo.SalvarAsync(ct);
    }

    public async Task<IReadOnlyDictionary<string, Degraus>> DegrausAsync(Guid usuarioId, CancellationToken ct)
    {
        var perfil = await ObterOuCriarPerfilAsync(usuarioId, ct);
        return perfil.Incrementos.ToDictionary(i => i.TipoEquipamento, Degraus.De);
    }

    public async Task<IReadOnlySet<Guid>> ExerciciosEvitadosAsync(Guid usuarioId, CancellationToken ct) =>
        (await repo.EvitadosAsync(usuarioId, ct)).Select(e => e.ExercicioId).ToHashSet();

    private static PerfilAcademiaDto Mapear(PerfilAcademia p) => new(p.Id, p.Nome,
        p.Incrementos.OrderBy(i => i.TipoEquipamento)
            .Select(i => new IncrementoDto(i.TipoEquipamento, i.IncrementoKg, i.CargaMinKg, i.CargaMaxKg, i.ValoresEspecificos)).ToList());
}
