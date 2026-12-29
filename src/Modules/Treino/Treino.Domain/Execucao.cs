namespace Treino.Domain;

public static class StatusSessaoExecutada
{
    // RN-042
    public const string EmAndamento = "em_andamento";
    public const string Concluida = "concluida";
    public const string Parcial = "parcial";
    /// <summary>RN-042A: começado por engano. Fica no banco, mas não conta em lugar nenhum.</summary>
    public const string Descartada = "descartada";
    public static readonly string[] Todos = [EmAndamento, Concluida, Parcial, Descartada];
}

public static class StatusSerieExecutada
{
    // RN-040
    public const string Realizada = "realizada";
    public const string NaoRealizada = "nao_realizada";
    public static readonly string[] Todos = [Realizada, NaoRealizada];
}

/// <summary>RN-036: escala padrão de 3 níveis e a conversão aproximada para RIR.</summary>
public static class Sensacao
{
    public const string Sobrou = "sobrou";
    public const string Apertado = "apertado";
    public const string NoTalo = "no_talo";
    public static readonly string[] Todos = [Sobrou, Apertado, NoTalo];

    public static decimal? ParaRir(string? valor) => valor switch
    {
        Sobrou => 2m,
        Apertado => 1m,
        NoTalo => 0m,
        _ => null,
    };
}

/// <summary>Sessão de treino feita pelo cliente. Id gerado no app (ADR-004).</summary>
public class SessaoExecutada
{
    public Guid Id { get; set; }
    public Guid SessaoId { get; set; }
    public Guid ClienteId { get; set; }
    public int SemanaNumero { get; set; }
    public DateTimeOffset IniciadaEm { get; set; }
    public DateTimeOffset? ConcluidaEm { get; set; }
    public string Status { get; set; } = StatusSessaoExecutada.EmAndamento;
    public int VersaoMesociclo { get; set; }
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// O status só avança (em_andamento → concluida/parcial/descartada). Um lote antigo reenviado
    /// depois não pode reabrir uma sessão já encerrada. Devolve true se mudou algo.
    /// </summary>
    public bool AtualizarStatus(string status, DateTimeOffset? concluidaEm)
    {
        if (Status != StatusSessaoExecutada.EmAndamento || status == StatusSessaoExecutada.EmAndamento) return false;
        Status = status;
        ConcluidaEm = concluidaEm ?? DateTimeOffset.UtcNow;
        AtualizadoEm = DateTimeOffset.UtcNow;
        return true;
    }
}

/// <summary>
/// Série executada: append-only (ADR-004). Id gerado no app; o servidor grava por id
/// e nunca sobrescreve (RN-039C). Correção = novo registro com CorrigeSerieId (RN-038).
/// </summary>
public class SerieExecutada
{
    /// <summary>RN-038 (prazo de correção; vira configuração do admin com RN-098).</summary>
    public static readonly TimeSpan PrazoCorrecao = TimeSpan.FromHours(24);

    public Guid Id { get; set; }
    public Guid SessaoExecutadaId { get; set; }
    public Guid? SeriePrescritaId { get; set; }
    public Guid ExercicioId { get; set; }
    public int NumeroSerie { get; set; }
    public decimal? CargaKg { get; set; }
    public int? Reps { get; set; }
    public int? TempoSeg { get; set; }
    public string? EsforcoValor { get; set; }
    public decimal? RirNormalizado { get; set; }
    public string Status { get; set; } = StatusSerieExecutada.Realizada;
    public string? MotivoNaoRealizada { get; set; }
    public Guid? CorrigeSerieId { get; set; }
    public DateTimeOffset RegistradaEm { get; set; }
    public DateTimeOffset RecebidaEm { get; set; }

    /// <summary>Mesmo conteúdo (ignora RecebidaEm): reenvio idêntico é confirmado sem gravar de novo.</summary>
    public bool MesmoConteudo(SerieExecutada o) =>
        SessaoExecutadaId == o.SessaoExecutadaId
        && SeriePrescritaId == o.SeriePrescritaId
        && ExercicioId == o.ExercicioId
        && NumeroSerie == o.NumeroSerie
        && CargaKg == o.CargaKg
        && Reps == o.Reps
        && TempoSeg == o.TempoSeg
        && EsforcoValor == o.EsforcoValor
        && Status == o.Status
        && MotivoNaoRealizada == o.MotivoNaoRealizada
        && CorrigeSerieId == o.CorrigeSerieId
        && Math.Abs((RegistradaEm - o.RegistradaEm).TotalMilliseconds) < 1; // timestamptz guarda microssegundos
}

/// <summary>
/// RN-041: "Senti dor" durante o treino. Id gerado no app e enviado na mesma fila das séries
/// (funciona offline). A notificação ao personal fica para a F2 (NotificadoEm).
/// </summary>
public class OcorrenciaDor
{
    public const int DescricaoMax = 500;

    public Guid Id { get; set; }
    public Guid ClienteId { get; set; }
    public Guid ExercicioId { get; set; }
    public Guid? SerieExecutadaId { get; set; }
    public string Descricao { get; set; } = "";
    public DateTimeOffset RegistradaEm { get; set; }
    public DateTimeOffset? NotificadoEm { get; set; }
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;

    public bool MesmoConteudo(OcorrenciaDor o) =>
        ExercicioId == o.ExercicioId
        && SerieExecutadaId == o.SerieExecutadaId
        && Descricao == o.Descricao
        && Math.Abs((RegistradaEm - o.RegistradaEm).TotalMilliseconds) < 1;
}
