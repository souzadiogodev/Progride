using Identidade.Domain;
using Microsoft.AspNetCore.Identity;

namespace Identidade.Application;

public record RegistrarRequisicao(string Nome, string Email, string Senha, bool AceitaTermos, string? Dispositivo);
public record LoginRequisicao(string Email, string Senha, string? Dispositivo);
public record RenovarRequisicao(string RefreshToken, string? Dispositivo);
public record SairRequisicao(string RefreshToken);
public record TrocarSenhaRequisicao(string SenhaAtual, string NovaSenha);
/// <summary>Um aparelho com a conta aberta. O token é trocado a cada renovação, então a criação dele é o último uso.</summary>
public record SessaoDto(Guid Id, string? Dispositivo, DateTimeOffset UltimoUso, bool Atual);
public record RespostaAutenticacao(string AccessToken, DateTimeOffset ExpiraEm, string RefreshToken, UsuarioResumo Usuario);
public record UsuarioResumo(Guid Id, string Nome, string Email, IReadOnlyList<string> Papeis,
    bool OnboardingConcluido, bool ConsentiuSaude, string? Objetivo)
{
    public static UsuarioResumo De(Usuario u, bool consentiuSaude) =>
        new(u.Id, u.Nome, u.Email, u.Papeis, u.OnboardingEm is not null, consentiuSaude, u.Objetivo);
}

public class ErroAutenticacao(string mensagem) : Exception(mensagem);

public class ServicoAutenticacao(
    IRepositorioIdentidade repositorio,
    IGeradorTokens tokens,
    IPasswordHasher<Usuario> hasher,
    TimeProvider relogio)
{
    public const string VersaoTermos = "2026-11-30";
    public const int TamanhoMinimoSenha = 8;
    /// <summary>Limita o custo do hash; bem acima de qualquer gerador de senhas.</summary>
    public const int TamanhoMaximoSenha = 128;
    private const string MensagemCredenciais = "E-mail ou senha incorretos.";
    private const string MensagemSessao = "Sessão expirada. Entre novamente.";

    public async Task<RespostaAutenticacao> RegistrarAsync(RegistrarRequisicao req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Nome)) throw new ErroAutenticacao("Informe o nome.");
        if (req.Nome.Length > Usuario.NomeMax) throw new ErroAutenticacao($"Nome muito longo (máx. {Usuario.NomeMax}).");
        if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@') || req.Email.Length > Usuario.EmailMax) throw new ErroAutenticacao("E-mail inválido.");
        ValidarNovaSenha(req.Senha);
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
        if (req.Senha?.Length > TamanhoMaximoSenha) throw new ErroAutenticacao(MensagemCredenciais);
        var usuario = await repositorio.ObterPorEmailAsync(Usuario.NormalizarEmail(req.Email ?? ""), ct);
        if (usuario is null || usuario.ExcluidoEm is not null)
        {
            // Mesmo trabalho de uma senha errada: o tempo de resposta não revela quais e-mails têm conta.
            hasher.HashPassword(new Usuario("", ""), req.Senha ?? "");
            throw new ErroAutenticacao(MensagemCredenciais);
        }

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
        if (atual is null || !atual.PodeRenovar(agora)) throw new ErroAutenticacao(MensagemSessao);

        var usuario = await repositorio.ObterPorIdAsync(atual.UsuarioId, ct);
        if (usuario is null || usuario.ExcluidoEm is not null) throw new ErroAutenticacao(MensagemSessao);

        atual.Rotacionar(agora);
        return await EmitirAsync(usuario, req.Dispositivo ?? atual.Dispositivo, ct);
    }

    public async Task SairAsync(SairRequisicao req, CancellationToken ct)
    {
        var atual = await repositorio.ObterRefreshTokenAsync(tokens.Hash(req.RefreshToken ?? ""), ct);
        if (atual is null) return;
        var agora = relogio.GetUtcNow();
        atual.Revogar(agora);
        await EncerrarToleranciasAsync(atual.UsuarioId, agora, ct);
        await repositorio.SalvarAsync(ct);
    }

    /// <summary>RN-008: exige a senha atual, derruba todas as sessões e abre uma nova para quem trocou.</summary>
    public async Task<RespostaAutenticacao> TrocarSenhaAsync(Guid usuarioId, Guid? sessaoId, TrocarSenhaRequisicao req, CancellationToken ct)
    {
        var usuario = await ObterAtivoAsync(usuarioId, ct);
        if (req.SenhaAtual is null || req.SenhaAtual.Length > TamanhoMaximoSenha
            || hasher.VerifyHashedPassword(usuario, usuario.SenhaHash, req.SenhaAtual) == PasswordVerificationResult.Failed)
            throw new ErroAutenticacao("Senha atual incorreta.");
        ValidarNovaSenha(req.NovaSenha);
        if (req.NovaSenha == req.SenhaAtual) throw new ErroAutenticacao("A nova senha precisa ser diferente da atual.");

        usuario.DefinirSenhaHash(hasher.HashPassword(usuario, req.NovaSenha));
        return await RecomecarSessoesAsync(usuario, sessaoId, ct);
    }

    /// <summary>RN-008: "sair dos outros aparelhos".</summary>
    public async Task<RespostaAutenticacao> EncerrarOutrasSessoesAsync(Guid usuarioId, Guid? sessaoId, CancellationToken ct) =>
        await RecomecarSessoesAsync(await ObterAtivoAsync(usuarioId, ct), sessaoId, ct);

    public async Task<IReadOnlyList<SessaoDto>> SessoesAsync(Guid usuarioId, Guid? sessaoId, CancellationToken ct) =>
        (await repositorio.TokensAtivosAsync(usuarioId, relogio.GetUtcNow(), ct))
            .Select(t => new SessaoDto(t.Id, t.Dispositivo, t.CriadoEm, t.Id == sessaoId))
            .OrderByDescending(s => s.Atual).ThenByDescending(s => s.UltimoUso).ToList();

    /// <summary>
    /// Revoga tudo e emite um token novo, em vez de poupar o atual: com duas abas abertas, o token
    /// deste pedido pode já ter sido trocado pela outra.
    /// </summary>
    private async Task<RespostaAutenticacao> RecomecarSessoesAsync(Usuario usuario, Guid? sessaoId, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var ativos = await repositorio.TokensAtivosAsync(usuario.Id, agora, ct);
        var dispositivo = ativos.FirstOrDefault(t => t.Id == sessaoId)?.Dispositivo;
        foreach (var t in ativos) t.Revogar(agora);
        await EncerrarToleranciasAsync(usuario.Id, agora, ct);
        return await EmitirAsync(usuario, dispositivo, ct);
    }

    private async Task EncerrarToleranciasAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct)
    {
        foreach (var antigo in await repositorio.TokensRotacionadosAsync(usuarioId, agora - RefreshToken.ToleranciaRotacao, ct))
            antigo.EncerrarTolerancia();
    }

    private async Task<Usuario> ObterAtivoAsync(Guid id, CancellationToken ct) =>
        await repositorio.ObterPorIdAsync(id, ct) is { ExcluidoEm: null } u ? u : throw new ErroAutenticacao(MensagemSessao);

    private static void ValidarNovaSenha(string? senha)
    {
        if ((senha ?? "").Length < TamanhoMinimoSenha)
            throw new ErroAutenticacao($"A senha deve ter pelo menos {TamanhoMinimoSenha} caracteres.");
        if (senha!.Length > TamanhoMaximoSenha) throw new ErroAutenticacao($"A senha deve ter no máximo {TamanhoMaximoSenha} caracteres.");
    }

    private async Task<RespostaAutenticacao> EmitirAsync(Usuario usuario, string? dispositivo, CancellationToken ct)
    {
        var (valor, hash) = tokens.GerarRefresh();
        var sessao = new RefreshToken(usuario.Id, hash, relogio.GetUtcNow() + tokens.DuracaoRefresh, dispositivo);
        var acesso = tokens.GerarAcesso(usuario, sessao.Id);
        repositorio.Adicionar(sessao);
        await repositorio.SalvarAsync(ct);
        return new RespostaAutenticacao(acesso.Token, acesso.ExpiraEm, valor,
            UsuarioResumo.De(usuario, await repositorio.ConsentimentosVigentesAsync(usuario.Id, TiposConsentimento.DadosSaude, ct) is { Count: > 0 }));
    }
}
