using Catalogo.Application;
using Treino.Application;
using Treino.Domain;
using Treino.Infrastructure;

namespace Treino.Tests;

/// <summary>RN-056 e RN-049F: evolução por exercício, contra PostgreSQL real.</summary>
public class EvolucaoTestes(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset Dia1 = new(2026, 12, 1, 18, 0, 0, TimeSpan.Zero);
    private readonly Guid _cliente = Guid.NewGuid();
    private readonly Guid _supino = Guid.NewGuid();

    private static ExercicioDto NoCatalogo(Guid id, string nome) => new(id, nome, "barra", "empurrar", "carga_reps", true, null, [], [], []);

    private async Task<T> ConsultarAsync<T>(Func<ServicoEvolucao, Task<T>> consulta)
    {
        await using var db = pg.NovoContexto();
        return await consulta(new ServicoEvolucao(new RepositorioEvolucao(db), new CatalogoFalso(NoCatalogo(_supino, "Supino"))));
    }

    /// <summary>Mesociclo com a semana 1 de deload; a sessão tem uma série de aquecimento (1) e uma de trabalho (2).</summary>
    private async Task<(Guid Sessao, Guid Aquecimento, Guid Trabalho)> MesocicloAsync(int numero, Guid? cliente = null)
    {
        var aquecimento = new SeriePrescrita { SemanaNumero = 1, NumeroSerie = 1, TipoSerie = TiposSerie.Aquecimento };
        var trabalho = new SeriePrescrita { SemanaNumero = 1, NumeroSerie = 2 };
        var sessao = new Sessao { Nome = "Push", Ordem = 1, Exercicios = [new() { ExercicioId = _supino, Ordem = 1, Series = [aquecimento, trabalho] }] };
        await using var db = pg.NovoContexto();
        db.Mesociclos.Add(new Mesociclo
        {
            ClienteId = cliente ?? _cliente, AutorId = cliente ?? _cliente, Numero = numero, Fase = "secar", SemanasTotal = 4,
            DataInicio = new DateOnly(2026, 12, 1), Sessoes = [sessao],
            Semanas = [new() { Numero = 1, Tipo = TiposSemana.Deload }, new() { Numero = 2 }],
        });
        await db.SaveChangesAsync();
        return (sessao.Id, aquecimento.Id, trabalho.Id);
    }

    private async Task<SessaoExecutada> SessaoAsync(Guid sessaoId, int dia, int semana = 2, Guid? cliente = null)
    {
        var s = new SessaoExecutada { Id = Guid.NewGuid(), SessaoId = sessaoId, ClienteId = cliente ?? _cliente, SemanaNumero = semana, IniciadaEm = Dia1.AddDays(dia) };
        await using var db = pg.NovoContexto();
        db.Add(s);
        await db.SaveChangesAsync();
        return s;
    }

    private async Task<SerieExecutada> SerieAsync(SessaoExecutada sessao, decimal? carga, int? reps, int numero = 1, Action<SerieExecutada>? ajustar = null)
    {
        var s = new SerieExecutada
        {
            Id = Guid.NewGuid(), SessaoExecutadaId = sessao.Id, ExercicioId = _supino, NumeroSerie = numero, CargaKg = carga, Reps = reps,
            EsforcoValor = Sensacao.Apertado, RegistradaEm = sessao.IniciadaEm.AddMinutes(numero), RecebidaEm = sessao.IniciadaEm.AddMinutes(numero),
        };
        ajustar?.Invoke(s);
        await using var db = pg.NovoContexto();
        db.Add(s);
        await db.SaveChangesAsync();
        return s;
    }

    [Theory] // RN-049F
    [InlineData(24, 12, 33.6)]
    [InlineData(100, 1, 103.3)]
    [InlineData(26, 6, 31.2)]
    public void Forca_estimada_segue_epley(decimal carga, int reps, decimal esperado) => Assert.Equal(esperado, ForcaEstimada.Calcular(carga, reps));

    [Fact] // RN-056: atravessa mesociclos, em ordem, com deload marcado
    public async Task Junta_mesociclos_em_ordem_e_marca_deload()
    {
        var (m1, _, _) = await MesocicloAsync(1);
        var (m2, _, _) = await MesocicloAsync(2);
        var depois = await SessaoAsync(m2, dia: 40, semana: 1);
        await SerieAsync(depois, 20, 10);
        var antes = await SessaoAsync(m1, dia: 0);
        await SerieAsync(antes, 24, 12, 1);
        await SerieAsync(antes, 26, 6, 2);

        var r = await ConsultarAsync(s => s.DoExercicioAsync(_cliente, _supino, default));

        Assert.Equal("Supino", r!.Nome);
        Assert.Equal([1, 2], r.Pontos.Select(p => p.MesocicloNumero));
        Assert.Equal([false, true], r.Pontos.Select(p => p.Deload));
        var p1 = r.Pontos[0];
        Assert.Equal((26m, 33.6m, 24m * 12 + 26 * 6, 12), (p1.CargaMaxKg, p1.ForcaEstimadaKg, p1.VolumeKg, p1.RepsMax));
    }

    [Fact] // RN-038: a correção entra no lugar da original, inclusive em cadeia
    public async Task Correcao_substitui_a_original()
    {
        var (m, _, _) = await MesocicloAsync(1);
        var sessao = await SessaoAsync(m, 0);
        var original = await SerieAsync(sessao, 240, 10);
        var primeira = await SerieAsync(sessao, 42, 10, ajustar: s => s.CorrigeSerieId = original.Id);
        await SerieAsync(sessao, 24, 10, ajustar: s => s.CorrigeSerieId = primeira.Id);

        var r = await ConsultarAsync(s => s.DoExercicioAsync(_cliente, _supino, default));

        var ponto = Assert.Single(r!.Pontos);
        Assert.Equal(24m, Assert.Single(ponto.Series).CargaKg);
        Assert.Equal(240m, ponto.VolumeKg);
    }

    [Fact] // RN-040 e RN-056: aquecimento, série pulada e tentativa sem repetição não viram carga máxima
    public async Task Ignora_aquecimento_pulada_e_zero_repeticoes()
    {
        var (m, aquecimento, trabalho) = await MesocicloAsync(1);
        var sessao = await SessaoAsync(m, 0);
        await SerieAsync(sessao, 90, 10, 1, s => s.SeriePrescritaId = aquecimento);
        await SerieAsync(sessao, 24, 10, 2, s => s.SeriePrescritaId = trabalho);
        await SerieAsync(sessao, null, null, 3, s => { s.Status = StatusSerieExecutada.NaoRealizada; s.EsforcoValor = null; });
        await SerieAsync(sessao, 100, 0, 4);

        var ponto = Assert.Single((await ConsultarAsync(s => s.DoExercicioAsync(_cliente, _supino, default)))!.Pontos);

        Assert.Equal(24m, ponto.CargaMaxKg);
        Assert.Equal([2, 4], ponto.Series.Select(s => s.NumeroSerie));
    }

    [Fact] // RN-056: a série feita no substituto é do substituto
    public async Task Substituto_tem_historico_proprio()
    {
        var (m, _, trabalho) = await MesocicloAsync(1);
        var substituto = Guid.NewGuid();
        await SerieAsync(await SessaoAsync(m, 0), 50, 10, ajustar: s => { s.SeriePrescritaId = trabalho; s.ExercicioId = substituto; });

        Assert.Null(await ConsultarAsync(s => s.DoExercicioAsync(_cliente, _supino, default)));
        Assert.Equal(50m, Assert.Single((await ConsultarAsync(s => s.DoExercicioAsync(_cliente, substituto, default)))!.Pontos).CargaMaxKg);
    }

    [Fact] // RN-013: por tempo não há carga nem força
    public async Task Exercicio_por_tempo_usa_o_tempo()
    {
        var (m, _, _) = await MesocicloAsync(1);
        var sessao = await SessaoAsync(m, 0);
        await SerieAsync(sessao, null, null, 1, s => s.TempoSeg = 40);
        await SerieAsync(sessao, null, null, 2, s => s.TempoSeg = 55);

        var ponto = Assert.Single((await ConsultarAsync(s => s.DoExercicioAsync(_cliente, _supino, default)))!.Pontos);

        Assert.Equal(55, ponto.TempoMaxSeg);
        Assert.Null(ponto.CargaMaxKg);
        Assert.Null(ponto.ForcaEstimadaKg);
        Assert.Null(ponto.VolumeKg);
    }

    [Fact] // dados de outro usuário nunca aparecem
    public async Task Nao_mostra_dados_de_outro_usuario()
    {
        var outro = Guid.NewGuid();
        var (m, _, _) = await MesocicloAsync(1, outro);
        await SerieAsync(await SessaoAsync(m, 0, cliente: outro), 80, 10);

        Assert.Null(await ConsultarAsync(s => s.DoExercicioAsync(_cliente, _supino, default)));
        Assert.Empty(await ConsultarAsync(s => s.ExerciciosAsync(_cliente, default)));
        Assert.Single(await ConsultarAsync(s => s.ExerciciosAsync(outro, default)));
    }

    [Fact]
    public async Task Lista_exercicios_do_mais_recente_ao_mais_antigo_contando_sessoes()
    {
        var (m, _, _) = await MesocicloAsync(1);
        var semNome = Guid.NewGuid();
        var primeira = await SessaoAsync(m, 0);
        await SerieAsync(primeira, 24, 10, 1);
        await SerieAsync(primeira, 24, 10, 2);
        await SerieAsync(await SessaoAsync(m, 3), 24, 10);
        await SerieAsync(await SessaoAsync(m, 5), 10, 10, ajustar: s => s.ExercicioId = semNome);

        var r = await ConsultarAsync(s => s.ExerciciosAsync(_cliente, default));

        Assert.Equal([semNome, _supino], r.Select(x => x.ExercicioId));
        Assert.Equal(("Supino", 2, Dia1.AddDays(3)), (r[1].Nome, r[1].Sessoes, r[1].UltimaEm));
    }
}
