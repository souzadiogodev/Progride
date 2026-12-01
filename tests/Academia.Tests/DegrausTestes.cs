using Academia.Domain;

namespace Academia.Tests;

public class DegrausTestes
{
    private static readonly Degraus Barra = new(2m);
    private static readonly Degraus Polia = new(2.5m);
    private static readonly Degraus Maquina = new(5m);

    [Theory] // RN-011
    [InlineData(26.3, 26)]
    [InlineData(25, 24)]     // empate: para baixo
    [InlineData(25.1, 26)]
    [InlineData(24, 24)]
    public void Barra_arredonda_para_o_degrau_mais_proximo(decimal carga, decimal esperado) =>
        Assert.Equal(esperado, Barra.Arredondar(carga));

    [Theory] // RN-011
    [InlineData(18, 17.5)]
    [InlineData(18.75, 17.5)] // empate: para baixo
    [InlineData(19, 20)]
    public void Polia_arredonda_em_degraus_de_2_5(decimal carga, decimal esperado) =>
        Assert.Equal(esperado, Polia.Arredondar(carga));

    [Fact] // RN-043: exemplo dos docs (24 × 12 na faixa 8–10 → 26)
    public void Barra_sobe_um_degrau_de_24_para_26() => Assert.Equal(26m, Barra.Acima(24m));

    [Fact] // RN-043: carga real fora do degrau sobe para o próximo válido
    public void Acima_de_carga_fora_do_degrau_vai_ao_proximo_valido() => Assert.Equal(26m, Barra.Acima(25m));

    [Fact] // RN-046
    public void Maquina_desce_um_degrau() => Assert.Equal(60m, Maquina.Abaixo(65m));

    [Fact]
    public void Abaixo_de_carga_fora_do_degrau_vai_ao_valido_logo_abaixo() => Assert.Equal(60m, Maquina.Abaixo(63m));

    [Fact]
    public void Nao_desce_abaixo_da_carga_minima() => Assert.Equal(0m, Maquina.Abaixo(0m));

    [Fact]
    public void Respeita_carga_minima_e_maxima()
    {
        var d = new Degraus(5m, minimo: 10m, maximo: 100m);
        Assert.Equal(10m, d.Arredondar(3m));
        Assert.Equal(100m, d.Arredondar(140m));
        Assert.Equal(100m, d.Acima(100m));
        Assert.Equal(15m, d.Arredondar(15m));
    }

    [Fact] // RN-011: máquina com pinos irregulares
    public void Valores_especificos()
    {
        var d = new Degraus(0m, valoresEspecificos: [7m, 14m, 20m, 27m]);
        Assert.Equal(14m, d.Arredondar(16m));
        Assert.Equal(14m, d.Arredondar(17m)); // 14 e 20 estão a 3 kg: empate, para baixo
        Assert.Equal(20m, d.Arredondar(18m));
        Assert.Equal(27m, d.Acima(20m));
        Assert.Equal(14m, d.Abaixo(20m));
        Assert.Equal(27m, d.Acima(27m));
    }

    [Fact] // RN-010
    public void Perfil_padrao_tem_os_incrementos_da_referencia()
    {
        var p = PerfilAcademia.CriarPadrao(Guid.NewGuid());
        Assert.Equal(2m, p.IncrementoDe(TiposEquipamento.Halter)!.IncrementoKg);
        Assert.Equal(2.5m, p.IncrementoDe(TiposEquipamento.Polia)!.IncrementoKg);
        Assert.Equal(5m, p.IncrementoDe(TiposEquipamento.Maquina)!.IncrementoKg);
        Assert.Equal(2m, p.IncrementoDe(TiposEquipamento.Barra)!.IncrementoKg);
    }
}
