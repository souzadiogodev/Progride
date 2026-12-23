namespace Identidade.Domain;

public class RefreshToken
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public string TokenHash { get; private set; } = "";
    public DateTimeOffset ExpiraEm { get; private set; }
    public DateTimeOffset? RevogadoEm { get; private set; }
    /// <summary>Preenchido só quando foi trocado por um novo (não quando o usuário saiu).</summary>
    public DateTimeOffset? RotacionadoEm { get; private set; }
    public string? Dispositivo { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    public const int DispositivoMax = 100;

    private RefreshToken() { }

    public RefreshToken(Guid usuarioId, string tokenHash, DateTimeOffset expiraEm, string? dispositivo)
    {
        UsuarioId = usuarioId;
        TokenHash = tokenHash;
        ExpiraEm = expiraEm;
        Dispositivo = dispositivo?.Length > DispositivoMax ? dispositivo[..DispositivoMax] : dispositivo;
    }

    /// <summary>
    /// Se a resposta da renovação se perde na rede, o app só tem o token antigo.
    /// Por um tempo curto depois da troca ele ainda vale, para o usuário não cair do login.
    /// </summary>
    public static readonly TimeSpan ToleranciaRotacao = TimeSpan.FromMinutes(2);

    public bool PodeRenovar(DateTimeOffset agora) =>
        Ativo(agora) || (ExpiraEm > agora && RotacionadoEm is { } r && agora - r <= ToleranciaRotacao);

    public void Rotacionar(DateTimeOffset agora)
    {
        RotacionadoEm ??= agora;
        Revogar(agora);
    }

    /// <summary>Ao sair da conta, o token antigo perde a tolerância na hora.</summary>
    public void EncerrarTolerancia() => RotacionadoEm = null;

    public bool Ativo(DateTimeOffset agora) => RevogadoEm is null && ExpiraEm > agora;

    public void Revogar(DateTimeOffset agora)
    {
        RevogadoEm ??= agora;
        AtualizadoEm = agora;
    }
}
