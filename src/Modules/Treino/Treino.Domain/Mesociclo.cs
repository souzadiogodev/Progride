namespace Treino.Domain;

public static class StatusMesociclo
{
    public const string Rascunho = "rascunho";
    public const string Publicado = "publicado";
    public const string Ativo = "ativo";
    public const string Encerrado = "encerrado";
}

public static class Fases
{
    // RN-020 (lista padrão; fases do personal ficam para a F2)
    public static readonly string[] Padrao = ["hipertrofia", "secar", "manutencao", "forca"];
}

public static class TiposSemana
{
    public const string Normal = "normal";
    public const string Deload = "deload";
}

public static class LimitesEsforco
{
    // RN-026
    public const string PodeNoTalo = "pode_no_talo";
    public const string UltimaNoTalo = "ultima_no_talo";
    public const string PararNoApertado = "parar_no_apertado";
    public static readonly string[] Todos = [PodeNoTalo, UltimaNoTalo, PararNoApertado];
}

public static class TiposSerie
{
    public const string Aquecimento = "aquecimento";
    public const string Trabalho = "trabalho";
    public const string BackOff = "back_off";
    public static readonly string[] Todos = [Aquecimento, Trabalho, BackOff];
}

public static class TiposIntensidade
{
    // RN-031: o MVP só usa carga e livre (ADR-009)
    public const string Carga = "carga";
    public const string Livre = "livre";
}

public class Mesociclo
{
    public const int SemanasMin = 1;
    public const int SemanasMax = 16;

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ClienteId { get; set; }
    public Guid AutorId { get; set; }
    public string Origem { get; set; } = "manual";
    public Guid? ModeloOrigemId { get; set; }
    public Guid? PedidoId { get; set; }
    public int Numero { get; set; }
    public string Fase { get; set; } = "";
    public int SemanasTotal { get; set; }
    public DateOnly DataInicio { get; set; }
    public string? Briefing { get; set; }
    /// <summary>RN-029: metas da fase (cardio, passos, kcal, proteína) em JSON.</summary>
    public string? Metas { get; set; }
    public string EscalaEsforco { get; set; } = "sensacao3";
    public Guid? PerfilProgressaoId { get; set; }
    public string Status { get; private set; } = StatusMesociclo.Rascunho;
    public int Versao { get; private set; } = 1;
    public List<Semana> Semanas { get; set; } = [];
    public List<Sessao> Sessoes { get; set; } = [];
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>RN-021: ativar encerra o ativo anterior (feito pelo serviço).</summary>
    public void Ativar()
    {
        if (Status == StatusMesociclo.Encerrado) throw new ArgumentException("Mesociclo encerrado não pode ser ativado.");
        Status = StatusMesociclo.Ativo;
        AtualizadoEm = DateTimeOffset.UtcNow;
    }

    public void Encerrar()
    {
        Status = StatusMesociclo.Encerrado;
        AtualizadoEm = DateTimeOffset.UtcNow;
    }

    /// <summary>Semana corrente (1..total) pela data de início; null se ainda não começou ou já terminou.</summary>
    public int? SemanaEm(DateOnly hoje)
    {
        if (hoje < DataInicio) return null;
        var semana = (hoje.DayNumber - DataInicio.DayNumber) / 7 + 1;
        return semana <= SemanasTotal ? semana : null;
    }
}

public class Semana
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid MesocicloId { get; set; }
    public int Numero { get; set; }
    public string Tipo { get; set; } = TiposSemana.Normal;
    public string? Observacao { get; set; }
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;
}

public class Sessao
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid MesocicloId { get; set; }
    public string Nome { get; set; } = "";
    public int Ordem { get; set; }
    /// <summary>1 = segunda … 7 = domingo (RN-023).</summary>
    public int? DiaSemanaSugerido { get; set; }
    public string? Observacao { get; set; }
    public List<ExercicioPrescrito> Exercicios { get; set; } = [];
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;
}

public class ExercicioPrescrito
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid SessaoId { get; set; }
    /// <summary>Referência ao catálogo (sem FK entre schemas, ADR-001).</summary>
    public Guid ExercicioId { get; set; }
    public int Ordem { get; set; }
    /// <summary>Mesma letra = superset (RN-025).</summary>
    public string? GrupoSuperset { get; set; }
    public int? RepsMin { get; set; }
    public int? RepsMax { get; set; }
    public int? TempoMinSeg { get; set; }
    public int? TempoMaxSeg { get; set; }
    public int? DescansoSeg { get; set; }
    public string LimiteEsforco { get; set; } = LimitesEsforco.PodeNoTalo;
    public string? Cadencia { get; set; }
    public string? Observacao { get; set; }
    public Guid? SubstitutoId { get; set; }
    public List<SeriePrescrita> Series { get; set; } = [];
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Uma linha por série por semana (pirâmide, back-off e deload diferentes por semana).</summary>
public class SeriePrescrita
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ExercicioPrescritoId { get; set; }
    public int SemanaNumero { get; set; }
    public int NumeroSerie { get; set; }
    public string TipoSerie { get; set; } = TiposSerie.Trabalho;
    public string IntensidadeTipo { get; set; } = TiposIntensidade.Carga;
    public decimal? CargaKg { get; set; }
    public decimal? IntensidadeValor { get; set; }
    public string? Tecnica { get; set; }
    public string? TecnicaParams { get; set; }
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;
}
