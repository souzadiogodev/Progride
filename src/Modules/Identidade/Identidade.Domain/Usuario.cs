namespace Identidade.Domain;

public static class Papeis
{
    // RN-001
    public const string Usuario = "usuario";
    public const string Personal = "personal";
    public const string Nutricionista = "nutricionista";
    public const string Admin = "admin";
}

public class Usuario
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Nome { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string SenhaHash { get; private set; } = "";
    public DateOnly? DataNascimento { get; private set; }
    public string? Sexo { get; private set; }
    public List<string> Papeis { get; private set; } = [Domain.Papeis.Usuario];
    public DateTimeOffset? ExcluidoEm { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    private Usuario() { }

    public Usuario(string nome, string email)
    {
        Nome = nome.Trim();
        Email = NormalizarEmail(email);
    }

    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();

    public void DefinirSenhaHash(string hash)
    {
        SenhaHash = hash;
        AtualizadoEm = DateTimeOffset.UtcNow;
    }
}
