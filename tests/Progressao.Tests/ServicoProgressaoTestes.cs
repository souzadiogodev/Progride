using Academia.Application;
using Academia.Domain;
using Progressao.Application;
using Progressao.Domain;
using Treino.Application;

namespace Progressao.Tests;

/// <summary>Escolha da semana de base, fim do mês e geração do mês seguinte (RN-045, RN-045A, RN-049G).</summary>
public class ServicoProgressaoTestes
{
    private static readonly Guid Cliente = Guid.NewGuid();
    private static readonly DateOnly Inicio = new(2026, 11, 2);

    private readonly TreinoFalso _treino = new();
    private readonly DecisoesFalsas _decisoes = new();
    private readonly AcademiaFalsa _academia = new();

    private ServicoProgressao Servico(DateOnly hoje) => new(_decisoes, _treino, _academia, new Relogio(hoje));

    private static ExercicioPrescritoDto Exercicio(string nome, string? superset, params decimal[] cargas) =>
        new(Guid.NewGuid(), Guid.NewGuid(), nome, "barra", "carga_reps", 1, superset, 8, 10, null, null, 90, "pode_no_talo", null, null, null, [], [],
            Enumerable.Range(1, 4).SelectMany(w => cargas.Select((c, i) => new SeriePrescritaDto(Guid.NewGuid(), w, i + 1, "trabalho", "carga", c))).ToList());

    /// <summary>Mês de 4 semanas com duas sessões; <paramref name="deload"/> = semana de deload.</summary>
    private MesocicloDto Montar(int? semanaAtual, int? deload = null)
    {
        SessaoDto Sessao(string nome, int ordem, params ExercicioPrescritoDto[] exs) => new(Guid.NewGuid(), nome, ordem, null, null, exs);
        return _treino.Atual = new MesocicloDto(Guid.NewGuid(), 4, "hipertrofia", 4, Inicio, semanaAtual, 0, null, null, "sensacao3", "ativo", 1,
            Enumerable.Range(1, 4).Select(n => new SemanaDto(n, n == deload ? "deload" : "normal", null)).ToList(),
            [Sessao("Push", 1, Exercicio("Supino", null, 24m, 24m)), Sessao("Pull", 2, Exercicio("Remada", "A", 24m, 24m), Exercicio("Rosca", "A", 24m, 24m))]);
    }

    private void Fazer(MesocicloDto m, int semana, decimal carga, int reps, int sessao = 0)
    {
        var id = Guid.NewGuid();
        var data = new DateTimeOffset(Inicio.AddDays(7 * (semana - 1)).ToDateTime(new TimeOnly(18, 0)), TimeSpan.Zero);
        _treino.Execucoes.Insert(0, new SessaoComSeriesDto(new SessaoExecutadaDto(id, m.Sessoes[sessao].Id, semana, data, data, "concluida", 1),
            m.Sessoes[sessao].Exercicios.SelectMany(e => e.Series.Where(s => s.Semana == semana).Select(s =>
                new SerieExecutadaDto(Guid.NewGuid(), id, s.Id, e.ExercicioId, s.Numero, carga, reps, null, "apertado", "realizada", null, null, data))).ToList()));
    }

    [Fact] // RN-049G
    public async Task Mes_terminado_oferece_o_proximo_mesmo_faltando_sessao()
    {
        var m = Montar(semanaAtual: null);
        Fazer(m, 4, 24, 9); // só o Push; faltou o Pull
        var p = await Servico(Inicio.AddDays(30)).PendenteAsync(Cliente, default);
        Assert.True(p!.GerarProximoMes);
    }

    [Fact] // RN-045A
    public async Task Semana_depois_do_deload_parte_da_ultima_semana_normal()
    {
        var m = Montar(semanaAtual: 4, deload: 3);
        Fazer(m, 2, 28, 10);
        Fazer(m, 3, 20, 10);
        var r = await Servico(Inicio.AddDays(21)).RevisaoAsync(Cliente, null, 4, default);
        Assert.Equal(2, r!.SemanaOrigem);
        Assert.Equal([30m, 30m], r.Itens.Single(i => i.Exercicio == "Supino").Series.Select(s => s.Depois!.Value));
    }

    [Fact] // RN-045A
    public async Task Mes_novo_nao_nasce_das_cargas_do_deload()
    {
        var m = Montar(semanaAtual: null, deload: 4);
        Fazer(m, 3, 28, 9);
        Fazer(m, 4, 20, 10);
        await Servico(Inicio.AddDays(30)).GerarProximoMesAsync(Cliente, m.Id, false, default);
        Assert.All(_treino.Criado!.Sessoes[0].Exercicios[0].Series, s => Assert.Equal(28m, s.CargaKg));
    }

    [Fact] // RN-045: deload abrindo o mês = penúltima semana normal do anterior, 1 série a menos
    public async Task Mes_novo_pode_comecar_com_deload()
    {
        var m = Montar(semanaAtual: null);
        Fazer(m, 3, 26, 9);
        Fazer(m, 4, 28, 9);
        await Servico(Inicio.AddDays(30)).GerarProximoMesAsync(Cliente, m.Id, true, default);

        var novo = _treino.Criado!;
        Assert.Equal("deload", novo.Semanas[0].Tipo);
        var series = novo.Sessoes[0].Exercicios[0].Series;
        Assert.Equal(26m, Assert.Single(series, s => s.Semana == 1).CargaKg);
        Assert.Equal([28m, 28m], series.Where(s => s.Semana == 2).Select(s => s.CargaKg!.Value));
    }

    [Fact] // RN-014
    public async Task Mes_novo_nao_leva_exercicio_evitado_e_desfaz_o_superset()
    {
        var m = Montar(semanaAtual: null);
        Fazer(m, 4, 24, 9);
        _academia.Evitados.Add(m.Sessoes[1].Exercicios[0].ExercicioId);
        var r = await Servico(Inicio.AddDays(30)).GerarProximoMesAsync(Cliente, m.Id, false, default);
        Assert.Contains(r!.Avisos, a => a.StartsWith("Remada"));
        Assert.Null(Assert.Single(_treino.Criado!.Sessoes[1].Exercicios).GrupoSuperset);
    }

    private sealed class Relogio(DateOnly hoje) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(hoje.ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class TreinoFalso : ITreinoParaProgressao
    {
        public MesocicloDto? Atual { get; set; }
        public List<SessaoComSeriesDto> Execucoes { get; } = [];
        public NovoMesociclo? Criado { get; private set; }

        public Task<MesocicloDto?> MesocicloAsync(Guid c, Guid? id, CancellationToken ct) =>
            Task.FromResult(id is null || id == Atual!.Id ? Atual : null);
        public Task<List<SessaoComSeriesDto>> ExecucoesAsync(Guid c, Guid id, CancellationToken ct) => Task.FromResult(Execucoes);
        public Task AjustarCargasAsync(Guid c, Guid id, int semana, IReadOnlyDictionary<Guid, decimal?> cargas, CancellationToken ct) => Task.CompletedTask;
        public Task<int> ProximoNumeroAsync(Guid c, CancellationToken ct) => Task.FromResult(Atual!.Numero + 1);
        public Task<MesocicloCriadoDto> CriarAsync(Guid c, NovoMesociclo n, CancellationToken ct)
        {
            Criado = n;
            return Task.FromResult(new MesocicloCriadoDto(new MesocicloResumoDto(Guid.NewGuid(), n.Numero, n.Fase, n.SemanasTotal, n.DataInicio, "rascunho", 1, "manual"), []));
        }
    }

    private sealed class DecisoesFalsas : IRepositorioDecisoes
    {
        private readonly List<DecisaoProgressao> _itens = [];
        public Task<List<DecisaoProgressao>> DaSemanaAsync(Guid c, Guid m, int semana, CancellationToken ct) =>
            Task.FromResult(_itens.Where(d => d.MesocicloId == m && d.SemanaDestino == semana).ToList());
        public Task<DecisaoProgressao?> ObterAsync(Guid c, Guid id, CancellationToken ct) => Task.FromResult(_itens.Find(d => d.Id == id));
        public void Adicionar(DecisaoProgressao d) => _itens.Add(d);
        public void Remover(DecisaoProgressao d) => _itens.Remove(d);
        public Task SalvarAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class AcademiaFalsa : IConsultaAcademia
    {
        public HashSet<Guid> Evitados { get; } = [];
        public Task<IReadOnlyDictionary<string, Degraus>> DegrausAsync(Guid u, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, Degraus>>(new Dictionary<string, Degraus> { ["barra"] = new(2m) });
        public Task<IReadOnlySet<Guid>> ExerciciosEvitadosAsync(Guid u, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(Evitados);
    }
}
