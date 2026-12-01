using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Treino.Application;
using Treino.Domain;

namespace Treino.Infrastructure;

public class TreinoDbContext(DbContextOptions<TreinoDbContext> options) : DbContext(options)
{
    public const string Schema = "treino";

    public DbSet<Mesociclo> Mesociclos => Set<Mesociclo>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);

        b.Entity<Mesociclo>(e =>
        {
            e.ToTable("mesociclo", t =>
            {
                t.HasCheckConstraint("ck_mesociclo_status", "status IN ('rascunho','publicado','ativo','encerrado')");
                t.HasCheckConstraint("ck_mesociclo_origem", "origem IN ('manual','modelo','ia')");
                t.HasCheckConstraint("ck_mesociclo_semanas", "semanas_total BETWEEN 1 AND 16");
                t.HasCheckConstraint("ck_mesociclo_escala", "escala_esforco IN ('sensacao3','rpe','rir','nenhuma')");
            });
            e.Property(x => x.Metas).HasColumnType("jsonb");
            e.HasIndex(x => new { x.ClienteId, x.Numero }).IsUnique();
            // RN-021: um único mesociclo ativo por cliente
            e.HasIndex(x => x.ClienteId).IsUnique().HasFilter("status = 'ativo'").HasDatabaseName("ux_mesociclo_um_ativo_por_cliente");
            e.HasMany(x => x.Semanas).WithOne().HasForeignKey(x => x.MesocicloId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Sessoes).WithOne().HasForeignKey(x => x.MesocicloId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Semana>(e =>
        {
            e.ToTable("semana", t => t.HasCheckConstraint("ck_semana_tipo", "tipo IN ('normal','deload')"));
            e.HasIndex(x => new { x.MesocicloId, x.Numero }).IsUnique();
        });

        b.Entity<Sessao>(e =>
        {
            e.ToTable("sessao", t => t.HasCheckConstraint("ck_sessao_dia", "dia_semana_sugerido BETWEEN 1 AND 7"));
            e.HasMany(x => x.Exercicios).WithOne().HasForeignKey(x => x.SessaoId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ExercicioPrescrito>(e =>
        {
            e.ToTable("exercicio_prescrito", t => t.HasCheckConstraint("ck_exercicio_prescrito_limite",
                "limite_esforco IN ('pode_no_talo','ultima_no_talo','parar_no_apertado')"));
            e.HasIndex(x => x.ExercicioId);
            e.HasMany(x => x.Series).WithOne().HasForeignKey(x => x.ExercicioPrescritoId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<SeriePrescrita>(e =>
        {
            e.ToTable("serie_prescrita", t =>
            {
                t.HasCheckConstraint("ck_serie_prescrita_tipo", "tipo_serie IN ('aquecimento','trabalho','back_off')");
                t.HasCheckConstraint("ck_serie_prescrita_intensidade", "intensidade_tipo IN ('carga','rpe','rir','pct_1rm','faixa_carga','livre')");
            });
            e.Property(x => x.CargaKg).HasPrecision(6, 2);
            e.Property(x => x.IntensidadeValor).HasPrecision(6, 2);
            e.Property(x => x.TecnicaParams).HasColumnType("jsonb");
            e.HasIndex(x => new { x.ExercicioPrescritoId, x.SemanaNumero, x.NumeroSerie }).IsUnique();
        });
    }
}

internal class RepositorioMesociclos(TreinoDbContext db) : IRepositorioMesociclos
{
    private IQueryable<Mesociclo> Completo() => db.Mesociclos
        .Include(m => m.Semanas)
        .Include(m => m.Sessoes).ThenInclude(s => s.Exercicios).ThenInclude(e => e.Series)
        .AsSplitQuery();

    public Task<Mesociclo?> ObterAsync(Guid clienteId, Guid id, CancellationToken ct) =>
        Completo().FirstOrDefaultAsync(m => m.ClienteId == clienteId && m.Id == id, ct);

    public Task<Mesociclo?> AtivoAsync(Guid clienteId, CancellationToken ct) =>
        Completo().FirstOrDefaultAsync(m => m.ClienteId == clienteId && m.Status == StatusMesociclo.Ativo, ct);

    public Task<List<Mesociclo>> ListarAsync(Guid clienteId, CancellationToken ct) =>
        db.Mesociclos.Where(m => m.ClienteId == clienteId).OrderByDescending(m => m.Numero).ToListAsync(ct);

    public Task<bool> NumeroExisteAsync(Guid clienteId, int numero, CancellationToken ct) =>
        db.Mesociclos.AnyAsync(m => m.ClienteId == clienteId && m.Numero == numero, ct);

    public void Adicionar(Mesociclo m) => db.Mesociclos.Add(m);
    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task EmTransacaoAsync(Func<Task> acao, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await acao();
        await tx.CommitAsync(ct);
    }
}

public static class DependencyInjection
{
    public static IServiceCollection AddModuloTreino(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<TreinoDbContext>(o => o
            .UseNpgsql(config.GetConnectionString("Progride"), n => n.MigrationsHistoryTable("__ef_migrations", TreinoDbContext.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddScoped<IRepositorioMesociclos, RepositorioMesociclos>();
        services.AddScoped<ServicoMesociclos>();
        return services;
    }
}
