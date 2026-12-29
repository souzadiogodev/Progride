using Academia.Application;
using Academia.Domain;
using Avaliacao.Application;
using Catalogo.Application;
using IA.Application;
using IA.Domain;
using IA.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Treino.Application;
using Treino.Domain;
using Treino.Infrastructure;

namespace IA.Tests;

/// <summary>PostgreSQL real com os módulos IA e Treino registrados como na API.</summary>
public sealed class BancoFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder().WithImage("postgres:17").Build();

    public IServiceCollection Servicos()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection([new("ConnectionStrings:Progride", _container.GetConnectionString())]).Build();
        return new ServiceCollection().AddModuloTreino(config).AddModuloIA(config);
    }

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var sp = Servicos().BuildServiceProvider();
        await sp.GetRequiredService<TreinoDbContext>().Database.MigrateAsync();
        await sp.GetRequiredService<IADbContext>().Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

public class PersonalTestes(BancoFixture banco) : IClassFixture<BancoFixture>
{
    private sealed class Relogio : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Agora;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class Dubles(Guid ombro, params ExercicioDto[] exs) : IConsultaCatalogo, IConsultaAcademia, IConsultaRestricoes
    {
        public HashSet<Guid> Evitados { get; } = [];
        public Task<IReadOnlyList<ExercicioDto>> ListarAsync(string? b, Guid? u, CancellationToken ct) => Task.FromResult<IReadOnlyList<ExercicioDto>>(exs);
        public Task<IReadOnlyDictionary<Guid, ExercicioDto>> ObterAsync(IEnumerable<Guid> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, ExercicioDto>>(exs.Where(e => ids.Contains(e.Id)).ToDictionary(e => e.Id));
        public Task<IReadOnlyList<GrupoMuscularDto>> GruposAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<GrupoMuscularDto>>([]);
        public Task<IReadOnlyDictionary<string, Degraus>> DegrausAsync(Guid u, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, Degraus>>(PerfilAcademia.CriarPadrao(u).Incrementos.ToDictionary(i => i.TipoEquipamento, Degraus.De));
        public Task<IReadOnlySet<Guid>> ExerciciosEvitadosAsync(Guid u, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(Evitados);
        public Task<IReadOnlyList<RestricaoDto>> AtivasAsync(Guid u, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RestricaoDto>>([new(Guid.NewGuid(), ombro, null, "Dor no ombro", null, "ativa", default, null)]);
    }

    private static readonly GrupoMuscularDto Peito = new(Guid.NewGuid(), "Peitoral", "superior"), Ombro = new(Guid.NewGuid(), "Deltoide", "superior");
    private static readonly ExercicioDto Supino = new(Guid.NewGuid(), "Supino", "barra", "x", "carga_reps", true, null, [Peito], [], []);
    private static readonly ExercicioDto Elevacao = new(Guid.NewGuid(), "Elevação", "halter", "x", "carga_reps", false, null, [Ombro], [], []);

    private readonly Relogio _relogio = new();
    private readonly Dubles _dubles = new(Ombro.Id, Supino, Elevacao);
    private readonly Guid _atleta = Guid.NewGuid();

    /// <summary>Cada chamada usa um escopo novo, como uma requisição.</summary>
    private async Task<T> NaApiAsync<TServico, T>(Func<TServico, Task<T>> acao) where TServico : notnull
    {
        var servicos = banco.Servicos();
        servicos.AddSingleton<TimeProvider>(_relogio).AddSingleton<IConsultaCatalogo>(_dubles).AddSingleton<IConsultaAcademia>(_dubles).AddSingleton<IConsultaRestricoes>(_dubles);
        await using var sp = servicos.BuildServiceProvider();
        await using var escopo = sp.CreateAsyncScope();
        return await acao(escopo.ServiceProvider.GetRequiredService<TServico>());
    }

    private Task<AberturaDto> IniciarAsync(bool consentiu = true, Guid? quem = null) =>
        NaApiAsync<ServicoAcompanhamento, AberturaDto>(s => s.IniciarAsync(quem ?? _atleta, consentiu, default));
    private Task<FichaDto?> EncerrarAsync(Guid id, string diario, string ficha, bool consentiu = true, Guid? quem = null) =>
        NaApiAsync<ServicoAcompanhamento, FichaDto?>(s => s.EncerrarAsync(quem ?? _atleta, id, new(diario, ficha), consentiu, default));
    private Task<MemoriaDto> MemoriaAsync(Guid? quem = null) => NaApiAsync<ServicoAcompanhamento, MemoriaDto>(s => s.MemoriaAsync(quem ?? _atleta, default));

    [Fact] // RN-077: a conversa nova lembra a anterior, e a ficha antiga fica guardada
    public async Task Lembra_da_conversa_anterior()
    {
        var primeira = await IniciarAsync();
        Assert.False(primeira.Retomado);
        Assert.Null(primeira.Ficha);
        await EncerrarAsync(primeira.AcompanhamentoId, "Combinamos trocar o crossover.", "Objetivo: secar.");
        _relogio.Agora = _relogio.Agora.AddDays(7);

        var segunda = await IniciarAsync();
        Assert.NotEqual(primeira.AcompanhamentoId, segunda.AcompanhamentoId);
        Assert.Equal((1, "Objetivo: secar."), (segunda.Ficha!.Versao, segunda.Ficha.Conteudo));
        Assert.Equal("Combinamos trocar o crossover.", Assert.Single(segunda.UltimosDiarios).Texto);

        await EncerrarAsync(segunda.AcompanhamentoId, "Trocou e gostou.", "Objetivo: secar. Prefere peck deck.");
        Assert.Equal([2, 1], (await MemoriaAsync()).Fichas.Select(f => f.Versao));
    }

    [Fact] // conversa que ficou sem encerrar é retomada; aberturas simultâneas não criam duas
    public async Task So_uma_conversa_aberta()
    {
        var aberturas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => IniciarAsync()));
        Assert.Single(aberturas.Select(a => a.AcompanhamentoId).Distinct());
        Assert.True((await IniciarAsync()).Retomado);
    }

    [Fact] // a resposta se perdeu e o encerramento foi reenviado
    public async Task Encerrar_de_novo_igual_confirma_e_diferente_recusa()
    {
        var id = (await IniciarAsync()).AcompanhamentoId;
        await EncerrarAsync(id, "Diário", "Ficha");
        Assert.Equal(1, (await EncerrarAsync(id, "Diário", "Ficha"))!.Versao);
        await Assert.ThrowsAsync<ArgumentException>(() => EncerrarAsync(id, "Outro", "Ficha"));
        Assert.Single((await MemoriaAsync()).Fichas);
    }

    [Fact] // RN-079: sem consentimento, o que pode citar saúde não volta para a conversa, mas o dono ainda vê
    public async Task Sem_consentimento_a_memoria_de_saude_nao_volta()
    {
        await EncerrarAsync((await IniciarAsync()).AcompanhamentoId, "Reclamou do ombro.", "Evitar supino por dor.");

        var semConsentimento = await IniciarAsync(consentiu: false);
        Assert.True(semConsentimento.MemoriaOmitida);
        Assert.Null(semConsentimento.Ficha);
        Assert.Empty(semConsentimento.UltimosDiarios);
        Assert.Single((await MemoriaAsync()).Fichas);

        await EncerrarAsync(semConsentimento.AcompanhamentoId, "Falamos de agenda.", "Treina 5x.", consentiu: false);
        var depois = await IniciarAsync(consentiu: false);
        Assert.Equal("Treina 5x.", depois.Ficha!.Conteudo);
        Assert.Equal("Falamos de agenda.", Assert.Single(depois.UltimosDiarios).Texto);
    }

    [Fact]
    public async Task Outro_usuario_nao_ve_nao_encerra_e_nao_apaga()
    {
        var outro = Guid.NewGuid();
        var id = (await IniciarAsync()).AcompanhamentoId;
        Assert.Null(await EncerrarAsync(id, "x", "x", quem: outro));
        await EncerrarAsync(id, "Diário", "Ficha");
        await NaApiAsync<ServicoAcompanhamento, bool>(async s => { await s.ApagarFichasAsync(outro, default); await s.ApagarDiariosAsync(outro, default); return true; });

        Assert.Empty((await MemoriaAsync(outro)).Fichas);
        Assert.Null((await IniciarAsync(quem: outro)).Ficha);
        var minha = await MemoriaAsync();
        Assert.Single(minha.Fichas);
        Assert.Single(minha.Diarios);
    }

    [Fact] // RN-077: apagar não derruba a conversa em andamento
    public async Task Dono_apaga_ficha_e_diario()
    {
        await EncerrarAsync((await IniciarAsync()).AcompanhamentoId, "Diário", "Ficha");
        var aberta = (await IniciarAsync()).AcompanhamentoId;
        await NaApiAsync<ServicoAcompanhamento, bool>(async s => { await s.ApagarFichasAsync(_atleta, default); await s.ApagarDiariosAsync(_atleta, default); return true; });

        var memoria = await MemoriaAsync();
        Assert.Empty(memoria.Fichas);
        Assert.Empty(memoria.Diarios);
        Assert.Equal(1, (await EncerrarAsync(aberta, "Novo", "Nova"))!.Versao);
    }

    [Fact]
    public async Task Ficha_de_mais_de_uma_pagina_ou_vazia_e_recusada_sem_encerrar()
    {
        var id = (await IniciarAsync()).AcompanhamentoId;
        await Assert.ThrowsAsync<ArgumentException>(() => EncerrarAsync(id, "ok", new string('a', FichaAtleta.ConteudoMax + 1)));
        await Assert.ThrowsAsync<ArgumentException>(() => EncerrarAsync(id, " ", "ok"));
        Assert.Equal(id, (await IniciarAsync()).AcompanhamentoId);
    }

    // ---- Rascunho (RN-070, RN-071, RN-078) ----

    private static PedidoRascunho Pedido(params ExercicioProposto[] exercicios) =>
        new("hipertrofia", 2, null, "Troca combinada", [2], [new("Push", 1, null, [.. exercicios])]);
    private static ExercicioProposto Proposto(ExercicioDto e, int series = 3) => new(e.Id, series, 8, 10, null, null, 90, null, null, null, null);
    private Task<MesocicloCriadoDto> CriarAsync(PedidoRascunho p) => NaApiAsync<ServicoRascunho, MesocicloCriadoDto>(s => s.CriarAsync(_atleta, p, default));
    private Task<MesocicloDto?> ObterAsync(Guid id) => NaApiAsync<ServicoMesociclos, MesocicloDto?>(s => s.ObterAsync(_atleta, id, default));

    /// <summary>Mês 1 ativo com o supino feito numa semana normal (40 e 42 kg) e depois num deload (30 kg).</summary>
    private async Task TreinarSupinoAsync()
    {
        var sessao = new Sessao { Nome = "Push", Ordem = 1, Exercicios = [new() { ExercicioId = Supino.Id, Ordem = 1 }] };
        var m = new Mesociclo
        {
            ClienteId = _atleta, AutorId = _atleta, Numero = 1, Fase = "hipertrofia", SemanasTotal = 4, DataInicio = new DateOnly(2026, 12, 21),
            Sessoes = [sessao], Semanas = [new() { Numero = 1 }, new() { Numero = 2, Tipo = TiposSemana.Deload }],
        };
        m.Ativar();
        SessaoExecutada Feita(int semana) => new() { Id = Guid.NewGuid(), SessaoId = sessao.Id, ClienteId = _atleta, SemanaNumero = semana, IniciadaEm = _relogio.Agora.AddDays(semana - 9) };
        SerieExecutada Serie(SessaoExecutada s, int n, decimal kg) => new()
        {
            Id = Guid.NewGuid(), SessaoExecutadaId = s.Id, ExercicioId = Supino.Id, NumeroSerie = n, CargaKg = kg, Reps = 10,
            EsforcoValor = Sensacao.Apertado, RegistradaEm = s.IniciadaEm, RecebidaEm = s.IniciadaEm,
        };
        var (normal, deload) = (Feita(1), Feita(2));
        await NaApiAsync<TreinoDbContext, int>(async db =>
        {
            db.AddRange(m, normal, deload);
            await db.SaveChangesAsync();
            db.AddRange(Serie(normal, 1, 40), Serie(normal, 2, 42), Serie(deload, 1, 30));
            return await db.SaveChangesAsync();
        });
    }

    [Fact] // a carga é a real da última semana normal; o deload tira uma série; o ativo não muda
    public async Task Rascunho_usa_a_carga_do_historico_e_nao_mexe_no_ativo()
    {
        await TreinarSupinoAsync();
        var criado = await CriarAsync(Pedido(Proposto(Supino)));

        Assert.Equal(("rascunho", "ia", 2, new DateOnly(2027, 1, 18)), (criado.Mesociclo.Status, criado.Mesociclo.Origem, criado.Mesociclo.Numero, criado.Mesociclo.DataInicio));
        var series = Assert.Single(Assert.Single((await ObterAsync(criado.Mesociclo.Id))!.Sessoes).Exercicios).Series;
        Assert.Equal([40m, 42m, 42m], series.Where(s => s.Semana == 1).Select(s => s.CargaKg!.Value));
        Assert.Equal([40m, 42m], series.Where(s => s.Semana == 2).Select(s => s.CargaKg!.Value));
        Assert.Equal(1, (await NaApiAsync<ServicoMesociclos, MesocicloDto?>(s => s.AtivoAsync(_atleta, default)))!.Numero);
    }

    [Fact] // RN-071: sem histórico fica sem carga e com aviso; restrição ativa vira aviso
    public async Task Rascunho_avisa_sem_historico_e_restricao()
    {
        var criado = await CriarAsync(Pedido(Proposto(Elevacao)));
        Assert.All((await ObterAsync(criado.Mesociclo.Id))!.Sessoes[0].Exercicios[0].Series, s => Assert.Null(s.CargaKg));
        Assert.Contains(criado.Avisos, a => a.Contains("sem histórico"));
        Assert.Contains(criado.Avisos, a => a.Contains("restrição ativa"));
    }

    [Fact] // RN-014, RN-071
    public async Task Rascunho_recusa_exercicio_evitado_inexistente_e_pedido_invalido()
    {
        _dubles.Evitados.Add(Supino.Id);
        await Assert.ThrowsAsync<ErroValidacao>(() => CriarAsync(Pedido(Proposto(Supino))));
        await Assert.ThrowsAsync<ErroValidacao>(() => CriarAsync(Pedido(Proposto(Supino with { Id = Guid.NewGuid() }))));
        await Assert.ThrowsAsync<ErroValidacao>(() => CriarAsync(Pedido()));
        await Assert.ThrowsAsync<ErroValidacao>(() => CriarAsync(Pedido(Proposto(Elevacao, series: 11))));
        await Assert.ThrowsAsync<ErroValidacao>(() => CriarAsync(Pedido(Proposto(Elevacao)) with { SemanasTotal = 1_000_000 }));
    }

    [Fact] // RN-070A: descartado, o número volta a ficar livre para o próximo mês
    public async Task Descartar_rascunho_libera_o_numero()
    {
        await TreinarSupinoAsync();
        var id = (await CriarAsync(Pedido(Proposto(Supino)))).Mesociclo.Id;
        Task<bool> Descartar(Guid quem, Guid qual) => NaApiAsync<ServicoMesociclos, bool>(s => s.DescartarRascunhoAsync(quem, qual, default));

        Assert.False(await Descartar(Guid.NewGuid(), id));
        Assert.True(await Descartar(_atleta, id));
        Assert.Null(await ObterAsync(id));
        Assert.Equal(2, (await CriarAsync(Pedido(Proposto(Supino)))).Mesociclo.Numero);

        var ativo = (await NaApiAsync<ServicoMesociclos, MesocicloDto?>(s => s.AtivoAsync(_atleta, default)))!.Id;
        await Assert.ThrowsAsync<ErroValidacao>(() => Descartar(_atleta, ativo));
    }

    [Fact] // RN-070A: treino registrado num rascunho nunca é apagado
    public async Task Rascunho_com_treino_registrado_nao_e_descartado()
    {
        var id = (await CriarAsync(Pedido(Proposto(Elevacao)))).Mesociclo.Id;
        var sessao = (await ObterAsync(id))!.Sessoes[0].Id;
        await NaApiAsync<TreinoDbContext, int>(db =>
        {
            db.Add(new SessaoExecutada { Id = Guid.NewGuid(), SessaoId = sessao, ClienteId = _atleta, SemanaNumero = 1, IniciadaEm = _relogio.Agora });
            return db.SaveChangesAsync();
        });
        await Assert.ThrowsAsync<ErroValidacao>(() => NaApiAsync<ServicoMesociclos, bool>(s => s.DescartarRascunhoAsync(_atleta, id, default)));
    }
}
