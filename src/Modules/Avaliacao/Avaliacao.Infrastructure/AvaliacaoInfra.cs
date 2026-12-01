using Avaliacao.Application;
using Avaliacao.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Avaliacao.Infrastructure;

public class AvaliacaoDbContext(DbContextOptions<AvaliacaoDbContext> options) : DbContext(options)
{
    public const string Schema = "avaliacao";

    public DbSet<Restricao> Restricoes => Set<Restricao>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        b.Entity<Restricao>(e =>
        {
            e.ToTable("restricao", t => t.HasCheckConstraint("ck_restricao_status", "status IN ('ativa','resolvida')"));
            e.HasIndex(x => new { x.UsuarioId, x.Status });
        });
    }
}

internal class RepositorioRestricoes(AvaliacaoDbContext db) : IRepositorioRestricoes
{
    public Task<List<Restricao>> ListarAsync(Guid usuarioId, bool somenteAtivas, CancellationToken ct) =>
        db.Restricoes.Where(r => r.UsuarioId == usuarioId && (!somenteAtivas || r.Status == Restricao.Ativa))
            .OrderByDescending(r => r.InicioEm).ToListAsync(ct);

    public Task<Restricao?> ObterAsync(Guid usuarioId, Guid id, CancellationToken ct) =>
        db.Restricoes.FirstOrDefaultAsync(r => r.UsuarioId == usuarioId && r.Id == id, ct);

    public void Adicionar(Restricao r) => db.Restricoes.Add(r);
    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

public static class DependencyInjection
{
    public static IServiceCollection AddModuloAvaliacao(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AvaliacaoDbContext>(o => o
            .UseNpgsql(config.GetConnectionString("Progride"), n => n.MigrationsHistoryTable("__ef_migrations", AvaliacaoDbContext.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddScoped<IRepositorioRestricoes, RepositorioRestricoes>();
        services.AddScoped<ServicoRestricoes>();
        services.AddScoped<IConsultaRestricoes>(sp => sp.GetRequiredService<ServicoRestricoes>());
        return services;
    }
}
