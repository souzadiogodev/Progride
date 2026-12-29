using Catalogo.Domain;

namespace Treino.Tests;

/// <summary>RN-015: variações são exercícios próprios, ligados como substitutos, sem perder o histórico.</summary>
public class CatalogoOficialTestes
{
    private static readonly HashSet<string> Codigos = CatalogoOficial.Exercicios.Select(e => e.Codigo).ToHashSet();

    [Fact]
    public void Codigos_e_nomes_nao_se_repetem()
    {
        Assert.Equal(CatalogoOficial.Exercicios.Length, Codigos.Count);
        Assert.Equal(CatalogoOficial.Exercicios.Length, CatalogoOficial.Exercicios.Select(e => e.Nome).Distinct().Count());
    }

    [Fact]
    public void Substitutos_existem_e_nao_apontam_para_si_mesmos()
    {
        Assert.All(CatalogoOficial.Substitutos, s =>
        {
            Assert.Contains(s.Exercicio, Codigos);
            Assert.Contains(s.Substituto, Codigos);
            Assert.NotEqual(s.Exercicio, s.Substituto);
        });
        Assert.Equal(CatalogoOficial.Substitutos.Length,
            CatalogoOficial.Substitutos.Select(s => (s.Exercicio, s.Substituto)).Distinct().Count());
    }

    [Fact]
    public void Nenhum_exercicio_junta_variacoes_no_nome() =>
        Assert.DoesNotContain(CatalogoOficial.Exercicios, e => e.Nome.Contains(" / ") || e.Nome.Contains(" ou ") || e.Nome.Contains("à escolha"));

    [Theory] // Códigos que já têm histórico gravado: mudar um deles orfanaria as séries.
    [InlineData("crossover")]
    [InlineData("triceps_escolha")]
    [InlineData("agachamento_hack")]
    [InlineData("hiperextensao_pull_through")]
    public void Codigos_com_historico_continuam_no_catalogo(string codigo) => Assert.Contains(codigo, Codigos);

    [Theory]
    [InlineData("crossover", "peck_deck")]
    [InlineData("crossover", "crucifixo_halteres")]
    [InlineData("agachamento_hack", "agachamento_bulgaro")]
    [InlineData("hiperextensao_pull_through", "hiperextensao")]
    public void Variacoes_se_substituem_nos_dois_sentidos(string a, string b)
    {
        Assert.Contains(CatalogoOficial.Substitutos, s => s.Exercicio == a && s.Substituto == b);
        Assert.Contains(CatalogoOficial.Substitutos, s => s.Exercicio == b && s.Substituto == a);
    }
}
