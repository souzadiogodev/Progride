namespace Academia.Domain;

public static class TiposEquipamento
{
    public const string Halter = "halter";
    public const string Barra = "barra";
    public const string Polia = "polia";
    public const string Maquina = "maquina";
    public const string Anilha = "anilha";
    public const string PesoCorporal = "peso_corporal";
    public const string Outro = "outro";

    public static readonly string[] Todos = [Halter, Barra, Polia, Maquina, Anilha, PesoCorporal, Outro];

    /// <summary>Equipamentos sem carga externa (RN-013).</summary>
    public static bool SemCarga(string tipo) => tipo is PesoCorporal;
}

public class PerfilAcademia
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public string Nome { get; private set; } = "";
    public bool Padrao { get; private set; }
    public List<IncrementoEquipamento> Incrementos { get; private set; } = [];
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    public const decimal CargaMaxKg = 9999.99m;
    public const int ValoresMax = 200;

    private PerfilAcademia() { }

    /// <summary>RN-010: perfil inicial com os incrementos padrão.</summary>
    public static PerfilAcademia CriarPadrao(Guid usuarioId)
    {
        var p = new PerfilAcademia { UsuarioId = usuarioId, Nome = "Minha academia", Padrao = true };
        p.Incrementos.AddRange([
            new IncrementoEquipamento(p.Id, TiposEquipamento.Halter, 2m),
            new IncrementoEquipamento(p.Id, TiposEquipamento.Polia, 2.5m),
            new IncrementoEquipamento(p.Id, TiposEquipamento.Maquina, 5m),
            new IncrementoEquipamento(p.Id, TiposEquipamento.Barra, 2m),
            new IncrementoEquipamento(p.Id, TiposEquipamento.Anilha, 2m),
        ]);
        return p;
    }

    public IncrementoEquipamento? IncrementoDe(string tipoEquipamento) =>
        Incrementos.FirstOrDefault(i => i.TipoEquipamento == tipoEquipamento);

    public void DefinirIncremento(string tipo, decimal incrementoKg, decimal cargaMinKg, decimal? cargaMaxKg, decimal[]? valoresEspecificos)
    {
        if (!TiposEquipamento.Todos.Contains(tipo)) throw new ArgumentException($"Tipo de equipamento inválido: {tipo}");
        if (new[] { incrementoKg, cargaMinKg, cargaMaxKg ?? 0 }.Concat(valoresEspecificos ?? []).Any(v => v is < 0 or > CargaMaxKg || decimal.Round(v, 2) != v))
            throw new ArgumentException("Peso inválido: use valores de 0 a 9999,99 com até 2 casas.");
        if (valoresEspecificos?.Length > ValoresMax) throw new ArgumentException($"Informe no máximo {ValoresMax} pesos.");
        _ = new Degraus(incrementoKg, cargaMinKg, cargaMaxKg, valoresEspecificos); // valida
        var atual = IncrementoDe(tipo);
        if (atual is null) Incrementos.Add(new IncrementoEquipamento(Id, tipo, incrementoKg, cargaMinKg, cargaMaxKg, valoresEspecificos));
        else atual.Alterar(incrementoKg, cargaMinKg, cargaMaxKg, valoresEspecificos);
        AtualizadoEm = DateTimeOffset.UtcNow;
    }
}

public class IncrementoEquipamento
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid PerfilAcademiaId { get; private set; }
    public string TipoEquipamento { get; private set; } = "";
    public decimal IncrementoKg { get; private set; }
    public decimal CargaMinKg { get; private set; }
    public decimal? CargaMaxKg { get; private set; }
    public decimal[]? ValoresEspecificos { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    private IncrementoEquipamento() { }

    public IncrementoEquipamento(Guid perfilId, string tipo, decimal incrementoKg, decimal cargaMinKg = 0,
        decimal? cargaMaxKg = null, decimal[]? valoresEspecificos = null)
    {
        PerfilAcademiaId = perfilId;
        TipoEquipamento = tipo;
        Alterar(incrementoKg, cargaMinKg, cargaMaxKg, valoresEspecificos);
    }

    public void Alterar(decimal incrementoKg, decimal cargaMinKg, decimal? cargaMaxKg, decimal[]? valoresEspecificos)
    {
        IncrementoKg = incrementoKg;
        CargaMinKg = cargaMinKg;
        CargaMaxKg = cargaMaxKg;
        ValoresEspecificos = valoresEspecificos is { Length: > 0 } ? valoresEspecificos : null;
        AtualizadoEm = DateTimeOffset.UtcNow;
    }
}

/// <summary>RN-014: exercício que o usuário não quer fazer.</summary>
public class ExercicioEvitado
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public Guid ExercicioId { get; private set; }
    public string? Motivo { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset AtualizadoEm { get; private set; } = DateTimeOffset.UtcNow;

    private ExercicioEvitado() { }

    public ExercicioEvitado(Guid usuarioId, Guid exercicioId, string? motivo)
    {
        UsuarioId = usuarioId;
        ExercicioId = exercicioId;
        Motivo = motivo;
    }
}
