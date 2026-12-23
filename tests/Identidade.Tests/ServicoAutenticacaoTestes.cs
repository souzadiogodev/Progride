using Identidade.Application;
using Identidade.Domain;
using Microsoft.AspNetCore.Identity;

namespace Identidade.Tests;

public class ServicoAutenticacaoTestes
{
    private readonly RepositorioFalso _repo = new();
    private readonly ServicoAutenticacao _servico;
    private readonly Relogio _relogio = new();

    private sealed class Relogio : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    public ServicoAutenticacaoTestes() =>
        _servico = new ServicoAutenticacao(_repo, new TokensFalsos(), new PasswordHasher<Usuario>(), _relogio);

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
        _relogio.Agora += RefreshToken.ToleranciaRotacao + TimeSpan.FromSeconds(1);
        await Assert.ThrowsAsync<ErroAutenticacao>(() =>
            _servico.RenovarAsync(new RenovarRequisicao(r.RefreshToken, null), default));
    }

    [Fact] // a resposta da renovação se perdeu: o app só tem o token antigo
    public async Task Token_recem_trocado_ainda_renova_por_pouco_tempo()
    {
        var r = await Registrar();
        await _servico.RenovarAsync(new RenovarRequisicao(r.RefreshToken, null), default);
        _relogio.Agora += TimeSpan.FromSeconds(30);
        var denovo = await _servico.RenovarAsync(new RenovarRequisicao(r.RefreshToken, null), default);
        Assert.NotEqual(r.RefreshToken, denovo.RefreshToken);
    }

    [Fact] // RN-003
    public async Task Consentimento_de_saude_e_especifico_e_pode_ser_revogado()
    {
        var id = (await Registrar()).Usuario.Id;
        var perfil = new ServicoPerfil(_repo, _relogio);
        Assert.False(await perfil.ConsentiuSaudeAsync(id, default));
        await perfil.ConsentirSaudeAsync(id, default);
        await perfil.ConsentirSaudeAsync(id, default);
        Assert.Single(_repo.Consentimentos, c => c.Tipo == TiposConsentimento.DadosSaude);
        await perfil.RevogarSaudeAsync(id, default);
        Assert.False(await perfil.ConsentiuSaudeAsync(id, default));
    }

    [Fact] // dois toques em "Autorizar" gravam dois registros: retirar precisa revogar os dois
    public async Task Revogar_consentimento_vale_para_registros_duplicados()
    {
        var id = (await Registrar()).Usuario.Id;
        for (var i = 0; i < 2; i++) _repo.Adicionar(new Consentimento(id, TiposConsentimento.DadosSaude, "1", _relogio.Agora));
        var perfil = new ServicoPerfil(_repo, _relogio);
        await perfil.RevogarSaudeAsync(id, default);
        Assert.False(await perfil.ConsentiuSaudeAsync(id, default));
    }

    [Fact]
    public async Task Sair_encerra_a_tolerancia_do_token_recem_trocado()
    {
        var r = await Registrar();
        var nova = await _servico.RenovarAsync(new RenovarRequisicao(r.RefreshToken, null), default);
        await _servico.SairAsync(new SairRequisicao(nova.RefreshToken), default);
        await Assert.ThrowsAsync<ErroAutenticacao>(() => _servico.RenovarAsync(new RenovarRequisicao(r.RefreshToken, null), default));
    }

    [Fact] // entradas gigantes não chegam ao hash nem ao token
    public async Task Cadastro_e_login_recusam_textos_gigantes()
    {
        var gigante = new string('a', 1000);
        await Assert.ThrowsAsync<ErroAutenticacao>(() => _servico.RegistrarAsync(new(gigante, "x@y.z", "senha-boa-1", true, null), default));
        await Assert.ThrowsAsync<ErroAutenticacao>(() => _servico.RegistrarAsync(new("X", gigante + "@y.z", "senha-boa-1", true, null), default));
        await Assert.ThrowsAsync<ErroAutenticacao>(() => _servico.RegistrarAsync(new("X", "x@y.z", gigante, true, null), default));
        await Assert.ThrowsAsync<ErroAutenticacao>(() => _servico.LoginAsync(new("x@y.z", gigante, null), default));
        Assert.Equal(RefreshToken.DispositivoMax, new RefreshToken(Guid.NewGuid(), "h", _relogio.Agora, gigante).Dispositivo!.Length);
    }

    [Fact] // RN-008
    public async Task Trocar_senha_derruba_as_outras_sessoes_e_mantem_a_de_quem_trocou()
    {
        var r = await Registrar();
        var trocada = await _servico.LoginAsync(new("a@b.com", "senha-forte", "outro"), default);
        var outra = await _servico.RenovarAsync(new(trocada.RefreshToken, null), default); // 'trocada' ainda na tolerância

        var nova = await _servico.TrocarSenhaAsync(r.Usuario.Id, null, new("senha-forte", "senha-nova-1"), default);

        foreach (var antigo in new[] { r, trocada, outra })
            await Assert.ThrowsAsync<ErroAutenticacao>(() => _servico.RenovarAsync(new(antigo.RefreshToken, null), default));
        await _servico.RenovarAsync(new(nova.RefreshToken, null), default);
        await Assert.ThrowsAsync<ErroAutenticacao>(() => _servico.LoginAsync(new("a@b.com", "senha-forte", null), default));
        await _servico.LoginAsync(new("a@b.com", "senha-nova-1", null), default);
    }

    [Theory] // RN-008
    [InlineData("errada!!", "senha-nova-1")]
    [InlineData("senha-forte", "curta")]
    [InlineData("senha-forte", "senha-forte")]
    public async Task Troca_de_senha_invalida_nao_muda_nada(string atual, string nova)
    {
        var r = await Registrar();
        await Assert.ThrowsAsync<ErroAutenticacao>(() => _servico.TrocarSenhaAsync(r.Usuario.Id, null, new(atual, nova), default));
        await _servico.LoginAsync(new("a@b.com", "senha-forte", null), default);
        await _servico.RenovarAsync(new(r.RefreshToken, null), default);
    }

    [Fact] // RN-008
    public async Task Encerrar_outras_sessoes_nao_mexe_na_conta_de_outro_usuario()
    {
        var r = await Registrar();
        await _servico.LoginAsync(new("a@b.com", "senha-forte", "outro"), default);
        var vizinho = await Registrar("v@b.com");
        var id = _repo.Tokens[0].Id;
        Assert.Equal(2, (await _servico.SessoesAsync(r.Usuario.Id, id, default)).Count);

        await _servico.EncerrarOutrasSessoesAsync(r.Usuario.Id, id, default);

        var s = Assert.Single(await _servico.SessoesAsync(r.Usuario.Id, null, default));
        Assert.Equal("teste", s.Dispositivo);
        await _servico.RenovarAsync(new(vizinho.RefreshToken, null), default);
    }

    [Fact] // T02
    public async Task Dados_pessoais_sao_opcionais_e_validados()
    {
        var id = (await Registrar()).Usuario.Id;
        var perfil = new ServicoPerfil(_repo, _relogio);
        await perfil.AlterarDadosAsync(id, new DadosPessoaisDto(null, null, null, null, null, null), default);
        var d = await perfil.AlterarDadosAsync(id, new DadosPessoaisDto("masculino", new DateOnly(1995, 5, 1), 178, "intermediario", 5, "secar"), default);
        Assert.Equal(178, d!.AlturaCm);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            perfil.AlterarDadosAsync(id, d with { DiasPorSemana = 8 }, default));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            perfil.AlterarDadosAsync(id, d with { DataNascimento = new DateOnly(2999, 1, 1) }, default));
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
        public Task<List<Consentimento>> ConsentimentosVigentesAsync(Guid u, string tipo, CancellationToken ct) =>
            Task.FromResult(Consentimentos.Where(c => c.UsuarioId == u && c.Tipo == tipo && c.RevogadoEm is null).ToList());
        public Task<List<RefreshToken>> TokensRotacionadosAsync(Guid u, DateTimeOffset desde, CancellationToken ct) =>
            Task.FromResult(Tokens.Where(t => t.UsuarioId == u && t.RotacionadoEm >= desde).ToList());
        public Task<List<RefreshToken>> TokensAtivosAsync(Guid u, DateTimeOffset agora, CancellationToken ct) =>
            Task.FromResult(Tokens.Where(t => t.UsuarioId == u && t.Ativo(agora)).ToList());
        public void Adicionar(Usuario u) => Usuarios.Add(u);
        public void Adicionar(RefreshToken t) => Tokens.Add(t);
        public void Adicionar(Consentimento c) => Consentimentos.Add(c);
        public Task SalvarAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private class TokensFalsos : IGeradorTokens
    {
        public TimeSpan DuracaoRefresh => TimeSpan.FromDays(30);
        public TokenAcesso GerarAcesso(Usuario u, Guid sessaoId) => new("jwt", DateTimeOffset.UtcNow.AddMinutes(15));
        public (string Valor, string Hash) GerarRefresh() { var v = Guid.NewGuid().ToString(); return (v, Hash(v)); }
        public string Hash(string v) => "h:" + v;
    }
}
