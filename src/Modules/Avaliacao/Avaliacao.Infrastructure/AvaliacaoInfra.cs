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
    public DbSet<AvaliacaoFisica> Avaliacoes => Set<AvaliacaoFisica>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        b.Entity<Restricao>(e =>
        {
            e.ToTable("restricao", t => t.HasCheckConstraint("ck_restricao_status", "status IN ('ativa','resolvida')"));
            e.HasIndex(x => new { x.UsuarioId, x.Status });
        });
        b.Entity<AvaliacaoFisica>(e =>
        {
            e.ToTable("avaliacao_fisica");
            e.Property(x => x.PesoKg).HasPrecision(5, 2);
            foreach (var medida in new[] { nameof(AvaliacaoFisica.CinturaCm), nameof(AvaliacaoFisica.BarrigaCm), nameof(AvaliacaoFisica.QuadrilCm),
                         nameof(AvaliacaoFisica.PeitoralCm), nameof(AvaliacaoFisica.BracoCm), nameof(AvaliacaoFisica.PernaCm) })
                e.Property<decimal?>(medida).HasPrecision(5, 2);
            e.Property(x => x.Observacao).HasMaxLength(AvaliacaoFisica.ObservacaoMax);
            e.HasIndex(x => new { x.UsuarioId, x.Data });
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

internal class RepositorioAvaliacoes(AvaliacaoDbContext db) : IRepositorioAvaliacoes
{
    public Task<List<AvaliacaoFisica>> RecentesAsync(Guid usuarioId, int limite, CancellationToken ct) =>
        db.Avaliacoes.AsNoTracking().Where(a => a.UsuarioId == usuarioId)
            .OrderByDescending(a => a.Data).ThenByDescending(a => a.CriadoEm).Take(limite).ToListAsync(ct);

    public void Adicionar(AvaliacaoFisica a) => db.Avaliacoes.Add(a);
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
        services.AddScoped<IRepositorioAvaliacoes, RepositorioAvaliacoes>();
        services.AddScoped<ServicoAvaliacoes>();
        services.AddScoped<IConsultaRestricoes>(sp => sp.GetRequiredService<ServicoRestricoes>());
        return services;
    }
}
