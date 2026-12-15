using Progressao.Domain;

namespace Progressao.Tests;

public class DecisaoProgressaoTestes
{
    private static readonly Guid Usuario = Guid.NewGuid();
    private static readonly Guid[] Series = [Guid.NewGuid(), Guid.NewGuid()];

    private static DecisaoProgressao Nova() =>
        new(Usuario, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2, 3, Series,
            new Sugestao(Regras.Sobe, "topo", [24m, 24m], [26m, 26m]));

    [Fact]
    public void Aceitar_aplica_a_sugestao_e_grava_quem_decidiu() // RN-049
    {
        var d = Nova();
        Assert.Equal([26m, 26m], d.Aceitar(Usuario, DateTimeOffset.UtcNow));
        Assert.Equal(StatusDecisao.Aprovada, d.Status);
        Assert.Equal(Usuario, d.DecididoPorId);
    }

    [Fact]
    public void Manter_fica_com_a_carga_de_partida() // RN-049E
    {
        var d = Nova();
        Assert.Equal([24m, 24m], d.Manter(Usuario, DateTimeOffset.UtcNow));
        Assert.Equal(StatusDecisao.Rejeitada, d.Status);
    }

    [Fact]
    public void Alterar_exige_uma_carga_por_serie() // RN-049E
    {
        var d = Nova();
        Assert.Throws<ArgumentException>(() => d.Alterar([28m], Usuario, DateTimeOffset.UtcNow));
        Assert.Equal([28m, 26m], d.Alterar([28m, 26m], Usuario, DateTimeOffset.UtcNow));
        Assert.Equal(StatusDecisao.Alterada, d.Status);
    }

    [Fact]
    public void Decisao_tomada_nao_muda_nem_por_recalculo_nem_por_nova_acao()
    {
        var d = Nova();
        d.Aceitar(Usuario, DateTimeOffset.UtcNow);
        Assert.False(d.Recalcular(Series, new Sugestao(Regras.Mantem, "x", [24m, 24m], [24m, 24m])));
        Assert.Equal([26m, 26m], d.CargasDepois);
        Assert.Throws<InvalidOperationException>(() => d.Manter(Usuario, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Sugestao_pendente_e_recalculada_com_execucao_nova()
    {
        var d = Nova();
        Assert.True(d.Recalcular(Series, new Sugestao(Regras.Mantem, "dentro da faixa", [24m, 24m], [24m, 24m])));
        Assert.Equal(Regras.Mantem, d.RegraAplicada);
        Assert.False(d.Recalcular(Series, new Sugestao(Regras.Mantem, "dentro da faixa", [24m, 24m], [24m, 24m])));
    }
}
