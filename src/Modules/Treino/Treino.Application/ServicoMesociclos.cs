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
    void Remover(Mesociclo m);
    Task<bool> TemExecucaoAsync(Guid mesocicloId, CancellationToken ct);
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
        MontadorPrescricao.ValidarCabecalho(n.Fase, n.SemanasTotal, out var fase);
        MontadorPrescricao.ValidarTamanho(n.Sessoes, n.Briefing, MetasJson(n.Metas));
        if (n.Numero < 1) throw new ErroValidacao("Número do mesociclo inválido.");
        if (await repo.NumeroExisteAsync(clienteId, n.Numero, ct))
            throw new ErroValidacao($"Já existe o mesociclo {n.Numero}.");
        // Criação sempre gera ids novos: ids da entrada só valem para editar o próprio mesociclo.
        var sessoes = (n.Sessoes ?? []).Select(s => s with { Id = null, Exercicios = (s.Exercicios ?? []).Select(e => e with { Id = null }).ToList() }).ToList();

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
            Metas = MetasJson(n.Metas),
        };

        var montador = await MontadorAsync(clienteId, sessoes, n.SemanasTotal, ct);
        m.Semanas.AddRange(montador.MontarSemanas(m.Id, n.Semanas));
        m.Sessoes.AddRange(montador.MontarSessoes(m.Id, sessoes));

        repo.Adicionar(m);
        await repo.SalvarAsync(ct);
        return new MesocicloCriadoDto(Resumo(m), montador.Avisos);
    }

    /// <summary>T08 / RN-028: edita a prescrição; semanas já iniciadas do mesociclo ativo ficam intactas.</summary>
    public async Task<MesocicloCriadoDto?> EditarAsync(Guid clienteId, Guid id, EdicaoMesocicloDto e, CancellationToken ct)
    {
        var m = await repo.ObterAsync(clienteId, id, ct);
        if (m is null) return null;
        if (e.Versao is { } versao && versao != m.Versao)
            throw new ErroValidacao("O mesociclo mudou depois que você abriu o editor. Abra de novo para não perder as mudanças.");
        MontadorPrescricao.ValidarCabecalho(e.Fase, e.SemanasTotal, out var fase);
        MontadorPrescricao.ValidarTamanho(e.Sessoes, e.Briefing, MetasJson(e.Metas));

        // Ids de sessões/exercícios que não são deste mesociclo viram novos (nunca "sequestram" outro registro).
        var sessoesIds = m.Sessoes.Select(s => s.Id).ToHashSet();
        var exerciciosIds = m.Sessoes.SelectMany(s => s.Exercicios).Select(x => x.Id).ToHashSet();
        // RN-028A: séries de semanas travadas são ignoradas já aqui (nem geram avisos de arredondamento).
        var travada = m.UltimaSemanaTravada(Hoje());
        var sessoes = (e.Sessoes ?? []).Select(s => s with
        {
            Id = s.Id is { } sid && sessoesIds.Contains(sid) ? sid : null,
            Exercicios = (s.Exercicios ?? []).Select(x => x with
            {
                Id = x.Id is { } xid && exerciciosIds.Contains(xid) ? xid : null,
                Series = (x.Series ?? []).Where(sr => sr.Semana > travada).ToList(),
            }).ToList(),
        }).ToList();

        // RN-014: evitado depois de prescrito não impede editar o resto do mesociclo (só não pode entrar de novo).
        var jaPrescritos = m.Sessoes.SelectMany(s => s.Exercicios).ToDictionary(x => x.Id, x => x.ExercicioId);
        var montador = await MontadorAsync(clienteId, sessoes, e.SemanasTotal, ct, jaPrescritos);
        var edicao = new EdicaoMesociclo(fase, e.SemanasTotal, e.DataInicio, e.Briefing?.Trim(), MetasJson(e.Metas),
            montador.MontarSemanas(m.Id, e.Semanas), montador.MontarSessoes(m.Id, sessoes));

        m.Editar(edicao, Hoje());
        await repo.SalvarAsync(ct);
        return new MesocicloCriadoDto(Resumo(m), montador.Avisos);
    }

    private async Task<MontadorPrescricao> MontadorAsync(Guid clienteId, IReadOnlyList<NovaSessao> sessoes, int semanasTotal, CancellationToken ct,
        IReadOnlyDictionary<Guid, Guid>? jaPrescritos = null)
    {
        var exercicios = await catalogo.ObterAsync(MontadorPrescricao.IdsReferenciados(sessoes), ct);
        var evitados = await academia.ExerciciosEvitadosAsync(clienteId, ct);
        var degraus = await academia.DegrausAsync(clienteId, ct);
        return new MontadorPrescricao(exercicios, evitados, degraus, semanasTotal, jaPrescritos);
    }

    private static string? MetasJson(JsonElement? metas) =>
        metas is { ValueKind: JsonValueKind.Object } m ? m.GetRawText() : null;

    private DateOnly Hoje() => DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);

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

    /// <summary>RN-070A: só rascunho sem treino registrado pode ser apagado. False se não existe ou é de outro usuário.</summary>
    public async Task<bool> DescartarRascunhoAsync(Guid clienteId, Guid id, CancellationToken ct)
    {
        var m = await repo.ObterAsync(clienteId, id, ct);
        if (m is null) return false;
        if (m.Status != StatusMesociclo.Rascunho) throw new ErroValidacao("Só dá para descartar um rascunho.");
        if (await repo.TemExecucaoAsync(id, ct)) throw new ErroValidacao("Este rascunho já tem treino registrado e não pode ser descartado.");
        repo.Remover(m);
        await repo.SalvarAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<MesocicloResumoDto>> ListarAsync(Guid clienteId, CancellationToken ct) =>
        (await repo.ListarAsync(clienteId, ct)).Select(Resumo).ToList();

    public async Task<MesocicloDto?> ObterAsync(Guid clienteId, Guid id, CancellationToken ct) =>
        await repo.ObterAsync(clienteId, id, ct) is { } m ? await DetalharAsync(m, ct) : null;

    public async Task<MesocicloDto?> AtivoAsync(Guid clienteId, CancellationToken ct) =>
        await repo.AtivoAsync(clienteId, ct) is { } m ? await DetalharAsync(m, ct) : null;

    // ---------------------------------------------------------------------------------

    private async Task<MesocicloDto> DetalharAsync(Mesociclo m, CancellationToken ct)
    {
        var prescritos = m.Sessoes.SelectMany(s => s.Exercicios).ToList();
        var exercicios = await catalogo.ObterAsync(prescritos.Select(e => e.ExercicioId), ct);
        // T04 "Trocar exercício": substituto prescrito + substitutos do catálogo, sem os evitados (RN-014).
        var evitados = await academia.ExerciciosEvitadosAsync(m.ClienteId, ct);
        var idsSubstitutos = prescritos.Select(e => e.SubstitutoId).OfType<Guid>()
            .Concat(exercicios.Values.SelectMany(x => x.Substitutos));
        var substitutos = await catalogo.ObterAsync(idsSubstitutos, ct);
        var ativas = await restricoes.AtivasAsync(m.ClienteId, ct);

        // RN-030: restrição ativa aparece como alerta nos exercícios do grupo afetado
        IReadOnlyList<string> Alertas(ExercicioDto? ex) => ex is null ? [] : ativas
            .Where(r => r.GrupoMuscularId is { } g && ex.Principais.Concat(ex.Secundarios).Any(x => x.Id == g))
            .Select(r => r.Orientacao is { Length: > 0 } o ? $"{r.Descricao} — {o}" : r.Descricao)
            .ToList();

        IReadOnlyList<SubstitutoDto> Substitutos(ExercicioPrescrito e, ExercicioDto? ex) =>
            new[] { e.SubstitutoId }.OfType<Guid>().Concat(ex?.Substitutos ?? [])
                .Distinct()
                .Where(id => id != e.ExercicioId && !evitados.Contains(id))
                .Select(id => substitutos.GetValueOrDefault(id))
                .OfType<ExercicioDto>()
                .Select(x => new SubstitutoDto(x.Id, x.Nome, x.TipoEquipamento, x.TipoMedida))
                .ToList();

        return new MesocicloDto(m.Id, m.Numero, m.Fase, m.SemanasTotal, m.DataInicio, m.SemanaEm(Hoje()), m.UltimaSemanaTravada(Hoje()), m.Briefing,
            m.Metas is null ? null : JsonDocument.Parse(m.Metas).RootElement.Clone(),
            m.EscalaEsforco, m.Status, m.Versao,
            m.Semanas.OrderBy(s => s.Numero).Select(s => new SemanaDto(s.Numero, s.Tipo, s.Observacao)).ToList(),
            m.Sessoes.OrderBy(s => s.Ordem).Select(s => new SessaoDto(s.Id, s.Nome, s.Ordem, s.DiaSemanaSugerido, s.Observacao,
                s.Exercicios.OrderBy(e => e.Ordem).Select(e =>
                {
                    exercicios.TryGetValue(e.ExercicioId, out var ex);
                    return new ExercicioPrescritoDto(e.Id, e.ExercicioId, ex?.Nome ?? "(exercício removido)", ex?.TipoEquipamento ?? "outro",
                        ex?.TipoMedida ?? "carga_reps", e.Ordem, e.GrupoSuperset, e.RepsMin, e.RepsMax, e.TempoMinSeg, e.TempoMaxSeg,
                        e.DescansoSeg, e.LimiteEsforco, e.Observacao, ex?.DicasTecnicas, e.SubstitutoId, Substitutos(e, ex), Alertas(ex),
                        e.Series.OrderBy(x => x.SemanaNumero).ThenBy(x => x.NumeroSerie)
                            .Select(x => new SeriePrescritaDto(x.Id, x.SemanaNumero, x.NumeroSerie, x.TipoSerie, x.IntensidadeTipo, x.CargaKg)).ToList());
                }).ToList())).ToList());
    }

    private static MesocicloResumoDto Resumo(Mesociclo m) =>
        new(m.Id, m.Numero, m.Fase, m.SemanasTotal, m.DataInicio, m.Status, m.Versao, m.Origem);
}
