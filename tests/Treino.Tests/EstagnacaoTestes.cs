using Treino.Domain;

namespace Treino.Tests;

/// <summary>RN-056A: 3 treinos seguidos sem passar do melhor resultado anterior.</summary>
public class EstagnacaoTestes
{
    private static ResultadoDoTreino T(decimal valor, bool deload = false, string fase = "hipertrofia") => new(valor, deload, fase);

    [Fact] public void Tres_treinos_sem_melhorar() => Assert.True(Estagnacao.Detectar([T(80), T(80), T(79), T(80)]));
    [Fact] public void Dois_treinos_ainda_nao() => Assert.False(Estagnacao.Detectar([T(79), T(80), T(80), T(78)]));
    [Fact] public void Melhorou_dentro_dos_tres() => Assert.False(Estagnacao.Detectar([T(80), T(80), T(81), T(80)]));
    [Fact] public void Poucos_treinos_para_comparar() => Assert.False(Estagnacao.Detectar([T(80), T(80), T(80)]));
    [Fact] public void Deload_nao_conta() => Assert.False(Estagnacao.Detectar([T(80), T(70, deload: true), T(80), T(79)]));
    [Fact] public void Quem_esta_em_secar_nao_recebe_aviso() => Assert.False(Estagnacao.Detectar([T(80), T(80), T(80), T(80), T(80, fase: "secar")])); // RN-048
    [Fact] public void Treinos_em_secar_nao_contam_depois() => Assert.False(Estagnacao.Detectar([T(80), T(78, fase: "secar"), T(78, fase: "secar"), T(79)]));
    [Fact] public void Sem_treino_nao_ha_aviso() => Assert.False(Estagnacao.Detectar([]));
}
