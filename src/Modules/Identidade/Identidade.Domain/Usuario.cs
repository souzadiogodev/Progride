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

    public int? AlturaCm { get; private set; }
    public string? Experiencia { get; private set; }
    public int? DiasPorSemana { get; private set; }
    /// <summary>Objetivo atual; usa a mesma lista das fases do mesociclo (RN-020).</summary>
    public string? Objetivo { get; private set; }
    public DateTimeOffset? OnboardingEm { get; private set; }

    public static readonly string[] Sexos = ["feminino", "masculino", "outro"];
    public static readonly string[] Experiencias = ["iniciante", "intermediario", "avancado"];
    public static readonly string[] Objetivos = ["hipertrofia", "secar", "manutencao", "forca"];
    public const int NomeMax = 100;
    public const int EmailMax = 254;
    public const int AlturaMinCm = 100;
    public const int AlturaMaxCm = 250;
    public const int IdadeMaxAnos = 120;

    private Usuario() { }

    public Usuario(string nome, string email)
    {
        Nome = nome.Trim();
        Email = NormalizarEmail(email);
    }

    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();

    /// <summary>T02/T12: tudo opcional; null apaga o dado.</summary>
    public void DefinirDadosPessoais(string? sexo, DateOnly? nascimento, int? alturaCm, string? experiencia, int? diasPorSemana,
        string? objetivo, DateOnly hoje)
    {
        if (sexo is not null && !Sexos.Contains(sexo)) throw new ArgumentException("Sexo inválido.");
        if (nascimento is { } n && (n >= hoje || n < hoje.AddYears(-IdadeMaxAnos))) throw new ArgumentException("Data de nascimento inválida.");
        if (alturaCm is < AlturaMinCm or > AlturaMaxCm) throw new ArgumentException($"Altura deve ficar entre {AlturaMinCm} e {AlturaMaxCm} cm.");
        if (experiencia is not null && !Experiencias.Contains(experiencia)) throw new ArgumentException("Experiência inválida.");
        if (diasPorSemana is < 1 or > 7) throw new ArgumentException("Dias por semana deve ser de 1 a 7.");
        if (objetivo is not null && !Objetivos.Contains(objetivo)) throw new ArgumentException("Objetivo inválido.");
        (Sexo, DataNascimento, AlturaCm, Experiencia, DiasPorSemana, Objetivo) = (sexo, nascimento, alturaCm, experiencia, diasPorSemana, objetivo);
        AtualizadoEm = DateTimeOffset.UtcNow;
    }

    public void ConcluirOnboarding(DateTimeOffset agora)
    {
        OnboardingEm ??= agora;
        AtualizadoEm = agora;
    }

    public void DefinirSenhaHash(string hash)
    {
        SenhaHash = hash;
        AtualizadoEm = DateTimeOffset.UtcNow;
    }
}
