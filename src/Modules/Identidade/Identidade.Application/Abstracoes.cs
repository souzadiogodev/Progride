using Identidade.Domain;

namespace Identidade.Application;

public interface IRepositorioIdentidade
{
    Task<Usuario?> ObterPorEmailAsync(string emailNormalizado, CancellationToken ct);
    Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken ct);
    Task<bool> EmailExisteAsync(string emailNormalizado, CancellationToken ct);
    Task<RefreshToken?> ObterRefreshTokenAsync(string tokenHash, CancellationToken ct);
    /// <summary>Consentimentos do tipo ainda não revogados (dois pedidos simultâneos podem gravar mais de um).</summary>
    Task<List<Consentimento>> ConsentimentosVigentesAsync(Guid usuarioId, string tipo, CancellationToken ct);
    /// <summary>Tokens do usuário trocados a partir de <paramref name="desde"/>.</summary>
    Task<List<RefreshToken>> TokensRotacionadosAsync(Guid usuarioId, DateTimeOffset desde, CancellationToken ct);
    Task<List<RefreshToken>> TokensAtivosAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct);
    void Adicionar(Usuario usuario);
    void Adicionar(RefreshToken token);
    void Adicionar(Consentimento consentimento);
    Task SalvarAsync(CancellationToken ct);
}

public interface IGeradorTokens
{
    /// <param name="sessaoId">Refresh token emitido junto: identifica o aparelho deste acesso.</param>
    TokenAcesso GerarAcesso(Usuario usuario, Guid sessaoId);
    /// <summary>Gera um refresh token aleatório; retorna o valor (para o cliente) e o hash (para o banco).</summary>
    (string Valor, string Hash) GerarRefresh();
    string Hash(string valorRefresh);
    TimeSpan DuracaoRefresh { get; }
}

public record TokenAcesso(string Token, DateTimeOffset ExpiraEm);
