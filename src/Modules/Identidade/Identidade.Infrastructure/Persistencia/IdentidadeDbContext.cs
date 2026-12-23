using Identidade.Domain;
using Microsoft.EntityFrameworkCore;

namespace Identidade.Infrastructure.Persistencia;

public class IdentidadeDbContext(DbContextOptions<IdentidadeDbContext> options) : DbContext(options)
{
    public const string Schema = "identidade";

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Consentimento> Consentimentos => Set<Consentimento>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);

        b.Entity<Usuario>(e =>
        {
            e.ToTable("usuario", t =>
            {
                t.HasCheckConstraint("ck_usuario_papeis", "papeis <@ ARRAY['usuario','personal','nutricionista','admin']::text[]");
                t.HasCheckConstraint("ck_usuario_sexo", "sexo IN ('feminino','masculino','outro')");
                t.HasCheckConstraint("ck_usuario_experiencia", "experiencia IN ('iniciante','intermediario','avancado')");
                t.HasCheckConstraint("ck_usuario_objetivo", "objetivo IN ('hipertrofia','secar','manutencao','forca')");
                t.HasCheckConstraint("ck_usuario_dias_por_semana", "dias_por_semana BETWEEN 1 AND 7");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Nome).IsRequired();
            e.Property(x => x.Email).IsRequired();
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.SenhaHash).IsRequired();
            e.Property(x => x.Papeis).HasColumnType("text[]");
        });

        b.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_token");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UsuarioId);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Consentimento>(e =>
        {
            e.ToTable("consentimento", t => t.HasCheckConstraint("ck_consentimento_tipo",
                "tipo IN ('termos_uso','privacidade','dados_saude','compartilhar_com_profissional')"));
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.UsuarioId);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
