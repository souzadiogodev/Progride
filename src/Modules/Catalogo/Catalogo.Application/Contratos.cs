namespace Catalogo.Application;

public record GrupoMuscularDto(Guid Id, string Nome, string Regiao);

public record ExercicioDto(
    Guid Id,
    string Nome,
    string TipoEquipamento,
    string PadraoMovimento,
    string TipoMedida,
    bool Multiarticular,
    string? DicasTecnicas,
    IReadOnlyList<GrupoMuscularDto> Principais,
    IReadOnlyList<GrupoMuscularDto> Secundarios,
    IReadOnlyList<Guid> Substitutos);

/// <summary>Consulta ao catálogo usada pelos outros módulos (ADR-001: sem join entre schemas).</summary>
public interface IConsultaCatalogo
{
    Task<IReadOnlyList<ExercicioDto>> ListarAsync(string? busca, Guid? usuarioId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, ExercicioDto>> ObterAsync(IEnumerable<Guid> ids, CancellationToken ct);
    Task<IReadOnlyList<GrupoMuscularDto>> GruposAsync(CancellationToken ct);
}
