using Academia.Domain;
using Progressao.Domain;

namespace Progressao.Tests;

/// <summary>Um caso por regra (exemplos de docs/03-regras-negocio.md). Barra: degrau de 2 kg.</summary>
public class MotorProgressaoTestes
{
    private static readonly DateTimeOffset Seg = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private sealed class Escada(decimal incremento) : IEscadaCargas
    {
        private readonly Degraus _d = new(incremento);
        public decimal Arredondar(decimal c) => _d.Arredondar(c);
        public decimal Acima(decimal c) => _d.Acima(c);
        public decimal Abaixo(decimal c) => _d.Abaixo(c);
    }

    private static readonly IEscadaCargas Barra = new Escada(2m);

    private static List<SeriePlano> Plano(params decimal?[] cargas) =>
        cargas.Select((c, i) => new SeriePlano(Guid.NewGuid(), i + 1, TiposSerie.Trabalho, c)).ToList();

    private static SessaoFeita Feita(int semana, decimal carga, params int[] reps) =>
        new(semana, Seg.AddDays(7 * semana), reps.Select((r, i) => new SerieFeita(i + 1, carga, r, null, "apertado", true)).ToList());

    private static EntradaMotor Entrada(
        IReadOnlyList<SeriePlano> origem, IReadOnlyList<SessaoFeita> sessoes, IReadOnlyList<SeriePlano>? destino = null,
        int min = 8, int max = 10, string limite = "pode_no_talo", bool restricao = false, string fase = "hipertrofia",
        bool origemDeload = false, bool destinoDeload = false, int? referencia = null, IReadOnlyList<SeriePlano>? planoReferencia = null) =>
        new(new ExercicioMotor(min, max, null, null, limite, restricao), fase, 2, origemDeload, destinoDeload,
            origem, destino ?? origem, sessoes, referencia, planoReferencia ?? []);

    [Fact]
    public void RN043_topo_em_todas_as_series_sobe_um_degrau()
    {
        // 24 × 12 numa faixa 8–10 → 26
        var s = MotorProgressao.Calcular(Entrada(Plano(24, 24, 24), [Feita(2, 24, 12, 12, 12)]), Barra);
        Assert.Equal(Regras.Sobe, s.Regra);
        Assert.Equal([26m, 26m, 26m], s.Depois);
        Assert.Contains("24 kg × 12/12/12", s.Motivo);
    }

    [Fact]
    public void RN042D_parte_da_carga_real_e_nao_da_prescrita()
    {
        // prescrito 24, fez 26 × 10 → parte de 26 e sobe para 28
        var s = MotorProgressao.Calcular(Entrada(Plano(24, 24), [Feita(2, 26, 10, 10)]), Barra);
        Assert.Equal([26m, 26m], s.Antes);
        Assert.Equal([28m, 28m], s.Depois);
    }

    [Fact]
    public void RN043A_piramide_sobe_cada_serie_e_back_off_nao_atrapalha()
    {
        var origem = new List<SeriePlano>
        {
            new(Guid.NewGuid(), 1, "trabalho", 22), new(Guid.NewGuid(), 2, "trabalho", 24),
            new(Guid.NewGuid(), 3, "trabalho", 26), new(Guid.NewGuid(), 4, "back_off", 16),
        };
        var feita = new SessaoFeita(2, Seg, [
            new(1, 22, 10, null, "apertado", true), new(2, 24, 10, null, "apertado", true), new(3, 26, 10, null, "no_talo", true),
        ]); // back-off não feita
        var s = MotorProgressao.Calcular(Entrada(origem, [feita]), Barra);
        Assert.Equal(Regras.Sobe, s.Regra);
        Assert.Equal([24m, 26m, 28m, 18m], s.Depois);
    }

    [Fact]
    public void RN044_subiu_por_conta_e_reps_cairam_mantem()
    {
        // 26 × 6 numa faixa 8–10 (prescrito 24) → mantém 26
        var s = MotorProgressao.Calcular(Entrada(Plano(24, 24), [Feita(2, 26, 6, 6), Feita(1, 26, 6, 6)]), Barra);
        Assert.Equal(Regras.Mantem, s.Regra);
        Assert.Equal([26m, 26m], s.Depois);
        Assert.Contains("subiu a carga", s.Motivo);
    }

    [Fact]
    public void RN044_dentro_da_faixa_mantem()
    {
        var s = MotorProgressao.Calcular(Entrada(Plano(24, 24, 24), [Feita(2, 24, 10, 9, 8)]), Barra);
        Assert.Equal(Regras.Mantem, s.Regra);
        Assert.Equal([24m, 24m, 24m], s.Depois);
    }

    [Fact]
    public void RN044_topo_no_talo_em_exercicio_que_para_no_apertado_mantem()
    {
        var feita = new SessaoFeita(2, Seg, [new(1, 26, 8, null, "apertado", true), new(2, 26, 8, null, "no_talo", true)]);
        var s = MotorProgressao.Calcular(Entrada(Plano(26, 26), [feita], min: 6, max: 8, limite: "parar_no_apertado"), Barra);
        Assert.Equal(Regras.Mantem, s.Regra);
        Assert.Equal([26m, 26m], s.Depois);
    }

    [Fact]
    public void RN048_na_fase_secar_manter_e_sucesso()
    {
        var s = MotorProgressao.Calcular(Entrada(Plano(24), [Feita(2, 24, 9)], fase: "secar"), Barra);
        Assert.Contains("manter é sucesso", s.Motivo);
    }

    [Fact]
    public void RN046_duas_sessoes_seguidas_abaixo_do_minimo_na_mesma_carga_reduz()
    {
        var s = MotorProgressao.Calcular(Entrada(Plano(24, 24), [Feita(2, 24, 6, 5), Feita(1, 24, 6, 6)]), Barra);
        Assert.Equal(Regras.Reduz, s.Regra);
        Assert.Equal([22m, 22m], s.Depois);
    }

    [Fact]
    public void RN046_uma_sessao_ruim_isolada_mantem()
    {
        var s = MotorProgressao.Calcular(Entrada(Plano(24, 24), [Feita(2, 24, 5, 5), Feita(1, 24, 9, 9)]), Barra);
        Assert.Equal(Regras.Mantem, s.Regra);
    }

    [Fact]
    public void RN046_abaixo_em_cargas_diferentes_nao_reduz()
    {
        var s = MotorProgressao.Calcular(Entrada(Plano(24, 24), [Feita(2, 24, 5, 5), Feita(1, 22, 5, 5)]), Barra);
        Assert.Equal(Regras.Mantem, s.Regra);
    }

    [Fact]
    public void RN046_sessao_anterior_que_subiu_por_conta_propria_nao_conta()
    {
        // semana 1: prescrito 24, fez 26 × 6; semana 2: prescrito 26, fez 26 × 6 → ainda mantém
        var anterior = Feita(1, 26, 6, 6) with { Prescritas = Plano(24, 24) };
        var s = MotorProgressao.Calcular(Entrada(Plano(26, 26), [Feita(2, 26, 6, 6), anterior]), Barra);
        Assert.Equal(Regras.Mantem, s.Regra);
        Assert.Equal([26m, 26m], s.Depois);
    }

    [Fact]
    public void RN043B_sem_maximo_o_alvo_e_o_minimo()
    {
        var e = Entrada(Plano(24, 24), [Feita(2, 24, 8, 8)]);
        var s = MotorProgressao.Calcular(e with { Exercicio = e.Exercicio with { RepsMax = null } }, Barra);
        Assert.Equal([26m, 26m], s.Depois);
        Assert.Contains("(faixa 8)", s.Motivo);
    }

    [Fact]
    public void RN046A_uma_rep_abaixo_do_minimo_so_mantem()
    {
        var s = MotorProgressao.Calcular(Entrada(Plano(24, 24), [Feita(2, 24, 7, 7), Feita(1, 24, 7, 7)]), Barra);
        Assert.Equal(Regras.Mantem, s.Regra);
        Assert.Equal([24m, 24m], s.Depois);
    }

    [Fact]
    public void RN047_restricao_ativa_mantem_mesmo_batendo_o_topo()
    {
        var s = MotorProgressao.Calcular(Entrada(Plano(24), [Feita(2, 24, 12)], restricao: true), Barra);
        Assert.Equal(Regras.Restricao, s.Regra);
        Assert.Equal([24m], s.Depois);
    }

    [Fact]
    public void RN049B_sem_execucao_na_semana_repete_a_carga_dessa_semana()
    {
        var destino = Plano(22, 22); // cópia antiga da planilha
        var s = MotorProgressao.Calcular(Entrada(Plano(26, 26), [Feita(1, 24, 12, 12)], destino), Barra);
        Assert.Equal(Regras.SemExecucao, s.Regra);
        Assert.Equal([26m, 26m], s.Depois);
    }

    [Fact]
    public void RN045_semana_seguinte_ao_deload_segue_a_prescricao()
    {
        var destino = Plano(26, 26);
        var s = MotorProgressao.Calcular(Entrada(Plano(20, 20), [Feita(2, 20, 12, 12)], destino, origemDeload: true), Barra);
        Assert.Equal(Regras.Deload, s.Regra);
        Assert.Equal([26m, 26m], s.Depois);
    }

    [Fact]
    public void RN045_deload_usa_as_cargas_reais_da_semana_de_referencia_e_80_por_cento_com_restricao()
    {
        var referencia = Plano(24, 24);
        var destino = Plano(10, 10);
        var sessoes = new[] { Feita(2, 26, 9, 9), Feita(1, 30, 8, 8) };
        var s = MotorProgressao.Calcular(Entrada(Plano(26, 26), sessoes, destino, destinoDeload: true, referencia: 1, planoReferencia: referencia), Barra);
        Assert.Equal([30m, 30m], s.Depois);

        var comRestricao = MotorProgressao.Calcular(Entrada(Plano(26, 26), sessoes, destino, restricao: true, destinoDeload: true, referencia: 1, planoReferencia: referencia), Barra);
        Assert.Equal([24m, 24m], comRestricao.Depois); // 30 × 0,8 = 24
    }

    [Fact]
    public void RN011_carga_real_fora_do_degrau_e_arredondada_antes_de_subir()
    {
        // 25 não existe na barra (degrau 2): arredonda para 24 e sobe para 26
        var s = MotorProgressao.Calcular(Entrada(Plano(24), [Feita(2, 25, 11)]), Barra);
        Assert.Equal([24m], s.Antes);
        Assert.Equal([26m], s.Depois);
    }

    [Fact]
    public void Exercicio_por_tempo_sem_carga_bate_o_topo_e_mantem()
    {
        var plano = Plano(new decimal?[] { null });
        var feita = new SessaoFeita(2, Seg, [new(1, null, null, 60, "apertado", true)]);
        var entrada = new EntradaMotor(new ExercicioMotor(null, null, 30, 60, "pode_no_talo", false), "secar", 2, false, false,
            plano, plano, [feita], null, []);
        var s = MotorProgressao.Calcular(entrada, Barra);
        Assert.Equal(Regras.Mantem, s.Regra);
        Assert.Equal([null], s.Depois);
        Assert.Contains("aumente o tempo", s.Motivo);
    }
}
