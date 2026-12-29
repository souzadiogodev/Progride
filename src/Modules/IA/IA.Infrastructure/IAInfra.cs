using IA.Application;
using IA.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace IA.Infrastructure;

public class IADbContext(DbContextOptions<IADbContext> options) : DbContext(options)
{
    public const string Schema = "ia";

    public DbSet<FichaAtleta> Fichas => Set<FichaAtleta>();
    public DbSet<Acompanhamento> Acompanhamentos => Set<Acompanhamento>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        b.Entity<FichaAtleta>(e =>
        {
            e.ToTable("ficha_atleta");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Conteudo).HasMaxLength(FichaAtleta.ConteudoMax);
            e.HasIndex(x => new { x.UsuarioId, x.Versao }).IsUnique();
        });
        b.Entity<Acompanhamento>(e =>
        {
            e.ToTable("acompanhamento", t => t.HasCheckConstraint("ck_acompanhamento_encerrado_com_diario", "(encerrado_em IS NULL) = (diario IS NULL)"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Diario).HasMaxLength(Acompanhamento.DiarioMax);
            // RN-077: no máximo um aberto por usuário
            e.HasIndex(x => x.UsuarioId).IsUnique().HasFilter("encerrado_em IS NULL").HasDatabaseName("ux_acompanhamento_um_aberto_por_usuario");
            e.HasIndex(x => new { x.UsuarioId, x.EncerradoEm });
        });
    }
}

internal class RepositorioMemoria(IADbContext db) : IRepositorioMemoria
{
    public Task<Acompanhamento?> AbertoAsync(Guid usuarioId, CancellationToken ct) =>
        db.Acompanhamentos.AsNoTracking().FirstOrDefaultAsync(a => a.UsuarioId == usuarioId && a.EncerradoEm == null, ct);

    public Task<Acompanhamento?> ObterAsync(Guid usuarioId, Guid id, CancellationToken ct) =>
        db.Acompanhamentos.FirstOrDefaultAsync(a => a.UsuarioId == usuarioId && a.Id == id, ct);

    public Task<List<Acompanhamento>> EncerradosAsync(Guid usuarioId, int limite, CancellationToken ct) =>
        db.Acompanhamentos.AsNoTracking().Where(a => a.UsuarioId == usuarioId && a.EncerradoEm != null)
            .OrderByDescending(a => a.EncerradoEm).Take(limite).ToListAsync(ct);

    public Task<List<FichaAtleta>> FichasAsync(Guid usuarioId, int limite, CancellationToken ct) =>
        db.Fichas.AsNoTracking().Where(f => f.UsuarioId == usuarioId).OrderByDescending(f => f.Versao).Take(limite).ToListAsync(ct);

    public void Adicionar(Acompanhamento a) => db.Acompanhamentos.Add(a);
    public void Adicionar(FichaAtleta f) => db.Fichas.Add(f);

    public async Task<bool> SalvarAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public Task ApagarFichasAsync(Guid usuarioId, CancellationToken ct) =>
        db.Fichas.Where(f => f.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);

    /// <summary>A conversa em andamento fica: ainda não tem diário.</summary>
    public Task ApagarDiariosAsync(Guid usuarioId, CancellationToken ct) =>
        db.Acompanhamentos.Where(a => a.UsuarioId == usuarioId && a.EncerradoEm != null).ExecuteDeleteAsync(ct);
}

public static class DependencyInjection
{
    public static IServiceCollection AddModuloIA(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<IADbContext>(o => o
            .UseNpgsql(config.GetConnectionString("Progride"), n => n.MigrationsHistoryTable("__ef_migrations", IADbContext.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddScoped<IRepositorioMemoria, RepositorioMemoria>();
        services.AddScoped<ServicoAcompanhamento>();
        services.AddScoped<ServicoRascunho>();
        return services;
    }
}
