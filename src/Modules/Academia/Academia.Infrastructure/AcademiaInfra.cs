using Academia.Application;
using Academia.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Academia.Infrastructure;

public class AcademiaDbContext(DbContextOptions<AcademiaDbContext> options) : DbContext(options)
{
    public const string Schema = "academia";

    public DbSet<PerfilAcademia> Perfis => Set<PerfilAcademia>();
    public DbSet<ExercicioEvitado> Evitados => Set<ExercicioEvitado>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);

        b.Entity<PerfilAcademia>(e =>
        {
            e.ToTable("perfil_academia");
            e.HasIndex(x => x.UsuarioId);
            e.HasMany(x => x.Incrementos).WithOne().HasForeignKey(x => x.PerfilAcademiaId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Incrementos).AutoInclude();
        });

        b.Entity<IncrementoEquipamento>(e =>
        {
            e.ToTable("incremento_equipamento", t => t.HasCheckConstraint("ck_incremento_tipo",
                "tipo_equipamento IN ('halter','barra','polia','maquina','anilha','peso_corporal','outro')"));
            e.HasIndex(x => new { x.PerfilAcademiaId, x.TipoEquipamento }).IsUnique();
            e.Property(x => x.IncrementoKg).HasPrecision(6, 2);
            e.Property(x => x.CargaMinKg).HasPrecision(6, 2);
            e.Property(x => x.CargaMaxKg).HasPrecision(6, 2);
            e.Property(x => x.ValoresEspecificos).HasColumnType("numeric(6,2)[]");
        });

        b.Entity<ExercicioEvitado>(e =>
        {
            e.ToTable("exercicio_evitado");
            e.HasIndex(x => new { x.UsuarioId, x.ExercicioId }).IsUnique();
        });
    }
}

internal class RepositorioAcademia(AcademiaDbContext db) : IRepositorioAcademia
{
    public Task<PerfilAcademia?> PerfilPadraoAsync(Guid usuarioId, CancellationToken ct) =>
        db.Perfis.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId && p.Padrao, ct);

    public Task<List<ExercicioEvitado>> EvitadosAsync(Guid usuarioId, CancellationToken ct) =>
        db.Evitados.Where(e => e.UsuarioId == usuarioId).ToListAsync(ct);

    public void Adicionar(PerfilAcademia perfil) => db.Perfis.Add(perfil);
    public void Adicionar(ExercicioEvitado evitado) => db.Evitados.Add(evitado);
    public void Remover(ExercicioEvitado evitado) => db.Evitados.Remove(evitado);
    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

public static class DependencyInjection
{
    public static IServiceCollection AddModuloAcademia(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AcademiaDbContext>(o => o
            .UseNpgsql(config.GetConnectionString("Progride"), n => n.MigrationsHistoryTable("__ef_migrations", AcademiaDbContext.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddScoped<IRepositorioAcademia, RepositorioAcademia>();
        services.AddScoped<ServicoAcademia>();
        services.AddScoped<IConsultaAcademia>(sp => sp.GetRequiredService<ServicoAcademia>());
        return services;
    }
}
