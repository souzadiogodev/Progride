using Catalogo.Application;
using Catalogo.Domain;
using Microsoft.EntityFrameworkCore;

namespace Catalogo.Infrastructure;

internal class ConsultaCatalogo(CatalogoDbContext db) : IConsultaCatalogo
{
    private IQueryable<Exercicio> Base() => db.Exercicios.AsNoTracking()
        .Include(x => x.Equipamento)
        .Include(x => x.Musculos).ThenInclude(m => m.GrupoMuscular)
        .Include(x => x.Substitutos)
        .AsSplitQuery();

    public async Task<IReadOnlyList<ExercicioDto>> ListarAsync(string? busca, Guid? usuarioId, CancellationToken ct)
    {
        var q = Base().Where(x => x.AutorId == null || x.AutorId == usuarioId);
        if (!string.IsNullOrWhiteSpace(busca))
            q = q.Where(x => EF.Functions.ILike(EF.Functions.Unaccent(x.Nome), EF.Functions.Unaccent("%" + busca.Trim() + "%")));
        var lista = await q.OrderBy(x => x.Nome).ToListAsync(ct);
        return lista.Select(Mapear).ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, ExercicioDto>> ObterAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var lista = ids.Distinct().ToList();
        var exercicios = await Base().Where(x => lista.Contains(x.Id)).ToListAsync(ct);
        return exercicios.ToDictionary(x => x.Id, Mapear);
    }

    public async Task<IReadOnlyList<GrupoMuscularDto>> GruposAsync(CancellationToken ct) =>
        await db.Grupos.AsNoTracking().OrderBy(g => g.Nome).Select(g => new GrupoMuscularDto(g.Id, g.Nome, g.Regiao)).ToListAsync(ct);

    private static ExercicioDto Mapear(Exercicio x)
    {
        GrupoMuscularDto G(ExercicioMusculo m) => new(m.GrupoMuscularId, m.GrupoMuscular!.Nome, m.GrupoMuscular.Regiao);
        return new ExercicioDto(x.Id, x.Nome, x.Equipamento!.Tipo, x.PadraoMovimento, x.TipoMedida, x.Multiarticular, x.DicasTecnicas,
            x.Musculos.Where(m => m.Papel == PapeisMusculo.Principal).Select(G).ToList(),
            x.Musculos.Where(m => m.Papel == PapeisMusculo.Secundario).Select(G).ToList(),
            x.Substitutos.Select(s => s.SubstitutoId).ToList());
    }
}
