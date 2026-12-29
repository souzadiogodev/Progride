using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Treino.Application;
using Treino.Domain;
using Treino.Infrastructure;

namespace Treino.Tests;

/// <summary>Um PostgreSQL real (Docker) compartilhado pelos testes de sincronização.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder().WithImage("postgres:17").Build();

    public string ConnectionString => _container.GetConnectionString();

    public TreinoDbContext NovoContexto() => new(new DbContextOptionsBuilder<TreinoDbContext>()
        .UseNpgsql(ConnectionString, n => n.MigrationsHistoryTable("__ef_migrations", TreinoDbContext.Schema))
        .UseSnakeCaseNamingConvention()
        .Options);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = NovoContexto();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

/// <summary>
/// Testes de idempotência do sync de execução (CLAUDE.md, ADR-004, RN-038, RN-039C), contra PostgreSQL real.
/// </summary>
public class SincronizacaoExecucaoTestes(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = agora;
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private sealed record Cenario(Guid ClienteId, Guid SessaoId, Guid ExercicioId, Guid SeriePrescritaId);

    private static readonly DateTimeOffset Inicio = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);
    private readonly RelogioFixo _relogio = new(Inicio.AddHours(1));

    private ServicoExecucao Servico(TreinoDbContext db) => new(new RepositorioExecucao(db), _relogio);

    private async Task<ResultadoLote> EnviarAsync(Guid clienteId, LoteExecucao lote)
    {
        await using var db = pg.NovoContexto();
        return await Servico(db).ReceberLoteAsync(clienteId, lote, default);
    }

    /// <summary>Cria um mesociclo mínimo (1 sessão, 1 exercício, 1 série prescrita) para um cliente novo.</summary>
    private async Task<Cenario> NovoClienteComMesocicloAsync()
    {
        var clienteId = Guid.NewGuid();
        var exercicioId = Guid.NewGuid();
        var serie = new SeriePrescrita { SemanaNumero = 1, NumeroSerie = 1, CargaKg = 24m };
        var exercicio = new ExercicioPrescrito { ExercicioId = exercicioId, Ordem = 1, RepsMin = 8, RepsMax = 10, Series = [serie] };
        var sessao = new Sessao { Nome = "Push", Ordem = 1, Exercicios = [exercicio] };
        var meso = new Mesociclo
        {
            ClienteId = clienteId, AutorId = clienteId, Numero = 4, Fase = "secar", SemanasTotal = 4,
            DataInicio = new DateOnly(2026, 12, 14), Sessoes = [sessao],
        };

        await using var db = pg.NovoContexto();
        db.Mesociclos.Add(meso);
        await db.SaveChangesAsync();
        return new Cenario(clienteId, sessao.Id, exercicioId, serie.Id);
    }

    private static SessaoExecutadaDto NovaSessao(Cenario c, string status = StatusSessaoExecutada.EmAndamento) =>
        new(Guid.NewGuid(), c.SessaoId, 1, Inicio, null, status, 1);

    private static SerieExecutadaDto NovaSerie(Cenario c, SessaoExecutadaDto s, decimal carga = 24m, int reps = 10,
        string sensacao = Sensacao.Apertado, Guid? corrige = null) =>
        new(Guid.NewGuid(), s.Id, c.SeriePrescritaId, c.ExercicioId, 1, carga, reps, null, sensacao,
            StatusSerieExecutada.Realizada, null, corrige, Inicio.AddMinutes(5));

    private async Task<List<SerieExecutada>> SeriesNoBancoAsync(Guid id)
    {
        await using var db = pg.NovoContexto();
        return await db.SeriesExecutadas.AsNoTracking().Where(s => s.Id == id).ToListAsync();
    }

    [Fact] // RN-039C: lote reenviado não duplica
    public async Task Lote_reenviado_e_confirmado_sem_duplicar()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var serie = NovaSerie(c, sessao);
        var lote = new LoteExecucao([sessao], [serie]);

        var primeiro = await EnviarAsync(c.ClienteId, lote);
        var segundo = await EnviarAsync(c.ClienteId, lote);

        Assert.Empty(primeiro.Rejeitadas);
        Assert.Empty(segundo.Rejeitadas);
        Assert.Equal([sessao.Id, serie.Id], segundo.Confirmadas);
        Assert.Single(await SeriesNoBancoAsync(serie.Id));
    }

    [Fact] // RN-039C: mesma série com dados diferentes não sobrescreve em silêncio
    public async Task Mesma_serie_com_dados_diferentes_e_rejeitada_e_original_mantido()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var serie = NovaSerie(c, sessao, carga: 24m, reps: 10);
        await EnviarAsync(c.ClienteId, new LoteExecucao([sessao], [serie]));

        var alterada = serie with { CargaKg = 30m, Reps = 6 };
        var r = await EnviarAsync(c.ClienteId, new LoteExecucao(null, [alterada]));

        var rejeicao = Assert.Single(r.Rejeitadas);
        Assert.Equal(CodigosRejeicao.Conflito, rejeicao.Codigo);
        var gravada = Assert.Single(await SeriesNoBancoAsync(serie.Id));
        Assert.Equal(24m, gravada.CargaKg);
        Assert.Equal(10, gravada.Reps);
    }

    [Fact] // RN-039C: envios concorrentes do mesmo id gravam uma única vez
    public async Task Envios_concorrentes_do_mesmo_id_gravam_uma_vez()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var serie = NovaSerie(c, sessao);
        var lote = new LoteExecucao([sessao], [serie]);

        var resultados = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => EnviarAsync(c.ClienteId, lote))));

        Assert.All(resultados, r => Assert.Empty(r.Rejeitadas));
        Assert.Single(await SeriesNoBancoAsync(serie.Id));
        await using var db = pg.NovoContexto();
        Assert.Equal(1, await db.SessoesExecutadas.CountAsync(s => s.Id == sessao.Id));
    }

    [Fact] // RN-039C: concorrência com conteúdos diferentes — um vence, os outros recebem conflito
    public async Task Envios_concorrentes_com_dados_diferentes_mantem_um_unico_registro()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        await EnviarAsync(c.ClienteId, new LoteExecucao([sessao], null));
        var serie = NovaSerie(c, sessao);
        var versoes = Enumerable.Range(1, 8).Select(i => serie with { Reps = i }).ToList();

        var resultados = await Task.WhenAll(versoes.Select(v =>
            Task.Run(() => EnviarAsync(c.ClienteId, new LoteExecucao(null, [v])))));

        var gravada = Assert.Single(await SeriesNoBancoAsync(serie.Id));
        Assert.Equal(1, resultados.Count(r => r.Confirmadas.Contains(serie.Id)));
        Assert.Equal(7, resultados.Count(r => r.Rejeitadas.Any(x => x.Codigo == CodigosRejeicao.Conflito)));
        Assert.Contains(gravada.Reps!.Value, versoes.Select(v => v.Reps!.Value));
    }

    [Fact] // RN-038: correção é novo registro; o original continua no histórico
    public async Task Correcao_via_corrige_serie_id_cria_registro_novo_e_substitui_na_leitura()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var original = NovaSerie(c, sessao, reps: 10);
        var correcao = NovaSerie(c, sessao, reps: 9, corrige: original.Id) with { RegistradaEm = Inicio.AddMinutes(10) };

        // Correção no mesmo lote, até antes do original: o servidor ordena.
        var r = await EnviarAsync(c.ClienteId, new LoteExecucao([sessao], [correcao, original]));
        var reenvio = await EnviarAsync(c.ClienteId, new LoteExecucao(null, [correcao]));

        Assert.Empty(r.Rejeitadas);
        Assert.Empty(reenvio.Rejeitadas);
        Assert.Single(await SeriesNoBancoAsync(original.Id));
        Assert.Single(await SeriesNoBancoAsync(correcao.Id));

        await using var db = pg.NovoContexto();
        var recentes = await Servico(db).RecentesAsync(c.ClienteId, 30, default);
        var efetiva = Assert.Single(Assert.Single(recentes).Series);
        Assert.Equal(correcao.Id, efetiva.Id);
        Assert.Equal(9, efetiva.Reps);
    }

    [Fact] // RN-038: correção depois de 24 h é recusada
    public async Task Correcao_depois_de_24h_e_rejeitada()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var original = NovaSerie(c, sessao);
        await EnviarAsync(c.ClienteId, new LoteExecucao([sessao], [original]));

        _relogio.Agora = original.RegistradaEm.AddHours(25);
        var r = await EnviarAsync(c.ClienteId, new LoteExecucao(null, [NovaSerie(c, sessao, reps: 8, corrige: original.Id) with { RegistradaEm = _relogio.Agora }]));

        Assert.Equal(CodigosRejeicao.PrazoExpirado, Assert.Single(r.Rejeitadas).Codigo);
    }

    [Fact] // RN-038 + RN-039A: o prazo conta da hora em que a correção foi feita, não da entrega
    public async Task Correcao_feita_no_prazo_e_entregue_depois_e_aceita()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var original = NovaSerie(c, sessao, carga: 62m);
        var correcao = NovaSerie(c, sessao, carga: 26m, corrige: original.Id) with { RegistradaEm = original.RegistradaEm.AddMinutes(1) };

        _relogio.Agora = original.RegistradaEm.AddHours(30);
        var lote = new LoteExecucao([sessao], [original, correcao]);
        Assert.Empty((await EnviarAsync(c.ClienteId, lote)).Rejeitadas);
        Assert.Empty((await EnviarAsync(c.ClienteId, lote)).Rejeitadas); // reenvio continua idempotente

        await using var db = pg.NovoContexto();
        var recentes = await Servico(db).RecentesAsync(c.ClienteId, 30, default);
        Assert.Equal(26m, Assert.Single(Assert.Single(recentes).Series).CargaKg);
    }

    [Fact] // Segurança: ids de outro usuário
    public async Task Ids_de_outro_usuario_sao_rejeitados_sem_alterar_os_dados_dele()
    {
        var dono = await NovoClienteComMesocicloAsync();
        var intruso = await NovoClienteComMesocicloAsync();
        var sessaoDono = NovaSessao(dono);
        var serieDono = NovaSerie(dono, sessaoDono, reps: 10);
        await EnviarAsync(dono.ClienteId, new LoteExecucao([sessaoDono], [serieDono]));

        // 1. Série nova pendurada na sessão executada do dono
        var r1 = await EnviarAsync(intruso.ClienteId, new LoteExecucao(null, [NovaSerie(dono, sessaoDono)]));
        // 2. Reenvio do id de série do dono, idêntico e alterado
        var r2 = await EnviarAsync(intruso.ClienteId, new LoteExecucao(null, [serieDono, serieDono with { Reps = 1 }]));
        // 3. Sessão executada nova apontando para a sessão prescrita do dono
        var r3 = await EnviarAsync(intruso.ClienteId, new LoteExecucao([NovaSessao(dono)], null));
        // 4. Reuso do id da sessão executada do dono, inclusive tentando encerrá-la
        var r4 = await EnviarAsync(intruso.ClienteId, new LoteExecucao([sessaoDono with { Status = StatusSessaoExecutada.Concluida }], null));

        foreach (var r in new[] { r1, r2, r3, r4 })
        {
            Assert.Empty(r.Confirmadas);
            Assert.All(r.Rejeitadas, x => Assert.Equal(CodigosRejeicao.NaoEncontrada, x.Codigo));
        }
        Assert.Equal(10, Assert.Single(await SeriesNoBancoAsync(serieDono.Id)).Reps);
        await using var db = pg.NovoContexto();
        Assert.Equal(StatusSessaoExecutada.EmAndamento, (await db.SessoesExecutadas.SingleAsync(s => s.Id == sessaoDono.Id)).Status);
        Assert.Empty(await Servico(db).RecentesAsync(intruso.ClienteId, 30, default));
    }

    [Fact] // RN-042: o status da sessão só avança; lote antigo não reabre
    public async Task Status_da_sessao_so_avanca()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        await EnviarAsync(c.ClienteId, new LoteExecucao([sessao], null));
        await EnviarAsync(c.ClienteId, new LoteExecucao([sessao with { Status = StatusSessaoExecutada.Concluida, ConcluidaEm = Inicio.AddHours(1) }], null));
        var r = await EnviarAsync(c.ClienteId, new LoteExecucao([sessao], null));

        Assert.Empty(r.Rejeitadas);
        await using var db = pg.NovoContexto();
        var gravada = await db.SessoesExecutadas.SingleAsync(s => s.Id == sessao.Id);
        Assert.Equal(StatusSessaoExecutada.Concluida, gravada.Status);
        Assert.NotNull(gravada.ConcluidaEm);
    }

    [Fact] // RN-036 e RN-040
    public async Task Sensacao_obrigatoria_na_serie_realizada_mas_nao_na_nao_realizada()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var semSensacao = NovaSerie(c, sessao) with { EsforcoValor = null };
        var naoFeita = NovaSerie(c, sessao) with
        {
            Status = StatusSerieExecutada.NaoRealizada, CargaKg = null, Reps = null, EsforcoValor = null, MotivoNaoRealizada = "Sem tempo",
        };

        var r = await EnviarAsync(c.ClienteId, new LoteExecucao([sessao], [semSensacao, naoFeita]));

        Assert.Equal(semSensacao.Id, Assert.Single(r.Rejeitadas).Id);
        Assert.Contains(naoFeita.Id, r.Confirmadas);
    }

    [Fact] // RN-036: sensação convertida para RIR
    public async Task Sensacao_e_normalizada_em_rir()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var serie = NovaSerie(c, sessao, sensacao: Sensacao.NoTalo);

        await EnviarAsync(c.ClienteId, new LoteExecucao([sessao], [serie]));

        Assert.Equal(0m, Assert.Single(await SeriesNoBancoAsync(serie.Id)).RirNormalizado);
    }

    private static OcorrenciaDorDto NovaDor(Cenario c, Guid? serie = null, string descricao = "Pontada no ombro") =>
        new(Guid.NewGuid(), c.ExercicioId, serie, descricao, Inicio.AddMinutes(6));

    private async Task<int> DoresNoBancoAsync(Guid id)
    {
        await using var db = pg.NovoContexto();
        return await db.OcorrenciasDor.CountAsync(d => d.Id == id);
    }

    [Fact] // RN-041 + RN-039C: a dor vai na mesma fila e também é idempotente
    public async Task Dor_reenviada_nao_duplica_e_dados_diferentes_dao_conflito()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var serie = NovaSerie(c, sessao);
        var dor = NovaDor(c, serie.Id);

        var r1 = await EnviarAsync(c.ClienteId, new LoteExecucao([sessao], [serie], [dor]));
        var r2 = await EnviarAsync(c.ClienteId, new LoteExecucao(null, null, [dor]));
        var r3 = await EnviarAsync(c.ClienteId, new LoteExecucao(null, null, [dor with { Descricao = "Outra coisa" }]));

        Assert.Empty(r1.Rejeitadas);
        Assert.Contains(dor.Id, r2.Confirmadas);
        Assert.Equal(CodigosRejeicao.Conflito, Assert.Single(r3.Rejeitadas).Codigo);
        Assert.Equal(1, await DoresNoBancoAsync(dor.Id));
    }

    [Fact] // RN-041: concorrência
    public async Task Dor_enviada_em_paralelo_grava_uma_vez()
    {
        var c = await NovoClienteComMesocicloAsync();
        var dor = NovaDor(c);
        var lote = new LoteExecucao(null, null, [dor]);

        var resultados = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => EnviarAsync(c.ClienteId, lote))));

        Assert.All(resultados, r => Assert.Empty(r.Rejeitadas));
        Assert.Equal(1, await DoresNoBancoAsync(dor.Id));
    }

    [Fact] // Segurança: dor ligada a série de outro usuário, ou reuso do id da dor dele
    public async Task Dor_com_ids_de_outro_usuario_e_rejeitada()
    {
        var dono = await NovoClienteComMesocicloAsync();
        var intruso = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(dono);
        var serie = NovaSerie(dono, sessao);
        var dorDono = NovaDor(dono, serie.Id);
        await EnviarAsync(dono.ClienteId, new LoteExecucao([sessao], [serie], [dorDono]));

        var r1 = await EnviarAsync(intruso.ClienteId, new LoteExecucao(null, null, [NovaDor(intruso, serie.Id)]));
        var r2 = await EnviarAsync(intruso.ClienteId, new LoteExecucao(null, null, [dorDono]));

        Assert.Equal(CodigosRejeicao.NaoEncontrada, Assert.Single(r1.Rejeitadas).Codigo);
        Assert.Equal(CodigosRejeicao.NaoEncontrada, Assert.Single(r2.Rejeitadas).Codigo);
    }

    [Theory] // RN-041: descrição obrigatória e limitada
    [InlineData("")]
    [InlineData("   ")]
    public async Task Dor_sem_descricao_e_rejeitada(string descricao)
    {
        var c = await NovoClienteComMesocicloAsync();
        var r = await EnviarAsync(c.ClienteId, new LoteExecucao(null, null, [NovaDor(c, descricao: descricao)]));
        Assert.Equal(CodigosRejeicao.Invalida, Assert.Single(r.Rejeitadas).Codigo);
    }

    // ---- RN-042A: treino começado por engano ----

    private async Task<(int Recentes, int DoMesociclo, int Evolucao, int Mapa)> OndeContaAsync(Cenario c)
    {
        await using var db = pg.NovoContexto();
        var mesociclo = (await db.Mesociclos.AsNoTracking().SingleAsync(m => m.ClienteId == c.ClienteId)).Id;
        var evolucao = new RepositorioEvolucao(db);
        return ((await Servico(db).RecentesAsync(c.ClienteId, 30, default)).Count,
            (await Servico(db).DoMesocicloAsync(c.ClienteId, mesociclo, default)).Count,
            (await evolucao.SeriesAsync(c.ClienteId, null, default)).Count,
            (await evolucao.SeriesDaSemanaAsync(c.ClienteId, mesociclo, 1, default)).Count);
    }

    [Fact]
    public async Task Treino_descartado_sai_de_todas_as_leituras_e_as_series_ficam_no_banco()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var serie = NovaSerie(c, sessao);
        await EnviarAsync(c.ClienteId, new([sessao], [serie]));
        Assert.Equal((1, 1, 1, 1), await OndeContaAsync(c));

        var descarte = new LoteExecucao([sessao with { Status = StatusSessaoExecutada.Descartada }], []);
        Assert.Equal([sessao.Id], (await EnviarAsync(c.ClienteId, descarte)).Confirmadas);
        Assert.Empty((await EnviarAsync(c.ClienteId, descarte)).Rejeitadas); // resposta perdida, reenviado

        Assert.Equal((0, 0, 0, 0), await OndeContaAsync(c));
        Assert.Single(await SeriesNoBancoAsync(serie.Id));
    }

    [Fact] // offline: descarte e séries chegam juntos, ou o lote antigo chega depois
    public async Task Envio_atrasado_nao_traz_o_treino_descartado_de_volta()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        var r = await EnviarAsync(c.ClienteId, new([sessao with { Status = StatusSessaoExecutada.Descartada }], [NovaSerie(c, sessao)]));
        Assert.Empty(r.Rejeitadas);

        await EnviarAsync(c.ClienteId, new([sessao], [NovaSerie(c, sessao)]));
        await EnviarAsync(c.ClienteId, new([sessao with { Status = StatusSessaoExecutada.Concluida }], []));
        Assert.Equal((0, 0, 0, 0), await OndeContaAsync(c));
    }

    [Theory] // só o que está em andamento pode ser descartado
    [InlineData(StatusSessaoExecutada.Concluida)]
    [InlineData(StatusSessaoExecutada.Parcial)]
    public async Task Treino_encerrado_nao_e_descartado(string status)
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c, status);
        await EnviarAsync(c.ClienteId, new([sessao], [NovaSerie(c, sessao)]));
        await EnviarAsync(c.ClienteId, new([sessao with { Status = StatusSessaoExecutada.Descartada }], []));
        Assert.Equal((1, 1, 1, 1), await OndeContaAsync(c));
    }

    [Fact]
    public async Task Outro_usuario_nao_descarta_o_treino()
    {
        var c = await NovoClienteComMesocicloAsync();
        var sessao = NovaSessao(c);
        await EnviarAsync(c.ClienteId, new([sessao], [NovaSerie(c, sessao)]));
        var r = await EnviarAsync(Guid.NewGuid(), new([sessao with { Status = StatusSessaoExecutada.Descartada }], []));
        Assert.Equal(CodigosRejeicao.NaoEncontrada, Assert.Single(r.Rejeitadas).Codigo);
        Assert.Equal((1, 1, 1, 1), await OndeContaAsync(c));
    }
}
