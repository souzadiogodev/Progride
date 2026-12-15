using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Progressao.Application;
using Progressao.Domain;

namespace Progressao.Infrastructure;

public class ProgressaoDbContext(DbContextOptions<ProgressaoDbContext> options) : DbContext(options)
{
    public const string Schema = "progressao";

    public DbSet<DecisaoProgressao> Decisoes => Set<DecisaoProgressao>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);

        b.Entity<DecisaoProgressao>(e =>
        {
            e.ToTable("decisao_progressao", t =>
            {
                t.HasCheckConstraint("ck_decisao_status", "status IN ('sugerida','aprovada','alterada','rejeitada')");
                t.HasCheckConstraint("ck_decisao_semanas", "semana_origem >= 0 AND semana_destino >= 1");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.CargasAntes).HasColumnType("numeric(6,2)[]");
            e.Property(x => x.CargasDepois).HasColumnType("numeric(6,2)[]");
            e.Property(x => x.RegraAplicada).HasMaxLength(20);
            e.Property(x => x.Motivo).HasMaxLength(DecisaoProgressao.MotivoMax);
            // Uma decisão por exercício por semana (sem FK: o exercício prescrito é de outro schema, ADR-001)
            e.HasIndex(x => new { x.ExercicioPrescritoId, x.SemanaDestino }).IsUnique();
            e.HasIndex(x => new { x.ClienteId, x.MesocicloId, x.SemanaDestino });
            e.Ignore(x => x.Pendente);
        });
    }
}

internal class RepositorioDecisoes(ProgressaoDbContext db) : IRepositorioDecisoes
{
    private const string ViolacaoUnica = "23505";

    public Task<List<DecisaoProgressao>> DaSemanaAsync(Guid clienteId, Guid mesocicloId, int semanaDestino, CancellationToken ct) =>
        db.Decisoes.Where(d => d.ClienteId == clienteId && d.MesocicloId == mesocicloId && d.SemanaDestino == semanaDestino).ToListAsync(ct);

    public Task<DecisaoProgressao?> ObterAsync(Guid clienteId, Guid id, CancellationToken ct) =>
        db.Decisoes.FirstOrDefaultAsync(d => d.ClienteId == clienteId && d.Id == id, ct);

    public void Adicionar(DecisaoProgressao d) => db.Decisoes.Add(d);
    public void Remover(DecisaoProgressao d) => db.Decisoes.Remove(d);

    public async Task SalvarAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: ViolacaoUnica })
        {
            db.ChangeTracker.Clear();
            throw new ConflitoDecisao();
        }
    }
}

public static class DependencyInjection
{
    public static IServiceCollection AddModuloProgressao(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<ProgressaoDbContext>(o => o
            .UseNpgsql(config.GetConnectionString("Progride"), n => n.MigrationsHistoryTable("__ef_migrations", ProgressaoDbContext.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddScoped<IRepositorioDecisoes, RepositorioDecisoes>();
        services.AddScoped<ServicoProgressao>();
        return services;
    }
}
