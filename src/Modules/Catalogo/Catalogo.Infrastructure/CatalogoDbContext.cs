using Catalogo.Domain;
using Microsoft.EntityFrameworkCore;

namespace Catalogo.Infrastructure;

public class CatalogoDbContext(DbContextOptions<CatalogoDbContext> options) : DbContext(options)
{
    public const string Schema = "catalogo";

    public DbSet<GrupoMuscular> Grupos => Set<GrupoMuscular>();
    public DbSet<Equipamento> Equipamentos => Set<Equipamento>();
    public DbSet<Exercicio> Exercicios => Set<Exercicio>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);

        b.Entity<GrupoMuscular>(e =>
        {
            e.ToTable("grupo_muscular", t => t.HasCheckConstraint("ck_grupo_muscular_regiao", "regiao IN ('superior','inferior','core')"));
            e.HasIndex(x => x.CodigoMalha3d).IsUnique();
        });

        b.Entity<Equipamento>(e => e.ToTable("equipamento", t => t.HasCheckConstraint("ck_equipamento_tipo",
            "tipo IN ('halter','barra','polia','maquina','anilha','peso_corporal','outro')")));

        b.Entity<Exercicio>(e =>
        {
            e.ToTable("exercicio", t => t.HasCheckConstraint("ck_exercicio_tipo_medida", "tipo_medida IN ('carga_reps','reps','tempo')"));
            e.HasOne(x => x.Equipamento).WithMany().HasForeignKey(x => x.EquipamentoId);
            e.HasMany(x => x.Musculos).WithOne().HasForeignKey(x => x.ExercicioId);
            e.HasMany(x => x.Substitutos).WithOne().HasForeignKey(x => x.ExercicioId);
            e.HasIndex(x => x.Nome);
        });

        b.Entity<ExercicioMusculo>(e =>
        {
            e.ToTable("exercicio_musculo", t => t.HasCheckConstraint("ck_exercicio_musculo_papel", "papel IN ('principal','secundario')"));
            e.HasKey(x => new { x.ExercicioId, x.GrupoMuscularId });
            e.HasOne(x => x.GrupoMuscular).WithMany().HasForeignKey(x => x.GrupoMuscularId);
        });

        b.Entity<ExercicioSubstituto>(e =>
        {
            e.ToTable("exercicio_substituto");
            e.HasKey(x => new { x.ExercicioId, x.SubstitutoId });
            e.HasOne<Exercicio>().WithMany().HasForeignKey(x => x.SubstitutoId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
