using Identidade.Domain;

namespace Identidade.Application;

public interface IRepositorioIdentidade
{
    Task<Usuario?> ObterPorEmailAsync(string emailNormalizado, CancellationToken ct);
    Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken ct);
    Task<bool> EmailExisteAsync(string emailNormalizado, CancellationToken ct);
    Task<RefreshToken?> ObterRefreshTokenAsync(string tokenHash, CancellationToken ct);
    void Adicionar(Usuario usuario);
    void Adicionar(RefreshToken token);
    void Adicionar(Consentimento consentimento);
    Task SalvarAsync(CancellationToken ct);
}

public interface IGeradorTokens
{
    TokenAcesso GerarAcesso(Usuario usuario);
    /// <summary>Gera um refresh token aleatório; retorna o valor (para o cliente) e o hash (para o banco).</summary>
    (string Valor, string Hash) GerarRefresh();
    string Hash(string valorRefresh);
    TimeSpan DuracaoRefresh { get; }
}

public record TokenAcesso(string Token, DateTimeOffset ExpiraEm);
