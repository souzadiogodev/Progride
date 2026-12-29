using Catalogo.Application;
using Catalogo.Domain;
using Treino.Application;
using Treino.Domain;
using Treino.Infrastructure;

namespace Treino.Tests;

/// <summary>RN-057: a conta das séries por músculo.</summary>
public class SeriesPorGrupoTestes
{
    private static readonly Guid Peito = Guid.NewGuid(), Triceps = Guid.NewGuid();

    [Fact]
    public void Principal_vale_um_e_secundario_meio()
    {
        var r = SeriesPorGrupo.Calcular([new(Guid.NewGuid(), 3, [Peito], [Triceps])]);
        Assert.Equal(3m, r[Peito].Sum(x => x.Series));
        Assert.Equal(1.5m, r[Triceps].Sum(x => x.Series));
    }

    [Fact]
    public void Soma_exercicios_e_ordena_pelo_que_mais_pesou()
    {
        Guid supino = Guid.NewGuid(), corda = Guid.NewGuid();
        var r = SeriesPorGrupo.Calcular([new(supino, 3, [Peito], [Triceps]), new(corda, 4, [Triceps], [])]);
        Assert.Equal(5.5m, r[Triceps].Sum(x => x.Series));
        Assert.Equal([(corda, true), (supino, false)], r[Triceps].Select(x => (x.ExercicioId, x.Principal)));
    }

    [Fact]
    public void Musculo_nos_dois_papeis_conta_uma_vez_como_principal() =>
        Assert.Equal(new ContribuicaoExercicio(Peito, 2, true), Assert.Single(SeriesPorGrupo.Calcular([new(Peito, 2, [Peito], [Peito])])[Peito]));

    [Fact]
    public void Sem_series_nao_ha_grupo_trabalhado() => Assert.Empty(SeriesPorGrupo.Calcular([new(Guid.NewGuid(), 0, [Peito], [])]));
}

/// <summary>RN-057: quais séries entram, contra PostgreSQL real.</summary>
public class MapaMuscularTestes(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private sealed class Relogio(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static readonly DateTimeOffset Inicio = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
    private static readonly GrupoMuscularDto Peito = new(Guid.NewGuid(), "Peitoral", "superior"), Triceps = new(Guid.NewGuid(), "Tríceps", "superior"),
        Costas = new(Guid.NewGuid(), "Dorsal", "superior");
    private readonly Guid _cliente = Guid.NewGuid(), _supino = Guid.NewGuid(), _maquina = Guid.NewGuid();

    private sealed class Catalogo(params ExercicioDto[] exs) : IConsultaCatalogo
    {
        private readonly CatalogoFalso _base = new(exs);
        public Task<IReadOnlyList<ExercicioDto>> ListarAsync(string? b, Guid? u, CancellationToken ct) => _base.ListarAsync(b, u, ct);
        public Task<IReadOnlyDictionary<Guid, ExercicioDto>> ObterAsync(IEnumerable<Guid> ids, CancellationToken ct) => _base.ObterAsync(ids, ct);
        public Task<IReadOnlyList<GrupoMuscularDto>> GruposAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<GrupoMuscularDto>>([Peito, Triceps, Costas]);
    }

    private async Task<MapaMuscularDto?> MapaAsync(int? semana = null, int dia = 0, Guid? cliente = null)
    {
        await using var db = pg.NovoContexto();
        var catalogo = new Catalogo(
            new ExercicioDto(_supino, "Supino", "barra", "x", "carga_reps", true, null, [Peito], [Triceps], []),
            new ExercicioDto(_maquina, "Supino máquina", "maquina", "x", "carga_reps", true, null, [Peito], [], []));
        return await new ServicoMapaMuscular(new RepositorioEvolucao(db), new RepositorioMesociclos(db), catalogo, new Relogio(Inicio.AddDays(dia)))
            .DaSemanaAsync(cliente ?? _cliente, semana, default);
    }

    /// <summary>Mesociclo de 2 semanas com aquecimento e trabalho prescritos.</summary>
    private async Task<(Guid Sessao, Guid Aquecimento, Guid Trabalho)> MesocicloAsync(int numero = 1, bool encerrado = false)
    {
        var aquecimento = new SeriePrescrita { SemanaNumero = 1, NumeroSerie = 1, TipoSerie = TiposSerie.Aquecimento };
        var trabalho = new SeriePrescrita { SemanaNumero = 1, NumeroSerie = 2 };
        var sessao = new Sessao { Nome = "Push", Ordem = 1, Exercicios = [new() { ExercicioId = _supino, Ordem = 1, Series = [aquecimento, trabalho] }] };
        await using var db = pg.NovoContexto();
        var mesociclo = new Mesociclo
        {
            ClienteId = _cliente, AutorId = _cliente, Numero = numero, Fase = "secar", SemanasTotal = 2,
            DataInicio = DateOnly.FromDateTime(Inicio.DateTime), Sessoes = [sessao],
        };
        mesociclo.Ativar();
        if (encerrado) mesociclo.Encerrar();
        db.Mesociclos.Add(mesociclo);
        await db.SaveChangesAsync();
        return (sessao.Id, aquecimento.Id, trabalho.Id);
    }

    private async Task<Guid> TreinoAsync(Guid sessaoId, int semana, params SerieExecutada[] series)
    {
        var s = new SessaoExecutada { Id = Guid.NewGuid(), SessaoId = sessaoId, ClienteId = _cliente, SemanaNumero = semana, IniciadaEm = Inicio };
        foreach (var x in series) x.SessaoExecutadaId = s.Id;
        await using var db = pg.NovoContexto();
        db.Add(s);
        db.AddRange(series.Cast<object>());
        await db.SaveChangesAsync();
        return s.Id;
    }

    private static SerieExecutada Serie(Guid exercicio, int numero, Action<SerieExecutada>? ajustar = null)
    {
        var s = new SerieExecutada
        {
            Id = Guid.NewGuid(), ExercicioId = exercicio, NumeroSerie = numero, CargaKg = 40, Reps = 10,
            EsforcoValor = Sensacao.Apertado, RegistradaEm = Inicio, RecebidaEm = Inicio,
        };
        ajustar?.Invoke(s);
        return s;
    }

    private static decimal De(MapaMuscularDto mapa, GrupoMuscularDto g) => mapa.Grupos.Single(x => x.GrupoMuscularId == g.Id).Series;

    [Fact] // correção não soma de novo; aquecimento e pulada não contam; o substituto conta pelos músculos dele
    public async Task Conta_so_o_que_vale()
    {
        var (sessao, aquecimento, trabalho) = await MesocicloAsync();
        var original = Serie(_supino, 2, s => s.SeriePrescritaId = trabalho);
        await TreinoAsync(sessao, 1,
            Serie(_supino, 1, s => s.SeriePrescritaId = aquecimento),
            original,
            Serie(_supino, 2, s => s.CorrigeSerieId = original.Id),
            Serie(_supino, 3, s => { s.Status = StatusSerieExecutada.NaoRealizada; s.CargaKg = null; s.Reps = null; s.EsforcoValor = null; }),
            Serie(_maquina, 4), Serie(_maquina, 5));

        var mapa = (await MapaAsync())!;

        Assert.Equal((3m, 0.5m, 0m), (De(mapa, Peito), De(mapa, Triceps), De(mapa, Costas)));
        Assert.Equal([("Supino máquina", 2m), ("Supino", 1m)], mapa.Grupos[0].Exercicios.Select(e => (e.Nome, e.Series)));
    }

    [Fact]
    public async Task Separa_semanas_e_mesociclos()
    {
        var (antigo, _, _) = await MesocicloAsync(1, encerrado: true);
        await TreinoAsync(antigo, 1, Serie(_maquina, 1), Serie(_maquina, 2));
        var (atual, _, _) = await MesocicloAsync(2);
        await TreinoAsync(atual, 1, Serie(_maquina, 1));
        await TreinoAsync(atual, 2, Serie(_maquina, 1), Serie(_maquina, 2), Serie(_maquina, 3));

        Assert.Equal(1m, De((await MapaAsync(1))!, Peito));
        Assert.Equal(3m, De((await MapaAsync(2))!, Peito));
    }

    [Theory] // antes de começar vale a primeira semana; depois do fim, a última
    [InlineData(-3, 1)]
    [InlineData(0, 1)]
    [InlineData(7, 2)]
    [InlineData(60, 2)]
    public async Task Sem_semana_usa_a_de_hoje(int dia, int esperada)
    {
        await MesocicloAsync();
        Assert.Equal(esperada, (await MapaAsync(dia: dia))!.Semana);
    }

    [Fact]
    public async Task Sem_mesociclo_ativo_semana_inexistente_ou_outro_usuario_nao_ha_mapa()
    {
        await MesocicloAsync();
        Assert.Null(await MapaAsync(0));
        Assert.Null(await MapaAsync(3));
        Assert.Null(await MapaAsync(cliente: Guid.NewGuid()));
    }

    [Fact] // o app pinta o corpo por estes ids (app/src/telas/evolucao/musculosDoCorpo.ts)
    public void Todos_os_grupos_do_catalogo_tem_desenho_no_app()
    {
        var raiz = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(raiz, "Progride.slnx"))) raiz = Path.GetDirectoryName(raiz)!;
        var desenho = File.ReadAllText(Path.Combine(raiz, "app", "src", "telas", "evolucao", "musculosDoCorpo.ts"));
        Assert.All(CatalogoOficial.Grupos, g => Assert.Contains($"{g.Codigo}: '{CatalogoOficial.IdDe("grupo:" + g.Codigo)}'", desenho));
    }
}
