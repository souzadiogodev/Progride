namespace IA.Domain;

/// <summary>RN-077: versão da ficha do atleta (1 página). Reescrever cria outra versão; a maior é a atual.</summary>
public class FichaAtleta
{
    /// <summary>Cerca de uma página.</summary>
    public const int ConteudoMax = 3000;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public int Versao { get; private set; }
    public string Conteudo { get; private set; } = "";
    /// <summary>RN-079: escrita com consentimento de saúde ativo, então pode citar dor, lesão ou medidas.</summary>
    public bool PodeTerSaude { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    private FichaAtleta() { }

    public FichaAtleta(Guid usuarioId, int versao, string? conteudo, bool podeTerSaude, DateTimeOffset agora)
    {
        UsuarioId = usuarioId;
        Versao = versao;
        Conteudo = Texto.Obrigatorio(conteudo, ConteudoMax, "ficha");
        PodeTerSaude = podeTerSaude;
        CriadoEm = agora;
    }
}

/// <summary>RN-077: uma conversa com o personal e o diário dela.</summary>
public class Acompanhamento
{
    public const int DiarioMax = 2000;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public DateTimeOffset IniciadoEm { get; private set; }
    public DateTimeOffset? EncerradoEm { get; private set; }
    public string? Diario { get; private set; }
    /// <inheritdoc cref="FichaAtleta.PodeTerSaude"/>
    public bool PodeTerSaude { get; private set; }

    private Acompanhamento() { }

    public Acompanhamento(Guid usuarioId, DateTimeOffset agora)
    {
        UsuarioId = usuarioId;
        IniciadoEm = agora;
    }

    public void Encerrar(string? diario, bool podeTerSaude, DateTimeOffset agora)
    {
        if (EncerradoEm is not null) throw new ArgumentException("Este acompanhamento já foi encerrado.");
        Diario = Texto.Obrigatorio(diario, DiarioMax, "diário");
        PodeTerSaude = podeTerSaude;
        EncerradoEm = agora;
    }
}

internal static class Texto
{
    public static string Obrigatorio(string? valor, int maximo, string nome)
    {
        var texto = valor?.Trim() ?? "";
        if (texto.Length == 0) throw new ArgumentException($"Texto vazio: {nome}.");
        return texto.Length <= maximo ? texto : throw new ArgumentException($"Texto longo demais: {nome} aceita até {maximo} caracteres e veio com {texto.Length}.");
    }
}
