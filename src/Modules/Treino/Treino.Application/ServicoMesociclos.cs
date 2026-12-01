using System.Text.Json;
using Academia.Application;
using Academia.Domain;
using Avaliacao.Application;
using Catalogo.Application;
using Treino.Domain;

namespace Treino.Application;

public interface IRepositorioMesociclos
{
    Task<Mesociclo?> ObterAsync(Guid clienteId, Guid id, CancellationToken ct);
    Task<Mesociclo?> AtivoAsync(Guid clienteId, CancellationToken ct);
    Task<List<Mesociclo>> ListarAsync(Guid clienteId, CancellationToken ct);
    Task<bool> NumeroExisteAsync(Guid clienteId, int numero, CancellationToken ct);
    void Adicionar(Mesociclo m);
    Task SalvarAsync(CancellationToken ct);
    Task EmTransacaoAsync(Func<Task> acao, CancellationToken ct);
}

public class ServicoMesociclos(
    IRepositorioMesociclos repo,
    IConsultaCatalogo catalogo,
    IConsultaAcademia academia,
    IConsultaRestricoes restricoes,
    TimeProvider relogio)
{
    public async Task<MesocicloCriadoDto> CriarAsync(Guid clienteId, NovoMesociclo n, CancellationToken ct)
    {
        var avisos = new List<string>();

        // RN-020
        if (n.SemanasTotal is < Mesociclo.SemanasMin or > Mesociclo.SemanasMax)
            throw new ErroValidacao($"O mesociclo deve ter de {Mesociclo.SemanasMin} a {Mesociclo.SemanasMax} semanas.");
        var fase = (n.Fase ?? "").Trim().ToLowerInvariant();
        if (!Fases.Padrao.Contains(fase))
            throw new ErroValidacao($"Fase inválida: '{n.Fase}'. Use: {string.Join(", ", Fases.Padrao)}.");
        if (n.Numero < 1) throw new ErroValidacao("Número do mesociclo inválido.");
        if (await repo.NumeroExisteAsync(clienteId, n.Numero, ct))
            throw new ErroValidacao($"Já existe o mesociclo {n.Numero}.");

        // RN-022: uma definição por semana
        var semanas = n.Semanas ?? [];
        if (semanas.Any(s => s.Numero < 1 || s.Numero > n.SemanasTotal) || semanas.Select(s => s.Numero).Distinct().Count() != semanas.Count)
            throw new ErroValidacao("Semanas fora do intervalo ou repetidas.");
        if (semanas.Any(s => s.Tipo is not (TiposSemana.Normal or TiposSemana.Deload)))
            throw new ErroValidacao("Tipo de semana deve ser 'normal' ou 'deload'.");

        if (n.Sessoes is not { Count: > 0 }) throw new ErroValidacao("O mesociclo precisa de pelo menos uma sessão.");

        var ids = n.Sessoes.SelectMany(s => s.Exercicios ?? []).SelectMany(e => new[] { e.ExercicioId, e.SubstitutoId ?? Guid.Empty })
            .Where(id => id != Guid.Empty);
        var exercicios = await catalogo.ObterAsync(ids, ct);
        var evitados = await academia.ExerciciosEvitadosAsync(clienteId, ct);
        var degraus = await academia.DegrausAsync(clienteId, ct);

        var m = new Mesociclo
        {
            ClienteId = clienteId,
            AutorId = clienteId, // F1: o próprio usuário é o autor (RN-027)
            Origem = n.Origem is "manual" or "modelo" or "ia" ? n.Origem : "manual",
            Numero = n.Numero,
            Fase = fase,
            SemanasTotal = n.SemanasTotal,
            DataInicio = n.DataInicio,
            Briefing = n.Briefing?.Trim(),
            Metas = n.Metas is { ValueKind: JsonValueKind.Object } metas ? metas.GetRawText() : null,
        };

        for (var i = 1; i <= n.SemanasTotal; i++)
        {
            var def = semanas.FirstOrDefault(s => s.Numero == i);
            m.Semanas.Add(new Semana { MesocicloId = m.Id, Numero = i, Tipo = def?.Tipo ?? TiposSemana.Normal, Observacao = def?.Observacao?.Trim() });
        }

        var ordemSessao = 0;
        foreach (var ns in n.Sessoes)
        {
            if (string.IsNullOrWhiteSpace(ns.Nome)) throw new ErroValidacao("Toda sessão precisa de nome.");
            if (ns.DiaSemanaSugerido is < 1 or > 7) throw new ErroValidacao($"Dia da semana inválido na sessão {ns.Nome}.");
            var sessao = new Sessao { MesocicloId = m.Id, Nome = ns.Nome.Trim(), Ordem = ++ordemSessao, DiaSemanaSugerido = ns.DiaSemanaSugerido, Observacao = ns.Observacao?.Trim() };

            var ordemEx = 0;
            foreach (var ne in ns.Exercicios ?? [])
            {
                if (!exercicios.TryGetValue(ne.ExercicioId, out var ex))
                    throw new ErroValidacao($"Exercício {ne.ExercicioId} não existe no catálogo.");
                // RN-014: exercício evitado não pode ser prescrito
                if (evitados.Contains(ex.Id))
                    throw new ErroValidacao($"\"{ex.Nome}\" está na sua lista de exercícios evitados.");
                if (ne.SubstitutoId is { } sub && !exercicios.ContainsKey(sub))
                    throw new ErroValidacao($"Substituto de \"{ex.Nome}\" não existe no catálogo.");

                var limite = ne.LimiteEsforco ?? LimitesEsforco.PodeNoTalo;
                if (!LimitesEsforco.Todos.Contains(limite)) throw new ErroValidacao($"Limite de esforço inválido em \"{ex.Nome}\".");
                ValidarFaixa(ex, ne);

                var prescrito = new ExercicioPrescrito
                {
                    SessaoId = sessao.Id,
                    ExercicioId = ex.Id,
                    Ordem = ++ordemEx,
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
                    if (grupo.Key < 1 || grupo.Key > n.SemanasTotal)
                        throw new ErroValidacao($"\"{ex.Nome}\" tem série na semana {grupo.Key}, fora do mesociclo.");
                    var numeros = grupo.Select(s => s.Numero).Order().ToList();
                    if (!numeros.SequenceEqual(Enumerable.Range(1, numeros.Count)))
                        throw new ErroValidacao($"\"{ex.Nome}\", semana {grupo.Key}: séries devem ser numeradas de 1 a {numeros.Count}.");

                    foreach (var s in grupo.OrderBy(s => s.Numero))
                    {
                        var tipo = s.Tipo ?? TiposSerie.Trabalho;
                        if (!TiposSerie.Todos.Contains(tipo)) throw new ErroValidacao($"Tipo de série inválido em \"{ex.Nome}\".");
                        var carga = AjustarCarga(ex, s.CargaKg, degraus, grupo.Key, s.Numero, avisos);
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
                sessao.Exercicios.Add(prescrito);
            }
            m.Sessoes.Add(sessao);
        }

        ValidarSupersets(m);

        repo.Adicionar(m);
        await repo.SalvarAsync(ct);
        return new MesocicloCriadoDto(Resumo(m), avisos);
    }

    /// <summary>RN-021: só um mesociclo ativo por usuário; ativar encerra o anterior.</summary>
    public async Task<MesocicloResumoDto?> AtivarAsync(Guid clienteId, Guid id, CancellationToken ct)
    {
        var m = await repo.ObterAsync(clienteId, id, ct);
        if (m is null) return null;
        if (m.Status == StatusMesociclo.Ativo) return Resumo(m);

        await repo.EmTransacaoAsync(async () =>
        {
            var atual = await repo.AtivoAsync(clienteId, ct);
            if (atual is not null)
            {
                atual.Encerrar();
                await repo.SalvarAsync(ct); // encerra antes de ativar: o índice único parcial não aceita dois ativos
            }
            m.Ativar();
            await repo.SalvarAsync(ct);
        }, ct);
        return Resumo(m);
    }

    public async Task<IReadOnlyList<MesocicloResumoDto>> ListarAsync(Guid clienteId, CancellationToken ct) =>
        (await repo.ListarAsync(clienteId, ct)).Select(Resumo).ToList();

    public async Task<MesocicloDto?> ObterAsync(Guid clienteId, Guid id, CancellationToken ct) =>
        await repo.ObterAsync(clienteId, id, ct) is { } m ? await DetalharAsync(m, ct) : null;

    public async Task<MesocicloDto?> AtivoAsync(Guid clienteId, CancellationToken ct) =>
        await repo.AtivoAsync(clienteId, ct) is { } m ? await DetalharAsync(m, ct) : null;

    // ---------------------------------------------------------------------------------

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
    private static decimal? AjustarCarga(ExercicioDto ex, decimal? carga, IReadOnlyDictionary<string, Degraus> degraus,
        int semana, int serie, List<string> avisos)
    {
        if (carga is null) return null;
        if (ex.TipoMedida != "carga_reps" || TiposEquipamento.SemCarga(ex.TipoEquipamento))
        {
            avisos.Add($"{ex.Nome}: exercício sem carga, valor {carga} kg ignorado (semana {semana}, série {serie}).");
            return null;
        }
        if (carga < 0) throw new ErroValidacao($"\"{ex.Nome}\": carga negativa.");
        if (!degraus.TryGetValue(ex.TipoEquipamento, out var d)) return carga;

        var valida = d.Arredondar(carga.Value);
        if (valida != carga)
            avisos.Add($"{ex.Nome}: {carga} kg não existe no equipamento, ajustado para {valida} kg (semana {semana}, série {serie}).");
        return valida;
    }

    /// <summary>RN-025: superset precisa de pelo menos dois exercícios seguidos na mesma sessão.</summary>
    private static void ValidarSupersets(Mesociclo m)
    {
        foreach (var s in m.Sessoes)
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

    private async Task<MesocicloDto> DetalharAsync(Mesociclo m, CancellationToken ct)
    {
        var ids = m.Sessoes.SelectMany(s => s.Exercicios).Select(e => e.ExercicioId);
        var exercicios = await catalogo.ObterAsync(ids, ct);
        var ativas = await restricoes.AtivasAsync(m.ClienteId, ct);

        // RN-030: restrição ativa aparece como alerta nos exercícios do grupo afetado
        IReadOnlyList<string> Alertas(ExercicioDto? ex) => ex is null ? [] : ativas
            .Where(r => r.GrupoMuscularId is { } g && ex.Principais.Concat(ex.Secundarios).Any(x => x.Id == g))
            .Select(r => r.Orientacao is { Length: > 0 } o ? $"{r.Descricao} — {o}" : r.Descricao)
            .ToList();

        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);
        return new MesocicloDto(m.Id, m.Numero, m.Fase, m.SemanasTotal, m.DataInicio, m.SemanaEm(hoje), m.Briefing,
            m.Metas is null ? null : JsonDocument.Parse(m.Metas).RootElement.Clone(),
            m.EscalaEsforco, m.Status, m.Versao,
            m.Semanas.OrderBy(s => s.Numero).Select(s => new SemanaDto(s.Numero, s.Tipo, s.Observacao)).ToList(),
            m.Sessoes.OrderBy(s => s.Ordem).Select(s => new SessaoDto(s.Id, s.Nome, s.Ordem, s.DiaSemanaSugerido, s.Observacao,
                s.Exercicios.OrderBy(e => e.Ordem).Select(e =>
                {
                    exercicios.TryGetValue(e.ExercicioId, out var ex);
                    return new ExercicioPrescritoDto(e.Id, e.ExercicioId, ex?.Nome ?? "(exercício removido)", ex?.TipoEquipamento ?? "outro",
                        ex?.TipoMedida ?? "carga_reps", e.Ordem, e.GrupoSuperset, e.RepsMin, e.RepsMax, e.TempoMinSeg, e.TempoMaxSeg,
                        e.DescansoSeg, e.LimiteEsforco, e.Observacao, ex?.DicasTecnicas, e.SubstitutoId, Alertas(ex),
                        e.Series.OrderBy(x => x.SemanaNumero).ThenBy(x => x.NumeroSerie)
                            .Select(x => new SeriePrescritaDto(x.Id, x.SemanaNumero, x.NumeroSerie, x.TipoSerie, x.IntensidadeTipo, x.CargaKg)).ToList());
                }).ToList())).ToList());
    }

    private static MesocicloResumoDto Resumo(Mesociclo m) =>
        new(m.Id, m.Numero, m.Fase, m.SemanasTotal, m.DataInicio, m.Status, m.Versao);
}
