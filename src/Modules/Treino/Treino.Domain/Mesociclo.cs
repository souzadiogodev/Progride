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
    public static readonly string[] Padrao = ["hipertrofia", Secar, "manutencao", "forca"];
    public const string Secar = "secar";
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

/// <summary>Nova versão da prescrição, já validada pela Application.</summary>
public sealed record EdicaoMesociclo(
    string Fase, int SemanasTotal, DateOnly DataInicio, string? Briefing, string? Metas,
    IReadOnlyList<Semana> Semanas, IReadOnlyList<Sessao> Sessoes);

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

    /// <summary>
    /// RN-028: última semana cuja prescrição está travada (já iniciada). 0 = nada travado.
    /// Só o mesociclo ativo trava semanas; rascunho/publicado ainda não foram executados.
    /// </summary>
    public int UltimaSemanaTravada(DateOnly hoje)
    {
        if (Status != StatusMesociclo.Ativo || hoje < DataInicio) return 0;
        return SemanaEm(hoje) ?? SemanasTotal;
    }

    /// <summary>
    /// RN-028: aplica a edição preservando a prescrição das semanas já iniciadas e gera nova versão.
    /// Dados do exercício (faixa, descanso, limite, observação) valem a partir da próxima sessão
    /// (RN-039E; decisão do desenvolvedor em 15/12/2026). Sessões e exercícios são casados por id
    /// para manter as referências da execução.
    /// </summary>
    public void Editar(EdicaoMesociclo e, DateOnly hoje)
    {
        if (Status == StatusMesociclo.Encerrado) throw new ArgumentException("Mesociclo encerrado não pode ser editado.");
        var travada = UltimaSemanaTravada(hoje);
        if (travada > 0)
        {
            if (e.DataInicio != DataInicio) throw new ArgumentException("A data de início não pode mudar depois que o mesociclo começou.");
            if (e.SemanasTotal < travada) throw new ArgumentException($"O mesociclo já está na semana {travada}: não pode ter menos semanas.");
        }

        Fase = e.Fase;
        SemanasTotal = e.SemanasTotal;
        DataInicio = e.DataInicio;
        Briefing = e.Briefing;
        Metas = e.Metas;
        MesclarSemanas(e.Semanas, travada);
        MesclarSessoes(e.Sessoes, travada);

        Versao++;
        AtualizadoEm = DateTimeOffset.UtcNow;
    }

    private void MesclarSemanas(IReadOnlyList<Semana> novas, int travada)
    {
        Semanas.RemoveAll(s => s.Numero > SemanasTotal);
        foreach (var nova in novas)
        {
            var atual = Semanas.Find(s => s.Numero == nova.Numero);
            if (atual is null) Semanas.Add(nova);
            else if (nova.Numero > travada) atual.Redefinir(nova.Tipo, nova.Observacao);
        }
    }

    private void MesclarSessoes(IReadOnlyList<Sessao> novas, int travada)
    {
        var ids = novas.Select(s => s.Id).ToHashSet();
        foreach (var removida in Sessoes.Where(s => !ids.Contains(s.Id)))
            if (removida.Exercicios.Any(x => x.TemSerieAte(travada)))
                throw new ArgumentException($"A sessão {removida.Nome} já tem semana iniciada e não pode ser removida.");
        Sessoes.RemoveAll(s => !ids.Contains(s.Id));

        foreach (var nova in novas)
        {
            var atual = Sessoes.Find(s => s.Id == nova.Id);
            if (atual is null)
            {
                foreach (var ex in nova.Exercicios) ex.Series.RemoveAll(s => s.SemanaNumero <= travada);
                Sessoes.Add(nova);
            }
            else
            {
                atual.Mesclar(nova, travada);
            }
        }
    }

    public const decimal CargaMaxKg = 9999.99m;

    /// <summary>
    /// RN-028B: a progressão aprovada (T09) troca só as cargas das séries informadas da semana.
    /// Em semana já iniciada, só exercícios ainda não executados nela. Gera nova versão.
    /// </summary>
    public void AjustarCargas(int semana, IReadOnlyDictionary<Guid, decimal?> cargas, IReadOnlySet<Guid> exerciciosExecutados, DateOnly hoje)
    {
        if (Status == StatusMesociclo.Encerrado) throw new ArgumentException("Mesociclo encerrado não pode ser alterado.");
        if (cargas.Count == 0) return;
        var travada = semana <= UltimaSemanaTravada(hoje);
        var encontradas = 0;
        foreach (var ex in Sessoes.SelectMany(s => s.Exercicios))
        {
            var series = ex.Series.Where(x => x.SemanaNumero == semana && cargas.ContainsKey(x.Id)).ToList();
            if (series.Count == 0) continue;
            if (travada && exerciciosExecutados.Contains(ex.Id))
                throw new ArgumentException("Este exercício já foi feito nesta semana: a carga não muda mais.");
            foreach (var serie in series)
            {
                var carga = cargas[serie.Id];
                if (carga is < 0 or > CargaMaxKg) throw new ArgumentException("Carga fora do limite.");
                serie.CargaKg = carga;
                serie.IntensidadeTipo = carga is null ? TiposIntensidade.Livre : TiposIntensidade.Carga;
                serie.AtualizadoEm = DateTimeOffset.UtcNow;
                encontradas++;
            }
            ex.AtualizadoEm = DateTimeOffset.UtcNow;
        }
        if (encontradas != cargas.Count) throw new ArgumentException("Série não encontrada nesta semana do mesociclo.");
        Versao++;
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

    public void Redefinir(string tipo, string? observacao)
    {
        if (Tipo == tipo && Observacao == observacao) return;
        Tipo = tipo;
        Observacao = observacao;
        AtualizadoEm = DateTimeOffset.UtcNow;
    }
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

    /// <summary>RN-028: atualiza a sessão; séries das semanas até <paramref name="travada"/> ficam como estão.</summary>
    internal void Mesclar(Sessao nova, int travada)
    {
        Nome = nova.Nome;
        Ordem = nova.Ordem;
        DiaSemanaSugerido = nova.DiaSemanaSugerido;
        Observacao = nova.Observacao;
        AtualizadoEm = DateTimeOffset.UtcNow;

        var ids = nova.Exercicios.Select(e => e.Id).ToHashSet();
        if (Exercicios.Any(e => !ids.Contains(e.Id) && e.TemSerieAte(travada)))
            throw new ArgumentException($"Sessão {Nome}: um exercício com semana já iniciada não pode ser removido.");
        Exercicios.RemoveAll(e => !ids.Contains(e.Id));

        foreach (var ne in nova.Exercicios)
        {
            var atual = Exercicios.Find(e => e.Id == ne.Id);
            if (atual is null)
            {
                ne.Series.RemoveAll(s => s.SemanaNumero <= travada);
                Exercicios.Add(ne);
            }
            else
            {
                atual.Mesclar(ne, travada);
            }
        }
    }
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

    public bool TemSerieAte(int semana) => Series.Any(s => s.SemanaNumero <= semana);

    /// <summary>RN-028: troca só as séries das semanas futuras; o exercício do catálogo não muda.</summary>
    internal void Mesclar(ExercicioPrescrito novo, int travada)
    {
        if (novo.ExercicioId != ExercicioId && TemSerieAte(travada))
            throw new ArgumentException("Um exercício com semana já iniciada não pode ser trocado; adicione outro.");
        ExercicioId = novo.ExercicioId;
        Ordem = novo.Ordem;
        GrupoSuperset = novo.GrupoSuperset;
        RepsMin = novo.RepsMin;
        RepsMax = novo.RepsMax;
        TempoMinSeg = novo.TempoMinSeg;
        TempoMaxSeg = novo.TempoMaxSeg;
        DescansoSeg = novo.DescansoSeg;
        LimiteEsforco = novo.LimiteEsforco;
        Cadencia = novo.Cadencia;
        Observacao = novo.Observacao;
        SubstitutoId = novo.SubstitutoId;
        AtualizadoEm = DateTimeOffset.UtcNow;

        Series.RemoveAll(s => s.SemanaNumero > travada);
        Series.AddRange(novo.Series.Where(s => s.SemanaNumero > travada));
    }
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
