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
    public DbSet<SessaoExecutada> SessoesExecutadas => Set<SessaoExecutada>();
    public DbSet<SerieExecutada> SeriesExecutadas => Set<SerieExecutada>();
    public DbSet<OcorrenciaDor> OcorrenciasDor => Set<OcorrenciaDor>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);

        // Ids sempre gerados no C# (Guid v7 ou no app): sem isso o EF trataria filhos novos
        // adicionados a um agregado carregado como existentes (UPDATE em vez de INSERT) na edição (RN-028).
        b.Entity<Mesociclo>().Property(x => x.Id).ValueGeneratedNever();
        b.Entity<Semana>().Property(x => x.Id).ValueGeneratedNever();
        b.Entity<Sessao>().Property(x => x.Id).ValueGeneratedNever();
        b.Entity<ExercicioPrescrito>().Property(x => x.Id).ValueGeneratedNever();
        b.Entity<SeriePrescrita>().Property(x => x.Id).ValueGeneratedNever();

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

        // ADR-004: ids gerados no app — o banco nunca gera.
        b.Entity<SessaoExecutada>(e =>
        {
            e.ToTable("sessao_executada", t =>
            {
                t.HasCheckConstraint("ck_sessao_executada_status", "status IN ('em_andamento','concluida','parcial')");
                t.HasCheckConstraint("ck_sessao_executada_semana", "semana_numero BETWEEN 1 AND 16");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<Sessao>().WithMany().HasForeignKey(x => x.SessaoId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ClienteId, x.IniciadaEm });
        });

        b.Entity<SerieExecutada>(e =>
        {
            e.ToTable("serie_executada", t =>
            {
                t.HasCheckConstraint("ck_serie_executada_status", "status IN ('realizada','nao_realizada')");
                t.HasCheckConstraint("ck_serie_executada_esforco", "esforco_valor IS NULL OR esforco_valor IN ('sobrou','apertado','no_talo')");
                t.HasCheckConstraint("ck_serie_executada_nao_corrige_a_si", "corrige_serie_id IS NULL OR corrige_serie_id <> id");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.CargaKg).HasPrecision(6, 2);
            e.Property(x => x.RirNormalizado).HasPrecision(4, 1);
            e.HasOne<SessaoExecutada>().WithMany().HasForeignKey(x => x.SessaoExecutadaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SerieExecutada>().WithMany().HasForeignKey(x => x.CorrigeSerieId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ExercicioId, x.RegistradaEm });
            e.HasIndex(x => x.SessaoExecutadaId);
        });

        // RN-041
        b.Entity<OcorrenciaDor>(e =>
        {
            e.ToTable("ocorrencia_dor", t => t.HasCheckConstraint("ck_ocorrencia_dor_descricao", "char_length(descricao) BETWEEN 1 AND 500"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Descricao).HasMaxLength(OcorrenciaDor.DescricaoMax);
            e.HasOne<SerieExecutada>().WithMany().HasForeignKey(x => x.SerieExecutadaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ClienteId, x.RegistradaEm });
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

internal class RepositorioExecucao(TreinoDbContext db) : IRepositorioExecucao
{
    public Task<SessaoPrescritaInfo?> SessaoPrescritaAsync(Guid clienteId, Guid sessaoId, CancellationToken ct) =>
        (from s in db.Set<Sessao>()
         join m in db.Mesociclos on s.MesocicloId equals m.Id
         where s.Id == sessaoId && m.ClienteId == clienteId
         select new SessaoPrescritaInfo(m.Id, m.SemanasTotal))
        .AsNoTracking().FirstOrDefaultAsync(ct);

    public Task<bool> SeriePrescritaPertenceAsync(Guid sessaoId, Guid seriePrescritaId, CancellationToken ct) =>
        (from sp in db.Set<SeriePrescrita>()
         join ep in db.Set<ExercicioPrescrito>() on sp.ExercicioPrescritoId equals ep.Id
         where sp.Id == seriePrescritaId && ep.SessaoId == sessaoId
         select sp.Id).AnyAsync(ct);

    // Rastreada: o status pode ser atualizado em seguida (RN-042).
    public Task<SessaoExecutada?> ObterSessaoAsync(Guid id, CancellationToken ct) =>
        db.SessoesExecutadas.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<bool> InserirSessaoSeNovaAsync(SessaoExecutada s, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO treino.sessao_executada
              (id, sessao_id, cliente_id, semana_numero, iniciada_em, concluida_em, status, versao_mesociclo, criado_em, atualizado_em)
            VALUES ({s.Id}, {s.SessaoId}, {s.ClienteId}, {s.SemanaNumero}, {s.IniciadaEm}, {s.ConcluidaEm}, {s.Status},
                    {s.VersaoMesociclo}, {s.CriadoEm}, {s.AtualizadoEm})
            ON CONFLICT (id) DO NOTHING
            """, ct) == 1;

    public Task<SerieExecutada?> ObterSerieAsync(Guid id, CancellationToken ct) =>
        db.SeriesExecutadas.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);

    // RN-039C: atômico no banco — envios concorrentes do mesmo id nunca duplicam nem sobrescrevem.
    public async Task<bool> InserirSerieSeNovaAsync(SerieExecutada s, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO treino.serie_executada
              (id, sessao_executada_id, serie_prescrita_id, exercicio_id, numero_serie, carga_kg, reps, tempo_seg,
               esforco_valor, rir_normalizado, status, motivo_nao_realizada, corrige_serie_id, registrada_em, recebida_em)
            VALUES ({s.Id}, {s.SessaoExecutadaId}, {s.SeriePrescritaId}, {s.ExercicioId}, {s.NumeroSerie}, {s.CargaKg}, {s.Reps},
                    {s.TempoSeg}, {s.EsforcoValor}, {s.RirNormalizado}, {s.Status}, {s.MotivoNaoRealizada}, {s.CorrigeSerieId},
                    {s.RegistradaEm}, {s.RecebidaEm})
            ON CONFLICT (id) DO NOTHING
            """, ct) == 1;

    public Task<OcorrenciaDor?> ObterDorAsync(Guid id, CancellationToken ct) =>
        db.OcorrenciasDor.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, ct);

    public async Task<bool> InserirDorSeNovaAsync(OcorrenciaDor d, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO treino.ocorrencia_dor
              (id, cliente_id, exercicio_id, serie_executada_id, descricao, registrada_em, notificado_em, criado_em, atualizado_em)
            VALUES ({d.Id}, {d.ClienteId}, {d.ExercicioId}, {d.SerieExecutadaId}, {d.Descricao}, {d.RegistradaEm}, {d.NotificadoEm},
                    {d.CriadoEm}, {d.AtualizadoEm})
            ON CONFLICT (id) DO NOTHING
            """, ct) == 1;

    public Task<List<SessaoExecutada>> SessoesDesdeAsync(Guid clienteId, DateTimeOffset desde, CancellationToken ct) =>
        db.SessoesExecutadas.AsNoTracking().Where(s => s.ClienteId == clienteId && s.IniciadaEm >= desde).ToListAsync(ct);

    public Task<List<SessaoExecutada>> SessoesDoMesocicloAsync(Guid clienteId, Guid mesocicloId, CancellationToken ct) =>
        (from se in db.SessoesExecutadas
         join s in db.Set<Sessao>() on se.SessaoId equals s.Id
         where se.ClienteId == clienteId && s.MesocicloId == mesocicloId
         select se).AsNoTracking().ToListAsync(ct);

    public Task<List<SerieExecutada>> SeriesDasSessoesAsync(IReadOnlyCollection<Guid> sessaoIds, CancellationToken ct) =>
        db.SeriesExecutadas.AsNoTracking().Where(s => sessaoIds.Contains(s.SessaoExecutadaId)).ToListAsync(ct);

    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

internal class RepositorioEvolucao(TreinoDbContext db) : IRepositorioEvolucao
{
    /// <summary>RN-056. Série prescrita apagada numa edição não tem mais tipo: conta como trabalho.</summary>
    private IQueryable<SerieExecutada> QueContam() => db.SeriesExecutadas.AsNoTracking().Where(s =>
        s.Status == StatusSerieExecutada.Realizada
        && !db.SeriesExecutadas.Any(c => c.CorrigeSerieId == s.Id)
        && !db.Set<SeriePrescrita>().Any(p => p.Id == s.SeriePrescritaId && p.TipoSerie == TiposSerie.Aquecimento));

    public async Task<List<ExercicioTreinado>> ExerciciosAsync(Guid clienteId, CancellationToken ct)
    {
        var grupos = await (from s in QueContam()
                            join se in db.SessoesExecutadas on s.SessaoExecutadaId equals se.Id
                            where se.ClienteId == clienteId
                            group se by s.ExercicioId into g
                            select new { g.Key, Sessoes = g.Select(x => x.Id).Distinct().Count(), Ultima = g.Max(x => x.IniciadaEm) })
            .ToListAsync(ct);
        return grupos.Select(g => new ExercicioTreinado(g.Key, g.Sessoes, g.Ultima)).ToList();
    }

    public Task<List<SerieDaEvolucao>> SeriesAsync(Guid clienteId, Guid exercicioId, CancellationToken ct) =>
        (from s in QueContam()
         join se in db.SessoesExecutadas on s.SessaoExecutadaId equals se.Id
         join sp in db.Set<Sessao>() on se.SessaoId equals sp.Id
         join m in db.Mesociclos on sp.MesocicloId equals m.Id
         where se.ClienteId == clienteId && s.ExercicioId == exercicioId
         select new SerieDaEvolucao(
             se.Id, se.IniciadaEm, m.Numero, se.SemanaNumero,
             db.Set<Semana>().Any(w => w.MesocicloId == m.Id && w.Numero == se.SemanaNumero && w.Tipo == TiposSemana.Deload),
             s.NumeroSerie, s.CargaKg, s.Reps, s.TempoSeg, s.EsforcoValor))
        .ToListAsync(ct);

    public async Task<List<SeriesDoExercicio>> SeriesDaSemanaAsync(Guid clienteId, Guid mesocicloId, int semana, CancellationToken ct)
    {
        var grupos = await (from s in QueContam()
                            join se in db.SessoesExecutadas on s.SessaoExecutadaId equals se.Id
                            join sp in db.Set<Sessao>() on se.SessaoId equals sp.Id
                            where se.ClienteId == clienteId && sp.MesocicloId == mesocicloId && se.SemanaNumero == semana
                            group s by s.ExercicioId into g
                            select new { g.Key, Series = g.Count() })
            .ToListAsync(ct);
        return grupos.Select(g => new SeriesDoExercicio(g.Key, g.Series)).ToList();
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
        services.AddScoped<IRepositorioExecucao, RepositorioExecucao>();
        services.AddScoped<ServicoExecucao>();
        services.AddScoped<IRepositorioEvolucao, RepositorioEvolucao>();
        services.AddScoped<ServicoEvolucao>();
        services.AddScoped<ServicoMapaMuscular>();
        services.AddScoped<ITreinoParaProgressao, PortaProgressao>();
        return services;
    }
}
