using Catalogo.Domain;
using Microsoft.EntityFrameworkCore;

namespace Catalogo.Infrastructure;

/// <summary>Insere ou atualiza o catálogo oficial. Idempotente (ids determinísticos).</summary>
public static class SemeadorCatalogo
{
    public static async Task SemearAsync(CatalogoDbContext db, CancellationToken ct = default)
    {
        var id = CatalogoOficial.IdDe;

        var grupos = await db.Grupos.ToDictionaryAsync(g => g.Id, ct);
        foreach (var g in CatalogoOficial.Grupos)
        {
            if (!grupos.TryGetValue(id("grupo:" + g.Codigo), out var atual))
                db.Grupos.Add(atual = new GrupoMuscular { Id = id("grupo:" + g.Codigo) });
            atual.Nome = g.Nome;
            atual.CodigoMalha3d = "m_" + g.Codigo;
            atual.Regiao = g.Regiao;
        }

        var equips = await db.Equipamentos.ToDictionaryAsync(e => e.Id, ct);
        foreach (var e in CatalogoOficial.Equipamentos)
        {
            if (!equips.TryGetValue(id("equip:" + e.Codigo), out var atual))
                db.Equipamentos.Add(atual = new Equipamento { Id = id("equip:" + e.Codigo) });
            atual.Nome = e.Nome;
            atual.Tipo = e.Tipo;
        }

        var exercicios = await db.Exercicios.Include(x => x.Musculos).Include(x => x.Substitutos)
            .Where(x => x.AutorId == null).ToDictionaryAsync(x => x.Id, ct);
        foreach (var d in CatalogoOficial.Exercicios)
        {
            var exId = id("ex:" + d.Codigo);
            if (!exercicios.TryGetValue(exId, out var ex))
            {
                db.Exercicios.Add(ex = new Exercicio { Id = exId });
                exercicios[exId] = ex;
            }
            ex.Nome = d.Nome;
            ex.EquipamentoId = id("equip:" + d.Equipamento);
            ex.PadraoMovimento = d.Padrao;
            ex.Multiarticular = d.Multi;
            ex.TipoMedida = d.TipoMedida;
            ex.DicasTecnicas = d.Dicas;
            ex.AtualizadoEm = DateTimeOffset.UtcNow;

            var musculos = d.Principais.Select(c => (c, PapeisMusculo.Principal))
                .Concat(d.Secundarios.Select(c => (c, PapeisMusculo.Secundario)))
                .Select(m => new ExercicioMusculo { ExercicioId = exId, GrupoMuscularId = id("grupo:" + m.c), Papel = m.Item2 })
                .ToList();
            ex.Musculos.RemoveAll(m => !musculos.Any(n => n.GrupoMuscularId == m.GrupoMuscularId));
            foreach (var m in musculos)
            {
                var atual = ex.Musculos.FirstOrDefault(x => x.GrupoMuscularId == m.GrupoMuscularId);
                if (atual is null) ex.Musculos.Add(m); else atual.Papel = m.Papel;
            }
        }

        foreach (var (exCod, subCod, motivo) in CatalogoOficial.Substitutos)
        {
            var ex = exercicios[id("ex:" + exCod)];
            var subId = id("ex:" + subCod);
            var atual = ex.Substitutos.FirstOrDefault(s => s.SubstitutoId == subId);
            if (atual is null) ex.Substitutos.Add(new ExercicioSubstituto { ExercicioId = ex.Id, SubstitutoId = subId, Motivo = motivo });
            else atual.Motivo = motivo;
        }

        await db.SaveChangesAsync(ct);
    }
}
