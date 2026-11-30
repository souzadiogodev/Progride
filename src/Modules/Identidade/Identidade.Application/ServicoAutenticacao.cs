using Identidade.Domain;
using Microsoft.AspNetCore.Identity;

namespace Identidade.Application;

public record RegistrarRequisicao(string Nome, string Email, string Senha, bool AceitaTermos, string? Dispositivo);
public record LoginRequisicao(string Email, string Senha, string? Dispositivo);
public record RenovarRequisicao(string RefreshToken, string? Dispositivo);
public record SairRequisicao(string RefreshToken);
public record RespostaAutenticacao(string AccessToken, DateTimeOffset ExpiraEm, string RefreshToken, UsuarioResumo Usuario);
public record UsuarioResumo(Guid Id, string Nome, string Email, IReadOnlyList<string> Papeis);

public class ErroAutenticacao(string mensagem) : Exception(mensagem);

public class ServicoAutenticacao(
    IRepositorioIdentidade repositorio,
    IGeradorTokens tokens,
    IPasswordHasher<Usuario> hasher,
    TimeProvider relogio)
{
    public const string VersaoTermos = "2026-11-30";
    public const int TamanhoMinimoSenha = 8;
    private const string MensagemCredenciais = "E-mail ou senha incorretos.";
    private const string MensagemSessao = "Sessão expirada. Entre novamente.";

    public async Task<RespostaAutenticacao> RegistrarAsync(RegistrarRequisicao req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Nome)) throw new ErroAutenticacao("Informe o nome.");
        if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@')) throw new ErroAutenticacao("E-mail inválido.");
        if ((req.Senha ?? "").Length < TamanhoMinimoSenha)
            throw new ErroAutenticacao($"A senha deve ter pelo menos {TamanhoMinimoSenha} caracteres.");
        // RN-002: aceite obrigatório de Termos de Uso e Política de Privacidade
        if (!req.AceitaTermos) throw new ErroAutenticacao("É preciso aceitar os Termos de Uso e a Política de Privacidade.");

        var email = Usuario.NormalizarEmail(req.Email);
        if (await repositorio.EmailExisteAsync(email, ct)) throw new ErroAutenticacao("Já existe uma conta com este e-mail.");

        var usuario = new Usuario(req.Nome, email);
        usuario.DefinirSenhaHash(hasher.HashPassword(usuario, req.Senha!));
        repositorio.Adicionar(usuario);

        var agora = relogio.GetUtcNow();
        repositorio.Adicionar(new Consentimento(usuario.Id, TiposConsentimento.TermosUso, VersaoTermos, agora));
        repositorio.Adicionar(new Consentimento(usuario.Id, TiposConsentimento.Privacidade, VersaoTermos, agora));

        return await EmitirAsync(usuario, req.Dispositivo, ct);
    }

    public async Task<RespostaAutenticacao> LoginAsync(LoginRequisicao req, CancellationToken ct)
    {
        var usuario = await repositorio.ObterPorEmailAsync(Usuario.NormalizarEmail(req.Email ?? ""), ct);
        if (usuario is null || usuario.ExcluidoEm is not null) throw new ErroAutenticacao(MensagemCredenciais);

        var resultado = hasher.VerifyHashedPassword(usuario, usuario.SenhaHash, req.Senha ?? "");
        if (resultado == PasswordVerificationResult.Failed) throw new ErroAutenticacao(MensagemCredenciais);
        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
            usuario.DefinirSenhaHash(hasher.HashPassword(usuario, req.Senha!));

        return await EmitirAsync(usuario, req.Dispositivo, ct);
    }

    /// <summary>Rotaciona o refresh token: o atual é revogado e um novo é emitido.</summary>
    public async Task<RespostaAutenticacao> RenovarAsync(RenovarRequisicao req, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var atual = await repositorio.ObterRefreshTokenAsync(tokens.Hash(req.RefreshToken ?? ""), ct);
        if (atual is null || !atual.Ativo(agora)) throw new ErroAutenticacao(MensagemSessao);

        var usuario = await repositorio.ObterPorIdAsync(atual.UsuarioId, ct);
        if (usuario is null || usuario.ExcluidoEm is not null) throw new ErroAutenticacao(MensagemSessao);

        atual.Revogar(agora);
        return await EmitirAsync(usuario, req.Dispositivo ?? atual.Dispositivo, ct);
    }

    public async Task SairAsync(SairRequisicao req, CancellationToken ct)
    {
        var atual = await repositorio.ObterRefreshTokenAsync(tokens.Hash(req.RefreshToken ?? ""), ct);
        if (atual is null) return;
        atual.Revogar(relogio.GetUtcNow());
        await repositorio.SalvarAsync(ct);
    }

    public async Task<UsuarioResumo?> ObterPerfilAsync(Guid usuarioId, CancellationToken ct)
    {
        var u = await repositorio.ObterPorIdAsync(usuarioId, ct);
        return u is null ? null : new UsuarioResumo(u.Id, u.Nome, u.Email, u.Papeis);
    }

    private async Task<RespostaAutenticacao> EmitirAsync(Usuario usuario, string? dispositivo, CancellationToken ct)
    {
        var acesso = tokens.GerarAcesso(usuario);
        var (valor, hash) = tokens.GerarRefresh();
        repositorio.Adicionar(new RefreshToken(usuario.Id, hash, relogio.GetUtcNow() + tokens.DuracaoRefresh, dispositivo));
        await repositorio.SalvarAsync(ct);
        return new RespostaAutenticacao(acesso.Token, acesso.ExpiraEm, valor,
            new UsuarioResumo(usuario.Id, usuario.Nome, usuario.Email, usuario.Papeis));
    }
}
