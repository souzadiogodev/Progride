using Identidade.Application;
using Identidade.Domain;
using Microsoft.EntityFrameworkCore;

namespace Identidade.Infrastructure.Persistencia;

internal class RepositorioIdentidade(IdentidadeDbContext db) : IRepositorioIdentidade
{
    public Task<Usuario?> ObterPorEmailAsync(string emailNormalizado, CancellationToken ct) =>
        db.Usuarios.FirstOrDefaultAsync(u => u.Email == emailNormalizado, ct);

    public Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        db.Usuarios.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<bool> EmailExisteAsync(string emailNormalizado, CancellationToken ct) =>
        db.Usuarios.AnyAsync(u => u.Email == emailNormalizado, ct);

    public Task<RefreshToken?> ObterRefreshTokenAsync(string tokenHash, CancellationToken ct) =>
        db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public void Adicionar(Usuario usuario) => db.Usuarios.Add(usuario);
    public void Adicionar(RefreshToken token) => db.RefreshTokens.Add(token);
    public void Adicionar(Consentimento consentimento) => db.Consentimentos.Add(consentimento);

    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
