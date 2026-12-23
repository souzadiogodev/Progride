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

    public Task<List<Consentimento>> ConsentimentosVigentesAsync(Guid usuarioId, string tipo, CancellationToken ct) =>
        db.Consentimentos.Where(c => c.UsuarioId == usuarioId && c.Tipo == tipo && c.RevogadoEm == null).ToListAsync(ct);

    public Task<List<RefreshToken>> TokensRotacionadosAsync(Guid usuarioId, DateTimeOffset desde, CancellationToken ct) =>
        db.RefreshTokens.Where(t => t.UsuarioId == usuarioId && t.RotacionadoEm >= desde).ToListAsync(ct);

    public Task<List<RefreshToken>> TokensAtivosAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct) =>
        db.RefreshTokens.Where(t => t.UsuarioId == usuarioId && t.RevogadoEm == null && t.ExpiraEm > agora).ToListAsync(ct);

    public void Adicionar(Usuario usuario) => db.Usuarios.Add(usuario);
    public void Adicionar(RefreshToken token) => db.RefreshTokens.Add(token);
    public void Adicionar(Consentimento consentimento) => db.Consentimentos.Add(consentimento);

    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
