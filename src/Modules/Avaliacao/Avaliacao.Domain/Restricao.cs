namespace Avaliacao.Domain;

/// <summary>RN-050 / RN-051: restrição ou lesão do usuário. Ativa trava a progressão do grupo (RN-047) e gera alerta (RN-030).</summary>
public class Restricao
{
    public const string Ativa = "ativa";
    public const string Resolvida = "resolvida";

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public Guid? GrupoMuscularId { get; private set; }
    public string? Regiao { get; private set; }
    public string Descricao { get; private set; } = "";
    public string? Orientacao { get; private set; }
    public string Status { get; private set; } = Ativa;
    public DateTimeOffset InicioEm { get; private set; }
    public DateTimeOffset? ResolvidaEm { get; private set; }
    public Guid? ResolvidaPorId { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    public const int TextoMax = 500;

    private Restricao() { }

    public Restricao(Guid usuarioId, Guid? grupoMuscularId, string? regiao, string descricao, string? orientacao, DateTimeOffset inicioEm)
    {
        if (string.IsNullOrWhiteSpace(descricao)) throw new ArgumentException("Descreva a restrição.");
        // RN-050A: sem o grupo muscular, a restrição não geraria alerta (RN-030) nem travaria a carga (RN-047).
        if (grupoMuscularId is null) throw new ArgumentException("Informe o grupo muscular da restrição.");
        if (new[] { descricao, orientacao, regiao }.Any(t => t?.Length > TextoMax)) throw new ArgumentException($"Texto muito longo (máx. {TextoMax}).");
        UsuarioId = usuarioId;
        GrupoMuscularId = grupoMuscularId;
        Regiao = regiao;
        Descricao = descricao.Trim();
        Orientacao = orientacao?.Trim();
        InicioEm = inicioEm;
    }

    public void Resolver(Guid porId, DateTimeOffset agora)
    {
        if (Status == Resolvida) return;
        Status = Resolvida;
        ResolvidaEm = agora;
        ResolvidaPorId = porId;
        AtualizadoEm = agora;
    }
}
