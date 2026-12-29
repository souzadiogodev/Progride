using System.Text.Json.Nodes;
using Progride.Mcp;

namespace IA.Tests;

/// <summary>RN-076 e RN-079: o que sai da API para a conversa com a IA.</summary>
public class ResumosTestes
{
    private static JsonNode J(string json) => JsonNode.Parse(json)!;

    [Fact]
    public void Atleta_vai_sem_data_de_nascimento() =>
        Assert.Equal("""{"objetivo":"secar","experiencia":null,"diasPorSemana":5,"sexo":null}""",
            Resumos.Atleta(J("""{"objetivo":"secar","diasPorSemana":5,"dataNascimento":"1990-01-01","alturaCm":180}"""))!.ToJsonString());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Alerta_de_restricao_so_com_consentimento(bool consentiu)
    {
        var m = J("""{"semanaAtual":2,"sessoes":[{"nome":"Push","exercicios":[{"nome":"Supino","alertas":["Dor no ombro"],"series":[{"semana":1,"cargaKg":10},{"semana":2,"cargaKg":12}]}]}]}""");
        var texto = Resumos.Mesociclo(m, consentiu)!.ToJsonString();
        Assert.Equal(consentiu, texto.Contains("ombro"));
        Assert.Contains("\"cargasDaSemana\":[12]", texto);
    }

    [Fact]
    public void Treino_recente_traz_series_sem_o_motivo_da_pulada()
    {
        var recentes = J("""
            [{"sessao":{"sessaoId":"s1","iniciadaEm":"2026-12-28","semanaNumero":1,"status":"concluida"},"series":[
              {"exercicioId":"e1","status":"realizada","cargaKg":40.5,"reps":10,"tempoSeg":null,"esforcoValor":"apertado"},
              {"exercicioId":"e1","status":"nao_realizada","motivoNaoRealizada":"dor no joelho"},
              {"exercicioId":"e2","status":"realizada","cargaKg":null,"reps":null,"tempoSeg":45,"esforcoValor":"sobrou"}]}]
            """);
        var treino = Resumos.Treinos(recentes, J("""{"sessoes":[{"id":"s1","nome":"Push"}]}"""), J("""[{"exercicioId":"e1","nome":"Supino"},{"exercicioId":"e2","nome":"Prancha"}]"""))[0]!;
        Assert.Equal("Push", (string)treino["sessao"]!);
        Assert.Equal("40.5 kg x 10 reps (apertado) | não feita", (string)treino["exercicios"]!["Supino"]!);
        Assert.Equal("45 s (sobrou)", (string)treino["exercicios"]!["Prancha"]!);
    }

    [Fact]
    public void Sem_mesociclo_nem_treino_nao_quebra()
    {
        Assert.Null(Resumos.Mesociclo(null, true));
        Assert.Null(Resumos.Musculos(null));
        Assert.Equal("[]", Resumos.Treinos(null, null, null).ToJsonString());
        Assert.Equal("[]", Resumos.Estagnados(null).ToJsonString());
    }
}
