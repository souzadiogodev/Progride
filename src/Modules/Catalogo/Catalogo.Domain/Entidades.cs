namespace Catalogo.Domain;

public static class Regioes
{
    public const string Superior = "superior";
    public const string Inferior = "inferior";
    public const string Core = "core";
}

public static class TiposMedida
{
    // RN-013
    public const string CargaReps = "carga_reps";
    public const string Reps = "reps";
    public const string Tempo = "tempo";
}

public static class PapeisMusculo
{
    public const string Principal = "principal";
    public const string Secundario = "secundario";
}

public class GrupoMuscular
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = "";
    public string CodigoMalha3d { get; set; } = "";
    public string Regiao { get; set; } = "";
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;
}

public class Equipamento
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = "";
    /// <summary>halter, barra, polia, maquina, anilha, peso_corporal, outro — casa com academia.incremento_equipamento.</summary>
    public string Tipo { get; set; } = "";
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;
}

public class Exercicio
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = "";
    public Guid EquipamentoId { get; set; }
    public Equipamento? Equipamento { get; set; }
    public string PadraoMovimento { get; set; } = "";
    public string TipoMedida { get; set; } = TiposMedida.CargaReps;
    /// <summary>Usado na RN-026 (grandes param no apertado na fase secar).</summary>
    public bool Multiarticular { get; set; }
    public string? DicasTecnicas { get; set; }
    public string? AnimacaoUrl { get; set; }
    public string? AnimacaoErroUrl { get; set; }
    public string? MiniaturaUrl { get; set; }
    public DateTimeOffset? AnimacaoValidadaEm { get; set; }
    /// <summary>null = catálogo oficial (RN-097A).</summary>
    public Guid? AutorId { get; set; }
    public List<ExercicioMusculo> Musculos { get; set; } = [];
    public List<ExercicioSubstituto> Substitutos { get; set; } = [];
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; set; } = DateTimeOffset.UtcNow;
}

public class ExercicioMusculo
{
    public Guid ExercicioId { get; set; }
    public Guid GrupoMuscularId { get; set; }
    public GrupoMuscular? GrupoMuscular { get; set; }
    public string Papel { get; set; } = PapeisMusculo.Principal;
}

public class ExercicioSubstituto
{
    public Guid ExercicioId { get; set; }
    public Guid SubstitutoId { get; set; }
    public string? Motivo { get; set; }
}
