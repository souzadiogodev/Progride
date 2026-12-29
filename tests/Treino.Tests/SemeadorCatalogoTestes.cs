using Catalogo.Domain;
using Catalogo.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Treino.Tests;

/// <summary>RN-015 no PostgreSQL real: trocar o nome não troca o id, e semear de novo não duplica.</summary>
public class SemeadorCatalogoTestes : IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder("postgres:17").Build();

    public Task InitializeAsync() => _pg.StartAsync();
    public Task DisposeAsync() => _pg.DisposeAsync().AsTask();

    private CatalogoDbContext NovoContexto() => new(new DbContextOptionsBuilder<CatalogoDbContext>()
        .UseNpgsql(_pg.GetConnectionString(), n => n.MigrationsHistoryTable("__ef_migrations", CatalogoDbContext.Schema))
        .UseSnakeCaseNamingConvention()
        .Options);

    [Fact]
    public async Task Semear_sobre_o_catalogo_antigo_renomeia_no_mesmo_id_e_inclui_as_variacoes()
    {
        var id = CatalogoOficial.IdDe("ex:crossover");
        await using (var db = NovoContexto())
        {
            await db.Database.MigrateAsync();
            await SemeadorCatalogo.SemearAsync(db);
            // Volta ao estado do banco em uso: nome antigo e sem as variações novas.
            string[] novos = ["peck_deck", "crucifixo_halteres", "agachamento_bulgaro", "hiperextensao"];
            var ids = novos.Select(c => CatalogoOficial.IdDe("ex:" + c)).ToList();
            await db.Set<ExercicioSubstituto>().Where(s => ids.Contains(s.SubstitutoId) || ids.Contains(s.ExercicioId)).ExecuteDeleteAsync();
            await db.Exercicios.Where(e => ids.Contains(e.Id)).ExecuteDeleteAsync();
            await db.Exercicios.Where(e => e.Id == id).ExecuteUpdateAsync(s => s.SetProperty(e => e.Nome, "Crossover / crucifixo / peck deck"));
        }

        for (var vez = 0; vez < 2; vez++) // a segunda vez prova que é idempotente
        {
            await using var db = NovoContexto();
            await SemeadorCatalogo.SemearAsync(db);
        }

        await using var leitura = NovoContexto();
        var crossover = await leitura.Exercicios.Include(e => e.Substitutos).SingleAsync(e => e.Id == id);
        Assert.Equal("Crossover na polia", crossover.Nome);
        Assert.Equal(2, crossover.Substitutos.Count);
        Assert.Equal(CatalogoOficial.Exercicios.Length, await leitura.Exercicios.CountAsync());
        Assert.Equal(CatalogoOficial.Substitutos.Length, await leitura.Set<ExercicioSubstituto>().CountAsync());
    }
}
