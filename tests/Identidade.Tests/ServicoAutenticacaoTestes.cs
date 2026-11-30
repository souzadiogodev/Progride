using Identidade.Application;
using Identidade.Domain;
using Microsoft.AspNetCore.Identity;

namespace Identidade.Tests;

public class ServicoAutenticacaoTestes
{
    private readonly RepositorioFalso _repo = new();
    private readonly ServicoAutenticacao _servico;

    public ServicoAutenticacaoTestes() =>
        _servico = new ServicoAutenticacao(_repo, new TokensFalsos(), new PasswordHasher<Usuario>(), TimeProvider.System);

    private Task<RespostaAutenticacao> Registrar(string email = "a@b.com", bool aceita = true) =>
        _servico.RegistrarAsync(new RegistrarRequisicao("Diogo", email, "senha-forte", aceita, "teste"), default);

    [Fact]
    public async Task Registrar_grava_consentimentos_de_termos_e_privacidade() // RN-002
    {
        await Registrar();
        Assert.Equal([TiposConsentimento.TermosUso, TiposConsentimento.Privacidade], _repo.Consentimentos.Select(c => c.Tipo));
    }

    [Fact]
    public async Task Registrar_sem_aceitar_termos_falha() // RN-002
    {
        await Assert.ThrowsAsync<ErroAutenticacao>(() => Registrar(aceita: false));
    }

    [Fact]
    public async Task Email_duplicado_ignora_maiusculas() // RN-001
    {
        await Registrar("a@b.com");
        await Assert.ThrowsAsync<ErroAutenticacao>(() => Registrar(" A@B.COM "));
    }

    [Fact]
    public async Task Login_com_senha_errada_falha()
    {
        await Registrar();
        await Assert.ThrowsAsync<ErroAutenticacao>(() =>
            _servico.LoginAsync(new LoginRequisicao("a@b.com", "errada!!", null), default));
    }

    [Fact]
    public async Task Renovar_rotaciona_e_revoga_o_token_anterior()
    {
        var r = await Registrar();
        var nova = await _servico.RenovarAsync(new RenovarRequisicao(r.RefreshToken, null), default);

        Assert.NotEqual(r.RefreshToken, nova.RefreshToken);
        await Assert.ThrowsAsync<ErroAutenticacao>(() =>
            _servico.RenovarAsync(new RenovarRequisicao(r.RefreshToken, null), default));
    }

    [Fact]
    public async Task Sair_revoga_o_refresh_token()
    {
        var r = await Registrar();
        await _servico.SairAsync(new SairRequisicao(r.RefreshToken), default);
        await Assert.ThrowsAsync<ErroAutenticacao>(() =>
            _servico.RenovarAsync(new RenovarRequisicao(r.RefreshToken, null), default));
    }

    private class RepositorioFalso : IRepositorioIdentidade
    {
        public List<Usuario> Usuarios { get; } = [];
        public List<RefreshToken> Tokens { get; } = [];
        public List<Consentimento> Consentimentos { get; } = [];

        public Task<Usuario?> ObterPorEmailAsync(string e, CancellationToken ct) => Task.FromResult(Usuarios.FirstOrDefault(u => u.Email == e));
        public Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Usuarios.FirstOrDefault(u => u.Id == id));
        public Task<bool> EmailExisteAsync(string e, CancellationToken ct) => Task.FromResult(Usuarios.Any(u => u.Email == e));
        public Task<RefreshToken?> ObterRefreshTokenAsync(string h, CancellationToken ct) => Task.FromResult(Tokens.FirstOrDefault(t => t.TokenHash == h));
        public void Adicionar(Usuario u) => Usuarios.Add(u);
        public void Adicionar(RefreshToken t) => Tokens.Add(t);
        public void Adicionar(Consentimento c) => Consentimentos.Add(c);
        public Task SalvarAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private class TokensFalsos : IGeradorTokens
    {
        public TimeSpan DuracaoRefresh => TimeSpan.FromDays(30);
        public TokenAcesso GerarAcesso(Usuario u) => new("jwt", DateTimeOffset.UtcNow.AddMinutes(15));
        public (string Valor, string Hash) GerarRefresh() { var v = Guid.NewGuid().ToString(); return (v, Hash(v)); }
        public string Hash(string v) => "h:" + v;
    }
}
