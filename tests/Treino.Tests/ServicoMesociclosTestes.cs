using Academia.Application;
using Academia.Domain;
using Avaliacao.Application;
using Catalogo.Application;
using Treino.Application;
using Treino.Domain;

namespace Treino.Tests;

public class ServicoMesociclosTestes
{
    private static readonly Guid Cliente = Guid.NewGuid();
    private static readonly GrupoMuscularDto Peito = new(Guid.NewGuid(), "Peitoral maior", "superior");
    private static readonly ExercicioDto Supino = Ex("Supino reto com barra", "barra", principais: [Peito]);
    private static readonly ExercicioDto Polia = Ex("Tríceps na polia (corda)", "polia");
    private static readonly ExercicioDto Prancha = Ex("Prancha", "peso_corporal", "tempo");
    private static readonly ExercicioDto Rosca = Ex("Rosca (bíceps) na polia", "polia");
    private static readonly ExercicioDto HipThrust = Ex("Elevação pélvica (hip thrust)", "barra");

    private readonly RepoFalso _repo = new();
    private readonly AcademiaFalsa _academia = new();
    private readonly RestricoesFalsas _restricoes = new();
    private readonly ServicoMesociclos _servico;

    public ServicoMesociclosTestes() =>
        _servico = new ServicoMesociclos(_repo, new CatalogoFalso(Supino, Polia, Prancha, Rosca, HipThrust), _academia, _restricoes, TimeProvider.System);

    private static ExercicioDto Ex(string nome, string equip, string medida = "carga_reps", GrupoMuscularDto[]? principais = null) =>
        new(Guid.NewGuid(), nome, equip, "x", medida, false, null, principais ?? [], [], []);

    private static NovoExercicioPrescrito Prescrever(ExercicioDto ex, params decimal?[] cargasSemana1) =>
        new(ex.Id, null, ex.TipoMedida == "tempo" ? null : 8, ex.TipoMedida == "tempo" ? null : 10,
            ex.TipoMedida == "tempo" ? 45 : null, ex.TipoMedida == "tempo" ? 60 : null, null, null, null, null,
            cargasSemana1.Select((c, i) => new NovaSerie(1, i + 1, null, c)).ToList());

    private static NovoMesociclo Meso(int numero = 4, int semanas = 4, params NovoExercicioPrescrito[] exercicios) =>
        new(numero, "Secar", semanas, new DateOnly(2026, 11, 16), "briefing", null,
            [new NovaSemana(1, TiposSemana.Deload, "deload")],
            [new NovaSessao("Push", 1, null, exercicios.ToList())]);

    [Fact] // RN-011
    public async Task Carga_inexistente_no_equipamento_e_arredondada_com_aviso()
    {
        var r = await _servico.CriarAsync(Cliente, Meso(exercicios: Prescrever(Polia, 18m, 20m)), default);

        Assert.Equal(17.5m, _repo.Itens[0].Sessoes[0].Exercicios[0].Series[0].CargaKg);
        Assert.Equal(20m, _repo.Itens[0].Sessoes[0].Exercicios[0].Series[1].CargaKg);
        Assert.Single(r.Avisos);
        Assert.Contains("17.5", r.Avisos[0].Replace(',', '.'));
    }

    [Fact] // RN-013
    public async Task Exercicio_de_tempo_nao_guarda_carga()
    {
        var r = await _servico.CriarAsync(Cliente, Meso(exercicios: Prescrever(Prancha, 10m)), default);
        var serie = _repo.Itens[0].Sessoes[0].Exercicios[0].Series[0];
        Assert.Null(serie.CargaKg);
        Assert.Equal(TiposIntensidade.Livre, serie.IntensidadeTipo);
        Assert.Single(r.Avisos);
    }

    [Fact] // RN-014
    public async Task Exercicio_evitado_e_bloqueado()
    {
        _academia.Evitados.Add(HipThrust.Id);
        var e = await Assert.ThrowsAsync<ErroValidacao>(() => _servico.CriarAsync(Cliente, Meso(exercicios: Prescrever(HipThrust, 40m)), default));
        Assert.Contains("evitados", e.Message);
    }

    [Theory] // RN-020
    [InlineData(0)]
    [InlineData(17)]
    public async Task Duracao_fora_de_1_a_16_semanas_e_rejeitada(int semanas) =>
        await Assert.ThrowsAsync<ErroValidacao>(() => _servico.CriarAsync(Cliente, Meso(semanas: semanas, exercicios: Prescrever(Supino, 20m)), default));

    [Fact] // RN-020
    public async Task Numero_repetido_e_rejeitado()
    {
        await _servico.CriarAsync(Cliente, Meso(exercicios: Prescrever(Supino, 20m)), default);
        await Assert.ThrowsAsync<ErroValidacao>(() => _servico.CriarAsync(Cliente, Meso(exercicios: Prescrever(Supino, 20m)), default));
    }

    [Fact] // RN-022
    public async Task Semanas_nao_informadas_viram_normais()
    {
        await _servico.CriarAsync(Cliente, Meso(exercicios: Prescrever(Supino, 20m)), default);
        var tipos = _repo.Itens[0].Semanas.OrderBy(s => s.Numero).Select(s => s.Tipo);
        Assert.Equal([TiposSemana.Deload, TiposSemana.Normal, TiposSemana.Normal, TiposSemana.Normal], tipos);
    }

    [Fact] // RN-025
    public async Task Superset_com_um_exercicio_so_e_rejeitado()
    {
        var ex = Prescrever(Rosca, 20m) with { GrupoSuperset = "A" };
        await Assert.ThrowsAsync<ErroValidacao>(() => _servico.CriarAsync(Cliente, Meso(exercicios: ex), default));
    }

    [Fact] // RN-025
    public async Task Superset_com_dois_exercicios_seguidos_e_aceito()
    {
        await _servico.CriarAsync(Cliente, Meso(exercicios: [Prescrever(Rosca, 20m) with { GrupoSuperset = "a" }, Prescrever(Polia, 20m) with { GrupoSuperset = "A" }]), default);
        Assert.All(_repo.Itens[0].Sessoes[0].Exercicios, e => Assert.Equal("A", e.GrupoSuperset));
    }

    [Fact]
    public async Task Series_com_numeracao_furada_sao_rejeitadas()
    {
        var ex = Prescrever(Supino) with { Series = [new NovaSerie(1, 1, null, 20m), new NovaSerie(1, 3, null, 22m)] };
        await Assert.ThrowsAsync<ErroValidacao>(() => _servico.CriarAsync(Cliente, Meso(exercicios: ex), default));
    }

    [Fact] // RN-021
    public async Task Ativar_encerra_o_mesociclo_ativo_anterior()
    {
        await _servico.CriarAsync(Cliente, Meso(numero: 3, exercicios: Prescrever(Supino, 20m)), default);
        await _servico.CriarAsync(Cliente, Meso(numero: 4, exercicios: Prescrever(Supino, 22m)), default);
        var (m3, m4) = (_repo.Itens[0], _repo.Itens[1]);

        await _servico.AtivarAsync(Cliente, m3.Id, default);
        await _servico.AtivarAsync(Cliente, m4.Id, default);

        Assert.Equal(StatusMesociclo.Encerrado, m3.Status);
        Assert.Equal(StatusMesociclo.Ativo, m4.Status);
        Assert.Single(_repo.Itens, m => m.Status == StatusMesociclo.Ativo);
    }

    [Fact] // RN-030
    public async Task Restricao_ativa_vira_alerta_no_exercicio_do_grupo()
    {
        _restricoes.Ativas.Add(new RestricaoDto(Guid.NewGuid(), Peito.Id, null, "Pontada no peitoral direito", "Se voltar, pare.", "ativa", DateTimeOffset.UtcNow, null));
        await _servico.CriarAsync(Cliente, Meso(exercicios: [Prescrever(Supino, 20m), Prescrever(Polia, 20m)]), default);
        await _servico.AtivarAsync(Cliente, _repo.Itens[0].Id, default);

        var ativo = await _servico.AtivoAsync(Cliente, default);
        var exs = ativo!.Sessoes[0].Exercicios;
        Assert.Equal(["Pontada no peitoral direito — Se voltar, pare."], exs[0].Alertas);
        Assert.Empty(exs[1].Alertas);
    }

    [Theory]
    [InlineData("2026-11-15", null)]
    [InlineData("2026-11-16", 1)]
    [InlineData("2026-11-30", 3)]
    [InlineData("2026-12-13", 4)]
    [InlineData("2026-12-14", null)]
    public void Semana_atual_pela_data_de_inicio(string hoje, int? esperado)
    {
        var m = new Mesociclo { DataInicio = new DateOnly(2026, 11, 16), SemanasTotal = 4 };
        Assert.Equal(esperado, m.SemanaEm(DateOnly.Parse(hoje)));
    }

    // ---- dublês ----

    private class RepoFalso : IRepositorioMesociclos
    {
        public List<Mesociclo> Itens { get; } = [];
        public Task<Mesociclo?> ObterAsync(Guid c, Guid id, CancellationToken ct) => Task.FromResult(Itens.FirstOrDefault(m => m.ClienteId == c && m.Id == id));
        public Task<Mesociclo?> AtivoAsync(Guid c, CancellationToken ct) => Task.FromResult(Itens.FirstOrDefault(m => m.ClienteId == c && m.Status == StatusMesociclo.Ativo));
        public Task<List<Mesociclo>> ListarAsync(Guid c, CancellationToken ct) => Task.FromResult(Itens.Where(m => m.ClienteId == c).ToList());
        public Task<bool> NumeroExisteAsync(Guid c, int n, CancellationToken ct) => Task.FromResult(Itens.Any(m => m.ClienteId == c && m.Numero == n));
        public void Adicionar(Mesociclo m) => Itens.Add(m);
        public Task SalvarAsync(CancellationToken ct) => Task.CompletedTask;
        public Task EmTransacaoAsync(Func<Task> acao, CancellationToken ct) => acao();
    }

    private class CatalogoFalso(params ExercicioDto[] exs) : IConsultaCatalogo
    {
        public Task<IReadOnlyList<ExercicioDto>> ListarAsync(string? b, Guid? u, CancellationToken ct) => Task.FromResult<IReadOnlyList<ExercicioDto>>(exs);
        public Task<IReadOnlyDictionary<Guid, ExercicioDto>> ObterAsync(IEnumerable<Guid> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, ExercicioDto>>(exs.Where(e => ids.Contains(e.Id)).ToDictionary(e => e.Id));
        public Task<IReadOnlyList<GrupoMuscularDto>> GruposAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<GrupoMuscularDto>>([]);
    }

    private class AcademiaFalsa : IConsultaAcademia
    {
        public HashSet<Guid> Evitados { get; } = [];
        public Task<IReadOnlyDictionary<string, Degraus>> DegrausAsync(Guid u, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, Degraus>>(PerfilAcademia.CriarPadrao(u).Incrementos.ToDictionary(i => i.TipoEquipamento, Degraus.De));
        public Task<IReadOnlySet<Guid>> ExerciciosEvitadosAsync(Guid u, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(Evitados);
    }

    private class RestricoesFalsas : IConsultaRestricoes
    {
        public List<RestricaoDto> Ativas { get; } = [];
        public Task<IReadOnlyList<RestricaoDto>> AtivasAsync(Guid u, CancellationToken ct) => Task.FromResult<IReadOnlyList<RestricaoDto>>(Ativas);
    }
}
