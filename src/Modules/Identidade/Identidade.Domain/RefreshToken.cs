namespace Identidade.Domain;

public class RefreshToken
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public string TokenHash { get; private set; } = "";
    public DateTimeOffset ExpiraEm { get; private set; }
    public DateTimeOffset? RevogadoEm { get; private set; }
    public string? Dispositivo { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    private RefreshToken() { }

    public RefreshToken(Guid usuarioId, string tokenHash, DateTimeOffset expiraEm, string? dispositivo)
    {
        UsuarioId = usuarioId;
        TokenHash = tokenHash;
        ExpiraEm = expiraEm;
        Dispositivo = dispositivo;
    }

    public bool Ativo(DateTimeOffset agora) => RevogadoEm is null && ExpiraEm > agora;

    public void Revogar(DateTimeOffset agora)
    {
        RevogadoEm ??= agora;
        AtualizadoEm = agora;
    }
}
