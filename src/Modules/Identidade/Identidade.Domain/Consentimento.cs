namespace Identidade.Domain;

public static class TiposConsentimento
{
    public const string TermosUso = "termos_uso";
    public const string Privacidade = "privacidade";
    public const string DadosSaude = "dados_saude";
    public const string CompartilharComProfissional = "compartilhar_com_profissional";
}

// RN-002 / RN-003
public class Consentimento
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public string Tipo { get; private set; } = "";
    public string VersaoDocumento { get; private set; } = "";
    public DateTimeOffset AceitoEm { get; private set; }
    public DateTimeOffset? RevogadoEm { get; private set; }
    public Guid? ProfissionalId { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    private Consentimento() { }

    public Consentimento(Guid usuarioId, string tipo, string versaoDocumento, DateTimeOffset aceitoEm)
    {
        UsuarioId = usuarioId;
        Tipo = tipo;
        VersaoDocumento = versaoDocumento;
        AceitoEm = aceitoEm;
    }

    public void Revogar(DateTimeOffset agora)
    {
        RevogadoEm ??= agora;
        AtualizadoEm = agora;
    }
}
