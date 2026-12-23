using Academia.Domain;
using Catalogo.Application;
using Treino.Domain;

namespace Treino.Application;

/// <summary>
/// Valida e monta semanas, sessões, exercícios e séries a partir da entrada (criação, edição,
/// importação). Ids informados são preservados para a edição manter as referências da execução.
/// </summary>
internal sealed class MontadorPrescricao(
    IReadOnlyDictionary<Guid, ExercicioDto> exercicios,
    IReadOnlySet<Guid> evitados,
    IReadOnlyDictionary<string, Degraus> degraus,
    int semanasTotal,
    IReadOnlyDictionary<Guid, Guid>? jaPrescritos = null)
{
    public List<string> Avisos { get; } = [];

    public static void ValidarCabecalho(string? faseInformada, int semanasTotal, out string fase)
    {
        // RN-020
        if (semanasTotal is < Mesociclo.SemanasMin or > Mesociclo.SemanasMax)
            throw new ErroValidacao($"O mesociclo deve ter de {Mesociclo.SemanasMin} a {Mesociclo.SemanasMax} semanas.");
        fase = (faseInformada ?? "").Trim().ToLowerInvariant();
        if (!Fases.Padrao.Contains(fase))
            throw new ErroValidacao($"Fase inválida: '{faseInformada}'. Use: {string.Join(", ", Fases.Padrao)}.");
    }

    // Limites de volume: bem acima de um treino real, para um pedido não encher o banco nem a memória.
    public const int SessoesMax = 14;
    public const int ExerciciosPorSessaoMax = 30;
    public const int SeriesPorSemanaMax = 20;
    public const int BriefingMax = 5000;
    public const int MetasMax = 10_000;
    public const int ObservacaoMax = 500;

    /// <summary>Roda antes de qualquer consulta ou montagem.</summary>
    public static void ValidarTamanho(IReadOnlyCollection<NovaSessao>? sessoes, string? briefing, string? metas)
    {
        if (briefing?.Length > BriefingMax) throw new ErroValidacao($"Briefing muito longo (máx. {BriefingMax}).");
        if (metas?.Length > MetasMax) throw new ErroValidacao("Metas muito longas.");
        if (sessoes is null) return;
        if (sessoes.Count > SessoesMax) throw new ErroValidacao($"O mesociclo pode ter no máximo {SessoesMax} sessões.");
        if (sessoes.Any(s => s.Observacao?.Length > ObservacaoMax)) throw new ErroValidacao($"Observação da sessão muito longa (máx. {ObservacaoMax}).");
        if (sessoes.Any(s => s.Exercicios?.Count > ExerciciosPorSessaoMax))
            throw new ErroValidacao($"Cada sessão pode ter no máximo {ExerciciosPorSessaoMax} exercícios.");
        if (sessoes.SelectMany(s => s.Exercicios ?? []).Any(e => e.Series?.Count > SeriesPorSemanaMax * Mesociclo.SemanasMax || e.GrupoSuperset?.Length > 10))
            throw new ErroValidacao("Exercício com séries demais ou superset inválido.");
    }

    public static IEnumerable<Guid> IdsReferenciados(IEnumerable<NovaSessao> sessoes) =>
        sessoes.SelectMany(s => s.Exercicios ?? []).SelectMany(e => new[] { e.ExercicioId, e.SubstitutoId ?? Guid.Empty })
            .Where(id => id != Guid.Empty);

    /// <summary>RN-022: uma definição por semana; as não informadas viram normais.</summary>
    public List<Semana> MontarSemanas(Guid mesocicloId, IReadOnlyList<NovaSemana>? definicoes)
    {
        var semanas = definicoes ?? [];
        if (semanas.Any(s => s.Numero < 1 || s.Numero > semanasTotal) || semanas.Select(s => s.Numero).Distinct().Count() != semanas.Count)
            throw new ErroValidacao("Semanas fora do intervalo ou repetidas.");
        if (semanas.Any(s => s.Tipo is not (TiposSemana.Normal or TiposSemana.Deload)))
            throw new ErroValidacao("Tipo de semana deve ser 'normal' ou 'deload'.");

        if (semanas.Any(s => s.Observacao?.Length > ObservacaoMax)) throw new ErroValidacao($"Observação da semana muito longa (máx. {ObservacaoMax}).");

        var resultado = new List<Semana>(semanasTotal);
        for (var i = 1; i <= semanasTotal; i++)
        {
            var def = semanas.FirstOrDefault(s => s.Numero == i);
            resultado.Add(new Semana { MesocicloId = mesocicloId, Numero = i, Tipo = def?.Tipo ?? TiposSemana.Normal, Observacao = def?.Observacao?.Trim() });
        }
        return resultado;
    }

    public List<Sessao> MontarSessoes(Guid mesocicloId, IReadOnlyList<NovaSessao>? entrada)
    {
        if (entrada is not { Count: > 0 }) throw new ErroValidacao("O mesociclo precisa de pelo menos uma sessão.");
        GarantirIdsUnicos(entrada.Select(s => s.Id), "sessão");
        GarantirIdsUnicos(entrada.SelectMany(s => s.Exercicios ?? []).Select(e => e.Id), "exercício");

        var sessoes = new List<Sessao>(entrada.Count);
        var ordem = 0;
        foreach (var ns in entrada)
        {
            if (string.IsNullOrWhiteSpace(ns.Nome)) throw new ErroValidacao("Toda sessão precisa de nome.");
            if (ns.Nome.Length > 60) throw new ErroValidacao("Nome da sessão muito longo (máx. 60).");
            if (ns.DiaSemanaSugerido is < 1 or > 7) throw new ErroValidacao($"Dia da semana inválido na sessão {ns.Nome}.");

            var sessao = new Sessao
            {
                Id = ns.Id ?? Guid.CreateVersion7(),
                MesocicloId = mesocicloId,
                Nome = ns.Nome.Trim(),
                Ordem = ++ordem,
                DiaSemanaSugerido = ns.DiaSemanaSugerido,
                Observacao = ns.Observacao?.Trim(),
            };
            var ordemEx = 0;
            foreach (var ne in ns.Exercicios ?? []) sessao.Exercicios.Add(MontarExercicio(sessao.Id, ne, ++ordemEx));
            ValidarSupersets(sessao);
            sessoes.Add(sessao);
        }
        return sessoes;
    }

    private ExercicioPrescrito MontarExercicio(Guid sessaoId, NovoExercicioPrescrito ne, int ordem)
    {
        if (!exercicios.TryGetValue(ne.ExercicioId, out var ex))
            throw new ErroValidacao($"Exercício {ne.ExercicioId} não existe no catálogo.");
        // RN-014: exercício evitado não pode ser prescrito
        if (evitados.Contains(ex.Id))
        {
            var jaEstava = ne.Id is { } id && jaPrescritos?.GetValueOrDefault(id) == ex.Id;
            if (!jaEstava) throw new ErroValidacao($"\"{ex.Nome}\" está na sua lista de exercícios evitados.");
            Avisos.Add($"{ex.Nome}: está na sua lista de exercícios evitados, mas já fazia parte deste mesociclo.");
        }
        if (ne.SubstitutoId is { } sub && !exercicios.ContainsKey(sub))
            throw new ErroValidacao($"Substituto de \"{ex.Nome}\" não existe no catálogo.");

        var limite = ne.LimiteEsforco ?? LimitesEsforco.PodeNoTalo;
        if (!LimitesEsforco.Todos.Contains(limite)) throw new ErroValidacao($"Limite de esforço inválido em \"{ex.Nome}\".");
        if (ne.DescansoSeg is < 0 or > 1800) throw new ErroValidacao($"Descanso inválido em \"{ex.Nome}\".");
        if (ne.Observacao?.Length > 500) throw new ErroValidacao($"Observação de \"{ex.Nome}\" muito longa (máx. 500).");
        ValidarFaixa(ex, ne);

        var prescrito = new ExercicioPrescrito
        {
            Id = ne.Id ?? Guid.CreateVersion7(),
            SessaoId = sessaoId,
            ExercicioId = ex.Id,
            Ordem = ordem,
            GrupoSuperset = string.IsNullOrWhiteSpace(ne.GrupoSuperset) ? null : ne.GrupoSuperset.Trim().ToUpperInvariant(),
            RepsMin = ne.RepsMin,
            RepsMax = ne.RepsMax,
            TempoMinSeg = ne.TempoMinSeg,
            TempoMaxSeg = ne.TempoMaxSeg,
            DescansoSeg = ne.DescansoSeg,
            LimiteEsforco = limite,
            Observacao = ne.Observacao?.Trim(),
            SubstitutoId = ne.SubstitutoId,
        };

        foreach (var grupo in (ne.Series ?? []).GroupBy(s => s.Semana))
        {
            if (grupo.Key < 1 || grupo.Key > semanasTotal)
                throw new ErroValidacao($"\"{ex.Nome}\" tem série na semana {grupo.Key}, fora do mesociclo.");
            if (grupo.Count() > SeriesPorSemanaMax) throw new ErroValidacao($"\"{ex.Nome}\": no máximo {SeriesPorSemanaMax} séries por semana.");
            var numeros = grupo.Select(s => s.Numero).Order().ToList();
            if (!numeros.SequenceEqual(Enumerable.Range(1, numeros.Count)))
                throw new ErroValidacao($"\"{ex.Nome}\", semana {grupo.Key}: séries devem ser numeradas de 1 a {numeros.Count}.");

            foreach (var s in grupo.OrderBy(s => s.Numero))
            {
                var tipo = s.Tipo ?? TiposSerie.Trabalho;
                if (!TiposSerie.Todos.Contains(tipo)) throw new ErroValidacao($"Tipo de série inválido em \"{ex.Nome}\".");
                var carga = AjustarCarga(ex, s.CargaKg, grupo.Key, s.Numero);
                prescrito.Series.Add(new SeriePrescrita
                {
                    ExercicioPrescritoId = prescrito.Id,
                    SemanaNumero = grupo.Key,
                    NumeroSerie = s.Numero,
                    TipoSerie = tipo,
                    IntensidadeTipo = carga is null ? TiposIntensidade.Livre : TiposIntensidade.Carga,
                    CargaKg = carga,
                });
            }
        }
        return prescrito;
    }

    private static void GarantirIdsUnicos(IEnumerable<Guid?> ids, string oque)
    {
        var informados = ids.OfType<Guid>().ToList();
        if (informados.Count != informados.Distinct().Count()) throw new ErroValidacao($"Id de {oque} repetido.");
    }

    private static void ValidarFaixa(ExercicioDto ex, NovoExercicioPrescrito ne)
    {
        if (ex.TipoMedida == "tempo")
        {
            // RN-013: exercício de tempo progride por tempo
            if (ne.TempoMinSeg is not > 0 || (ne.TempoMaxSeg is { } tmax && tmax < ne.TempoMinSeg))
                throw new ErroValidacao($"\"{ex.Nome}\" é por tempo: informe a faixa em segundos.");
        }
        else if (ne.RepsMin is not > 0 || (ne.RepsMax is { } rmax && rmax < ne.RepsMin))
        {
            throw new ErroValidacao($"\"{ex.Nome}\": faixa de repetições inválida.");
        }
    }

    /// <summary>RN-011 / RN-013: carga só em exercícios com carga, sempre num degrau válido do equipamento.</summary>
    private decimal? AjustarCarga(ExercicioDto ex, decimal? carga, int semana, int serie)
    {
        if (carga is null) return null;
        if (ex.TipoMedida != "carga_reps" || TiposEquipamento.SemCarga(ex.TipoEquipamento))
        {
            Avisos.Add($"{ex.Nome}: exercício sem carga, valor {carga} kg ignorado (semana {semana}, série {serie}).");
            return null;
        }
        if (carga < 0) throw new ErroValidacao($"\"{ex.Nome}\": carga negativa.");
        if (carga > 9999.99m) throw new ErroValidacao($"\"{ex.Nome}\": carga muito alta.");
        if (!degraus.TryGetValue(ex.TipoEquipamento, out var d)) return carga;

        var valida = d.Arredondar(carga.Value);
        if (valida != carga)
            Avisos.Add($"{ex.Nome}: {carga} kg não existe no equipamento, ajustado para {valida} kg (semana {semana}, série {serie}).");
        return valida;
    }

    /// <summary>RN-025: superset precisa de pelo menos dois exercícios seguidos na mesma sessão.</summary>
    private static void ValidarSupersets(Sessao s)
    {
        foreach (var grupo in s.Exercicios.Where(e => e.GrupoSuperset != null).GroupBy(e => e.GrupoSuperset))
        {
            var ordens = grupo.Select(e => e.Ordem).Order().ToList();
            if (ordens.Count < 2)
                throw new ErroValidacao($"Sessão {s.Nome}: o superset {grupo.Key} precisa de pelo menos dois exercícios.");
            if (ordens[^1] - ordens[0] != ordens.Count - 1)
                throw new ErroValidacao($"Sessão {s.Nome}: os exercícios do superset {grupo.Key} devem ficar em sequência.");
        }
    }
}
