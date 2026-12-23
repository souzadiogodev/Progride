using Catalogo.Application;
using Microsoft.EntityFrameworkCore;
using Treino.Application;
using Treino.Domain;
using Treino.Infrastructure;

namespace Treino.Tests;

/// <summary>Edição do mesociclo (T08, RN-028) contra PostgreSQL real: o EF precisa mesclar o agregado sem perder ids.</summary>
public class EdicaoMesocicloTestes(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    private static readonly DateTimeOffset Agora = new(2026, 12, 16, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Hoje = DateOnly.FromDateTime(Agora.UtcDateTime);
    private static readonly ExercicioDto Supino = Ex("Supino reto com barra", "barra");
    private static readonly ExercicioDto Rosca = Ex("Rosca direta com barra", "barra");
    private static readonly ExercicioDto Triceps = Ex("Tríceps na polia (corda)", "polia");

    private readonly Guid _cliente = Guid.NewGuid();

    private static ExercicioDto Ex(string nome, string equip) => new(Guid.NewGuid(), nome, equip, "x", "carga_reps", false, null, [], [], []);

    private readonly AcademiaFalsa _academia = new();

    private async Task<T> ComServicoAsync<T>(Func<ServicoMesociclos, Task<T>> acao)
    {
        await using var db = pg.NovoContexto();
        var servico = new ServicoMesociclos(new RepositorioMesociclos(db), new CatalogoFalso(Supino, Rosca, Triceps),
            _academia, new RestricoesFalsas(), new RelogioFixo(Agora));
        return await acao(servico);
    }

    private static List<NovaSerie> Series(int semanas, params decimal[] cargasSemana1) =>
        Enumerable.Range(1, semanas)
            .SelectMany(w => cargasSemana1.Select((c, i) => new NovaSerie(w, i + 1, null, c + 2 * (w - 1))))
            .ToList();

    private static NovoExercicioPrescrito Prescrever(ExercicioDto ex, int semanas, params decimal[] cargas) =>
        new(ex.Id, null, 8, 10, null, null, 90, null, null, null, Series(semanas, cargas));

    /// <summary>Mesociclo de 4 semanas começando há 8 dias (hoje = semana 2) e ativo.</summary>
    private async Task<MesocicloDto> CriarAtivoNaSemana2Async()
    {
        var novo = new NovoMesociclo(4, "secar", 4, Hoje.AddDays(-8), null, null, [],
            [new NovaSessao("Push", 1, null, [Prescrever(Supino, 4, 20m, 22m), Prescrever(Rosca, 4, 10m)])]);
        var criado = await ComServicoAsync(s => s.CriarAsync(_cliente, novo, default));
        await ComServicoAsync(s => s.AtivarAsync(_cliente, criado.Mesociclo.Id, default));
        return (await ComServicoAsync(s => s.ObterAsync(_cliente, criado.Mesociclo.Id, default)))!;
    }

    /// <summary>Converte o DTO lido em edição — o mesmo caminho de ida e volta que o app faz.</summary>
    private static EdicaoMesocicloDto ParaEdicao(MesocicloDto m) => new(
        m.Fase, m.SemanasTotal, m.DataInicio, m.Briefing, m.Metas,
        m.Semanas.Select(s => new NovaSemana(s.Numero, s.Tipo, s.Observacao)).ToList(),
        m.Sessoes.Select(s => new NovaSessao(s.Nome, s.DiaSemanaSugerido, s.Observacao,
            s.Exercicios.Select(e => new NovoExercicioPrescrito(e.ExercicioId, e.GrupoSuperset, e.RepsMin, e.RepsMax, e.TempoMinSeg,
                e.TempoMaxSeg, e.DescansoSeg, e.LimiteEsforco, e.Observacao, e.SubstitutoId,
                e.Series.Select(x => new NovaSerie(x.Semana, x.Numero, x.Tipo, x.CargaKg)).ToList(), e.Id)).ToList(),
            s.Id)).ToList());

    private static EdicaoMesocicloDto ComExercicios(EdicaoMesocicloDto e, Func<List<NovoExercicioPrescrito>, List<NovoExercicioPrescrito>> f) =>
        e with { Sessoes = [e.Sessoes[0] with { Exercicios = f(e.Sessoes[0].Exercicios) }] };

    [Fact] // RN-028
    public async Task Semanas_iniciadas_ficam_travadas_e_as_futuras_mudam()
    {
        var m = await CriarAtivoNaSemana2Async();
        Assert.Equal(2, m.UltimaSemanaTravada);
        var idsSemana1 = m.Sessoes[0].Exercicios[0].Series.Where(s => s.Semana == 1).Select(s => s.Id).ToList();

        // Tenta mudar todas as semanas para 40 kg: só a 3 e a 4 podem mudar.
        var edicao = ComExercicios(ParaEdicao(m), exs =>
            [exs[0] with { Series = exs[0].Series.Select(s => s with { CargaKg = 40m }).ToList() }, exs[1]]);
        var r = await ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, edicao, default));

        var depois = (await ComServicoAsync(s => s.ObterAsync(_cliente, m.Id, default)))!;
        var supino = depois.Sessoes[0].Exercicios[0];
        Assert.Equal([20m, 22m, 22m, 24m, 40m, 40m, 40m, 40m], supino.Series.Select(s => s.CargaKg!.Value));
        Assert.Equal(idsSemana1, supino.Series.Where(s => s.Semana == 1).Select(s => s.Id)); // referências da execução intactas
        Assert.Equal(m.Versao + 1, r!.Mesociclo.Versao);
    }

    [Fact] // RN-028 / decisão 15/12/2026: dados do exercício valem a partir da próxima sessão
    public async Task Dados_do_exercicio_e_exercicio_novo_sao_aplicados()
    {
        var m = await CriarAtivoNaSemana2Async();
        var edicao = ComExercicios(ParaEdicao(m), exs =>
            [exs[0] with { RepsMin = 6, RepsMax = 8, Observacao = "Pausa no peito" }, exs[1], Prescrever(Triceps, 4, 20m)]);

        await ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, edicao, default));

        var exs = (await ComServicoAsync(s => s.ObterAsync(_cliente, m.Id, default)))!.Sessoes[0].Exercicios;
        Assert.Equal((6, 8, "Pausa no peito"), (exs[0].RepsMin!.Value, exs[0].RepsMax!.Value, exs[0].Observacao));
        Assert.Equal(m.Sessoes[0].Exercicios[0].Id, exs[0].Id);
        // Exercício novo entra só nas semanas futuras
        Assert.Equal([3, 4], exs[2].Series.Select(s => s.Semana));
    }

    [Fact] // RN-028
    public async Task Exercicio_com_semana_iniciada_nao_pode_ser_removido()
    {
        var m = await CriarAtivoNaSemana2Async();
        var edicao = ComExercicios(ParaEdicao(m), exs => [exs[0]]);

        await Assert.ThrowsAsync<ArgumentException>(() => ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, edicao, default)));
    }

    [Fact] // RN-028: rascunho ainda não executado pode mudar tudo
    public async Task Rascunho_pode_ser_reescrito_inteiro()
    {
        var novo = new NovoMesociclo(5, "hipertrofia", 4, Hoje.AddDays(30), null, null, [],
            [new NovaSessao("Push", 1, null, [Prescrever(Supino, 4, 20m)])]);
        var criado = await ComServicoAsync(s => s.CriarAsync(_cliente, novo, default));
        var m = (await ComServicoAsync(s => s.ObterAsync(_cliente, criado.Mesociclo.Id, default)))!;

        var edicao = ParaEdicao(m) with
        {
            SemanasTotal = 5,
            Semanas = [new NovaSemana(1, TiposSemana.Deload, "leve")],
            Sessoes = [new NovaSessao("Pull", 2, null, [Prescrever(Rosca, 5, 12m)])],
        };
        await ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, edicao, default));

        var depois = (await ComServicoAsync(s => s.ObterAsync(_cliente, m.Id, default)))!;
        Assert.Equal(0, depois.UltimaSemanaTravada);
        Assert.Equal(5, depois.Semanas.Count);
        Assert.Equal(TiposSemana.Deload, depois.Semanas[0].Tipo);
        Assert.Equal("Pull", Assert.Single(depois.Sessoes).Nome);
        Assert.Equal(5, Assert.Single(depois.Sessoes[0].Exercicios).Series.Count);
    }

    [Fact] // Segurança: ids de outro mesociclo viram registros novos, nunca alteram o outro
    public async Task Ids_de_outro_mesociclo_sao_tratados_como_novos()
    {
        var outro = await CriarAtivoNaSemana2Async();
        var novo = new NovoMesociclo(6, "secar", 4, Hoje.AddDays(30), null, null, [],
            [new NovaSessao("Pull", 2, null, [Prescrever(Rosca, 4, 12m)])]);
        var criado = await ComServicoAsync(s => s.CriarAsync(_cliente, novo, default));
        var m = (await ComServicoAsync(s => s.ObterAsync(_cliente, criado.Mesociclo.Id, default)))!;

        var edicao = ParaEdicao(m) with { Sessoes = [ParaEdicao(outro).Sessoes[0]] };
        await ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, edicao, default));

        var editado = (await ComServicoAsync(s => s.ObterAsync(_cliente, m.Id, default)))!;
        Assert.NotEqual(outro.Sessoes[0].Id, editado.Sessoes[0].Id);
        var intacto = (await ComServicoAsync(s => s.ObterAsync(_cliente, outro.Id, default)))!;
        Assert.Equal(outro.Sessoes[0].Exercicios.Count, intacto.Sessoes[0].Exercicios.Count);
        await using var db = pg.NovoContexto();
        Assert.Equal(1, await db.Set<Sessao>().CountAsync(s => s.Id == outro.Sessoes[0].Id));
    }

    [Fact] // RN-028
    public async Task Data_de_inicio_nao_muda_depois_de_comecar()
    {
        var m = await CriarAtivoNaSemana2Async();
        var edicao = ParaEdicao(m) with { DataInicio = m.DataInicio.AddDays(7) };
        await Assert.ThrowsAsync<ArgumentException>(() => ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, edicao, default)));
    }

    [Fact] // RN-014: evitado depois de iniciado não trava a edição do resto
    public async Task Exercicio_evitado_que_ja_estava_no_mesociclo_nao_impede_a_edicao()
    {
        var m = await CriarAtivoNaSemana2Async();
        _academia.Evitados.Add(Supino.Id);

        var r = await ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, ParaEdicao(m) with { Briefing = "novo" }, default));
        Assert.Contains(r!.Avisos, a => a.Contains("evitados"));

        var comNovo = ComExercicios(ParaEdicao(m), exs => [.. exs, Prescrever(Supino, 4, 20m)]);
        await Assert.ThrowsAsync<ErroValidacao>(() => ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, comNovo, default)));
    }

    [Fact] // limite de volume: um pedido não pode encher o banco
    public async Task Edicao_gigante_e_recusada()
    {
        var m = await CriarAtivoNaSemana2Async();
        var e = ParaEdicao(m);
        await Assert.ThrowsAsync<ErroValidacao>(() => ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, e with { Briefing = new string('a', 5001) }, default)));
        await Assert.ThrowsAsync<ErroValidacao>(() => ComServicoAsync(s => s.EditarAsync(_cliente, m.Id,
            e with { Sessoes = Enumerable.Repeat(e.Sessoes[0], 15).ToList() }, default)));
    }

    [Fact]
    public async Task Edicao_de_versao_antiga_e_recusada()
    {
        var m = await CriarAtivoNaSemana2Async();
        await ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, ParaEdicao(m) with { Versao = m.Versao }, default));
        await Assert.ThrowsAsync<ErroValidacao>(() =>
            ComServicoAsync(s => s.EditarAsync(_cliente, m.Id, ParaEdicao(m) with { Versao = m.Versao }, default)));
    }

    // ---- RN-028B: progressão aprovada ajusta cargas da semana atual (só exercícios ainda não feitos) ----

    private async Task AjustarAsync(Guid mesocicloId, int semana, Dictionary<Guid, decimal?> cargas)
    {
        await using var db = pg.NovoContexto();
        var relogio = new RelogioFixo(Agora);
        var mesociclos = new ServicoMesociclos(new RepositorioMesociclos(db), new CatalogoFalso(Supino, Rosca, Triceps),
            new AcademiaFalsa(), new RestricoesFalsas(), relogio);
        var porta = new PortaProgressao(mesociclos, new ServicoExecucao(new RepositorioExecucao(db), relogio), new RepositorioMesociclos(db), relogio);
        await porta.AjustarCargasAsync(_cliente, mesocicloId, semana, cargas, default);
    }

    private async Task RegistrarSerieAsync(MesocicloDto m, ExercicioPrescritoDto ex, int semana)
    {
        await using var db = pg.NovoContexto();
        var servico = new ServicoExecucao(new RepositorioExecucao(db), new RelogioFixo(Agora));
        var sessaoExec = Guid.NewGuid();
        var serie = ex.Series.First(x => x.Semana == semana);
        var r = await servico.ReceberLoteAsync(_cliente, new LoteExecucao(
            [new SessaoExecutadaDto(sessaoExec, m.Sessoes[0].Id, semana, Agora.AddHours(-1), null, "em_andamento", m.Versao)],
            [new SerieExecutadaDto(Guid.NewGuid(), sessaoExec, serie.Id, ex.ExercicioId, 1, serie.CargaKg, 9, null, "apertado", "realizada", null, null, Agora.AddMinutes(-50))]), default);
        Assert.Empty(r.Rejeitadas);
    }

    [Fact]
    public async Task RN028B_ajusta_carga_na_semana_atual_de_exercicio_ainda_nao_feito()
    {
        var m = await CriarAtivoNaSemana2Async();
        var rosca = m.Sessoes[0].Exercicios.Single(e => e.ExercicioId == Rosca.Id);
        var serie = rosca.Series.Single(x => x.Semana == 2);

        await AjustarAsync(m.Id, 2, new() { [serie.Id] = 14m });

        var depois = (await ComServicoAsync(s => s.ObterAsync(_cliente, m.Id, default)))!;
        Assert.Equal(14m, depois.Sessoes[0].Exercicios.Single(e => e.Id == rosca.Id).Series.Single(x => x.Id == serie.Id).CargaKg);
        Assert.Equal(m.Versao + 1, depois.Versao);
    }

    [Fact]
    public async Task RN028B_exercicio_ja_feito_na_semana_nao_muda_a_carga()
    {
        var m = await CriarAtivoNaSemana2Async();
        var supino = m.Sessoes[0].Exercicios.Single(e => e.ExercicioId == Supino.Id);
        await RegistrarSerieAsync(m, supino, 2);

        var serie = supino.Series.First(x => x.Semana == 2);
        await Assert.ThrowsAsync<ErroValidacao>(() => AjustarAsync(m.Id, 2, new() { [serie.Id] = 30m }));
        // semana futura continua livre
        await AjustarAsync(m.Id, 3, new() { [supino.Series.First(x => x.Semana == 3).Id] = 30m });
    }
}
