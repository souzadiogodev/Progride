using Academia.Application;
using Academia.Domain;
using Progressao.Domain;
using Treino.Application;

namespace Progressao.Application;

// ---- Contratos da API ----

public record SerieRevisaoDto(Guid SeriePrescritaId, int Numero, string Tipo, decimal? Antes, decimal? Depois);

public record ItemRevisaoDto(
    Guid Id, Guid ExercicioPrescritoId, string Exercicio, string Sessao, string Regra, string Motivo, string Status,
    IReadOnlyList<SerieRevisaoDto> Series);

/// <summary>T09. <see cref="FimDoMesociclo"/> = a semana revisada passou da última: oferecer "Gerar próximo mês".</summary>
public record RevisaoDto(Guid MesocicloId, int Numero, int SemanaOrigem, int SemanaDestino, bool FimDoMesociclo,
    int Pendentes, IReadOnlyList<ItemRevisaoDto> Itens);

/// <summary>Aviso da tela Hoje (RN-049G).</summary>
public record PendenciaDto(Guid MesocicloId, int Numero, int? SemanaDestino, int Pendentes, bool GerarProximoMes);

/// <summary>Ação na revisão: aceitar | manter | alterar (com uma carga por série).</summary>
public record AcaoDecisaoDto(string Acao, List<decimal?>? Cargas);

public record ProximoMesDto(Guid MesocicloId, int Numero, IReadOnlyList<string> Avisos);

public interface IRepositorioDecisoes
{
    Task<List<DecisaoProgressao>> DaSemanaAsync(Guid clienteId, Guid mesocicloId, int semanaDestino, CancellationToken ct);
    Task<DecisaoProgressao?> ObterAsync(Guid clienteId, Guid id, CancellationToken ct);
    void Adicionar(DecisaoProgressao d);
    void Remover(DecisaoProgressao d);
    /// <exception cref="ConflitoDecisao">Outra requisição gravou a mesma decisão ao mesmo tempo.</exception>
    Task SalvarAsync(CancellationToken ct);
}

public class ConflitoDecisao() : Exception("Decisão gravada por outra requisição.");

/// <summary>
/// Motor de progressão aplicado ao mesociclo (RN-042D a RN-049G): calcula as sugestões da próxima
/// semana a partir da execução real, grava as decisões e aplica as aprovadas na prescrição.
/// </summary>
public class ServicoProgressao(
    IRepositorioDecisoes repo,
    ITreinoParaProgressao treino,
    IConsultaAcademia academia,
    TimeProvider relogio)
{
    public static class Acoes
    {
        public const string Aceitar = "aceitar";
        public const string Manter = "manter";
        public const string Alterar = "alterar";
    }

    public async Task<PendenciaDto?> PendenteAsync(Guid clienteId, CancellationToken ct)
    {
        var m = await treino.MesocicloAsync(clienteId, null, ct);
        if (m is null) return null;
        var exec = await treino.ExecucoesAsync(clienteId, m.Id, ct);
        if (SemanaParaRevisar(m, exec) is not { } destino) return null;

        if (destino > m.SemanasTotal)
            return await treino.ProximoNumeroAsync(clienteId, ct) == m.Numero + 1
                ? new PendenciaDto(m.Id, m.Numero, null, 0, true)
                : null;

        var pendentes = (await SincronizarAsync(clienteId, m, exec, destino, ct)).Count(i => i.Decisao.Pendente);
        return pendentes > 0 ? new PendenciaDto(m.Id, m.Numero, destino, pendentes, false) : null;
    }

    /// <param name="semana">Semana de destino; sem ela, a próxima a revisar (RN-049G).</param>
    public async Task<RevisaoDto?> RevisaoAsync(Guid clienteId, Guid? mesocicloId, int? semana, CancellationToken ct)
    {
        var m = await treino.MesocicloAsync(clienteId, mesocicloId, ct);
        if (m is null) return null;
        var exec = await treino.ExecucoesAsync(clienteId, m.Id, ct);
        var destino = semana ?? SemanaParaRevisar(m, exec) ?? m.SemanaAtual ?? 1;
        if (destino < 2 || destino > m.SemanasTotal)
            return new RevisaoDto(m.Id, m.Numero, destino - 1, destino, destino > m.SemanasTotal, 0, []);

        var itens = await SincronizarAsync(clienteId, m, exec, destino, ct);
        return new RevisaoDto(m.Id, m.Numero, SemanaOrigem(m, destino), destino, false, itens.Count(i => i.Decisao.Pendente),
            itens.Select(i => ParaDto(i)).ToList());
    }

    public async Task<ItemRevisaoDto?> DecidirAsync(Guid clienteId, Guid decisaoId, AcaoDecisaoDto acao, CancellationToken ct)
    {
        var d = await repo.ObterAsync(clienteId, decisaoId, ct);
        if (d is null) return null;
        var m = await treino.MesocicloAsync(clienteId, d.MesocicloId, ct) ?? throw new ErroValidacao("Mesociclo não encontrado.");
        var (sessao, ex) = Localizar(m, d.ExercicioPrescritoId) ?? throw new ErroValidacao("O exercício não está mais no mesociclo.");

        var degraus = acao.Acao == Acoes.Alterar ? await academia.DegrausAsync(clienteId, ct) : null;
        var agora = relogio.GetUtcNow();
        var cargas = Executar(() => acao.Acao switch
        {
            Acoes.Aceitar => d.Aceitar(clienteId, agora),
            Acoes.Manter => d.Manter(clienteId, agora),
            Acoes.Alterar => d.Alterar(ArredondarInformadas(acao.Cargas, EscadaPara(ex, degraus)), clienteId, agora),
            _ => throw new ArgumentException("Ação inválida: use aceitar, manter ou alterar."),
        });

        await treino.AjustarCargasAsync(clienteId, d.MesocicloId, d.SemanaDestino, Mapa(d.SeriesDestino, cargas), ct);
        await repo.SalvarAsync(ct);
        return ParaDto(new Item(d, sessao, ex));
    }

    /// <summary>"Aceitar todas" (T09): aprova as sugestões pendentes da semana de uma vez.</summary>
    public async Task<int> AceitarTodasAsync(Guid clienteId, Guid mesocicloId, int semana, CancellationToken ct)
    {
        var pendentes = (await repo.DaSemanaAsync(clienteId, mesocicloId, semana, ct)).Where(d => d.Pendente).ToList();
        if (pendentes.Count == 0) return 0;
        var agora = relogio.GetUtcNow();
        var cargas = new Dictionary<Guid, decimal?>();
        foreach (var d in pendentes)
            foreach (var (serie, carga) in d.SeriesDestino.Zip(d.Aceitar(clienteId, agora)))
                cargas[serie] = carga;

        await treino.AjustarCargasAsync(clienteId, mesocicloId, semana, cargas, ct);
        await repo.SalvarAsync(ct);
        return pendentes.Count;
    }

    /// <summary>
    /// T09 no fim do mesociclo: cria o próximo mês como rascunho (o usuário revisa no editor e ativa).
    /// RN-049A: as cargas saem da execução real da última semana; as demais semanas começam iguais
    /// e são recalculadas pelo motor a cada semana.
    /// </summary>
    /// <param name="comecarComDeload">RN-045: semana 1 com as cargas da penúltima semana normal do mês anterior e 1 série a menos.</param>
    public async Task<ProximoMesDto?> GerarProximoMesAsync(Guid clienteId, Guid mesocicloId, bool comecarComDeload, CancellationToken ct)
    {
        var m = await treino.MesocicloAsync(clienteId, mesocicloId, ct);
        if (m is null) return null;
        var numero = await treino.ProximoNumeroAsync(clienteId, ct);
        if (numero != m.Numero + 1) throw new ErroValidacao($"O mês seguinte ao {m.Numero} já foi criado.");

        var exec = await treino.ExecucoesAsync(clienteId, m.Id, ct);
        var degraus = await academia.DegrausAsync(clienteId, ct);
        var evitados = await academia.ExerciciosEvitadosAsync(clienteId, ct);
        var retirados = m.Sessoes.SelectMany(s => s.Exercicios).Where(e => evitados.Contains(e.ExercicioId)).Select(e => e.Nome).Distinct().ToList();
        m = SemEvitados(m, evitados);
        // Deload no fim do mês não serve de base: parte da última semana normal (RN-045A).
        var ultima = SemanaOrigem(m, m.SemanasTotal + 1);
        var sugestoes = new Dictionary<Guid, Sugestao>();

        var sessoes = m.Sessoes.OrderBy(s => s.Ordem).Select(s => new NovaSessao(s.Nome, s.DiaSemanaSugerido, s.Observacao,
            s.Exercicios.OrderBy(e => e.Ordem).Select(ex =>
            {
                var modelo = ModeloDaUltimaSemana(ex, ultima);
                var escada = EscadaPara(ex, degraus);
                var entrada = Entrada(m, ex, exec, m.SemanasTotal + 1, modelo, modelo);
                var sugestao = MotorProgressao.Calcular(entrada, escada);
                var planoDeload = modelo.Count > 1 ? modelo.SkipLast(1).ToList() : modelo;
                var primeira = comecarComDeload
                    ? MotorProgressao.Calcular(entrada with { DestinoDeload = true, PrescritasDestino = planoDeload }, escada)
                    : sugestao;
                sugestoes[ex.Id] = primeira;
                var series = Enumerable.Range(1, m.SemanasTotal)
                    .SelectMany(semana => semana == 1 && comecarComDeload
                        ? planoDeload.Select((p, i) => new NovaSerie(semana, p.Numero, p.Tipo, primeira.Depois[i]))
                        : modelo.Select((p, i) => new NovaSerie(semana, p.Numero, p.Tipo, sugestao.Depois[i])))
                    .ToList();
                return new NovoExercicioPrescrito(ex.ExercicioId, ex.GrupoSuperset, ex.RepsMin, ex.RepsMax, ex.TempoMinSeg, ex.TempoMaxSeg,
                    ex.DescansoSeg, ex.LimiteEsforco, ex.Observacao, ex.SubstitutoId, series);
            }).ToList())).ToList();

        var novo = new NovoMesociclo(numero, m.Fase, m.SemanasTotal, m.DataInicio.AddDays(7 * m.SemanasTotal),
            $"Gerado pelo app a partir da execução do Mês {m.Numero}.", m.Metas,
            Enumerable.Range(1, m.SemanasTotal).Select(n => new NovaSemana(n, n == 1 && comecarComDeload ? "deload" : "normal", null)).ToList(), sessoes);
        var criado = await treino.CriarAsync(clienteId, novo, ct);

        await RegistrarDecisoesDoNovoMesAsync(clienteId, m, criado.Mesociclo.Id, ultima, sugestoes, ct);
        return new ProximoMesDto(criado.Mesociclo.Id, criado.Mesociclo.Numero,
            [.. retirados.Select(n => $"{n}: retirado por estar na sua lista de exercícios evitados."), .. criado.Avisos]);
    }

    // ---------------------------------------------------------------------------------

    private sealed record Item(DecisaoProgressao Decisao, SessaoDto Sessao, ExercicioPrescritoDto Exercicio);

    /// <summary>
    /// RN-049G: com a semana atual completa, revisa a seguinte; senão, a atual (a semana virou).
    /// Sem registro no app na semana de origem não há o que revisar (evita revisão vazia).
    /// </summary>
    private int? SemanaParaRevisar(MesocicloDto m, List<SessaoComSeriesDto> exec)
    {
        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);
        if (hoje < m.DataInicio) return null;
        // Mês encerrado pela data: oferece o próximo mesmo que tenha faltado sessão na última semana.
        if (m.SemanaAtual is not { } atual)
            return exec.Any(x => x.Series.Any(Realizada)) ? m.SemanasTotal + 1 : null;

        var feitasNaAtual = exec.Where(x => x.Sessao.SemanaNumero == atual && x.Series.Any(Realizada)).Select(x => x.Sessao.SessaoId).ToHashSet();
        var completa = m.Sessoes.Count > 0 && m.Sessoes.All(s => feitasNaAtual.Contains(s.Id));
        var destino = completa ? atual + 1 : atual;

        var origem = SemanaOrigem(m, destino);
        if (origem < 1 || !exec.Any(x => x.Sessao.SemanaNumero == origem && x.Series.Any(Realizada))) return null;
        return destino;
    }

    private static bool EhDeload(MesocicloDto m, int semana) => m.Semanas.FirstOrDefault(s => s.Numero == semana)?.Tipo == "deload";

    /// <summary>
    /// RN-045A: a semana que serve de base é a última normal antes do destino (o deload é pulado).
    /// Sem semana normal antes, é a imediatamente anterior.
    /// </summary>
    private static int SemanaOrigem(MesocicloDto m, int destino)
    {
        for (var s = destino - 1; s >= 1; s--)
            if (!EhDeload(m, s)) return s;
        return destino - 1;
    }

    /// <summary>RN-014: o mês novo não leva exercícios evitados; superset que ficou com um só exercício é desfeito.</summary>
    private static MesocicloDto SemEvitados(MesocicloDto m, IReadOnlySet<Guid> evitados) => m with
    {
        Sessoes = m.Sessoes.Select(s =>
        {
            var mantidos = s.Exercicios.Where(e => !evitados.Contains(e.ExercicioId)).ToList();
            return s with
            {
                Exercicios = mantidos.Select(e => e.GrupoSuperset is not null && mantidos.Count(o => o.GrupoSuperset == e.GrupoSuperset) < 2
                    ? e with { GrupoSuperset = null } : e).ToList(),
            };
        }).ToList(),
    };

    /// <summary>Calcula/recalcula as sugestões pendentes da semana e grava (decisões tomadas não mudam).</summary>
    private async Task<List<Item>> SincronizarAsync(Guid clienteId, MesocicloDto m, List<SessaoComSeriesDto> exec, int destino, CancellationToken ct)
    {
        try
        {
            return await SincronizarUmaVezAsync(clienteId, m, exec, destino, ct);
        }
        catch (ConflitoDecisao)
        {
            // Duas telas pediram a revisão ao mesmo tempo: a outra gravou primeiro; relê.
            return await SincronizarUmaVezAsync(clienteId, m, exec, destino, ct);
        }
    }

    private async Task<List<Item>> SincronizarUmaVezAsync(Guid clienteId, MesocicloDto m, List<SessaoComSeriesDto> exec, int destino, CancellationToken ct)
    {
        var degraus = await academia.DegrausAsync(clienteId, ct);
        var existentes = (await repo.DaSemanaAsync(clienteId, m.Id, destino, ct)).ToDictionary(d => d.ExercicioPrescritoId);
        var feitosNoDestino = ExerciciosFeitos(m, exec, destino);
        var origem = SemanaOrigem(m, destino);
        var itens = new List<Item>();
        var mudou = false;

        foreach (var sessao in m.Sessoes.OrderBy(s => s.Ordem))
            foreach (var ex in sessao.Exercicios.OrderBy(e => e.Ordem))
            {
                var seriesDestino = Plano(ex, destino);
                existentes.TryGetValue(ex.Id, out var d);
                if (seriesDestino.Count == 0) continue;

                if (d is not null && !d.Pendente) { itens.Add(new Item(d, sessao, ex)); continue; }
                if (feitosNoDestino.Contains(ex.Id))
                {
                    // RN-028B: já feito nesta semana, a sugestão não pode mais ser aplicada.
                    if (d is not null) { repo.Remover(d); mudou = true; }
                    continue;
                }

                var sugestao = MotorProgressao.Calcular(Entrada(m, ex, exec, destino, Plano(ex, origem), seriesDestino), EscadaPara(ex, degraus));
                var ids = seriesDestino.Select(s => s.Id).ToList();
                if (d is null)
                {
                    d = new DecisaoProgressao(clienteId, m.Id, ex.Id, ex.ExercicioId, origem, destino, ids, sugestao);
                    repo.Adicionar(d);
                    mudou = true;
                }
                else
                {
                    mudou |= d.Recalcular(ids, sugestao);
                }
                itens.Add(new Item(d, sessao, ex));
            }

        if (mudou) await repo.SalvarAsync(ct);
        return itens;
    }

    private EntradaMotor Entrada(MesocicloDto m, ExercicioPrescritoDto ex, List<SessaoComSeriesDto> exec,
        int destino, IReadOnlyList<SeriePlano> planoOrigem, IReadOnlyList<SeriePlano> planoDestino)
    {
        bool Deload(int semana) => EhDeload(m, semana);
        var origem = SemanaOrigem(m, destino);
        // RN-045: referência = penúltima semana normal antes do deload
        var referencia = Enumerable.Range(1, Math.Max(destino - 1, 0)).Reverse().Where(s => !Deload(s)).Skip(1).Cast<int?>().FirstOrDefault();

        return new EntradaMotor(
            new ExercicioMotor(ex.RepsMin, ex.RepsMax, ex.TempoMinSeg, ex.TempoMaxSeg, ex.LimiteEsforco, ComRestricao: ex.Alertas.Count > 0),
            m.Fase, origem, Deload(origem), destino <= m.SemanasTotal && Deload(destino),
            planoOrigem, planoDestino, SessoesDoExercicio(ex, exec.Where(x => !Deload(x.Sessao.SemanaNumero)), origem),
            referencia, referencia is { } r ? Plano(ex, r) : []);
    }

    /// <summary>
    /// Sessões em que o exercício prescrito foi feito (até a semana de origem), mais recente primeiro.
    /// Séries com substituto não contam: a carga de outro exercício não serve de base (RN-042D).
    /// </summary>
    private static List<SessaoFeita> SessoesDoExercicio(ExercicioPrescritoDto ex, IEnumerable<SessaoComSeriesDto> exec, int ateSemana)
    {
        var numeroDaSerie = ex.Series.ToDictionary(s => s.Id, s => s.Numero);
        return exec
            .Where(x => x.Sessao.SemanaNumero <= ateSemana)
            .Select(x => new SessaoFeita(x.Sessao.SemanaNumero, x.Sessao.IniciadaEm, x.Series
                .Where(s => s.ExercicioId == ex.ExercicioId && s.SeriePrescritaId is { } id && numeroDaSerie.ContainsKey(id))
                .Select(s => new SerieFeita(numeroDaSerie[s.SeriePrescritaId!.Value], s.CargaKg, s.Reps, s.TempoSeg, s.EsforcoValor, Realizada(s)))
                .ToList(), Plano(ex, x.Sessao.SemanaNumero)))
            .Where(s => s.Series.Any(x => x.Realizada))
            .OrderByDescending(s => s.Semana).ThenByDescending(s => s.Data)
            .ToList();
    }

    private static HashSet<Guid> ExerciciosFeitos(MesocicloDto m, List<SessaoComSeriesDto> exec, int semana)
    {
        var exercicioDaSerie = m.Sessoes.SelectMany(s => s.Exercicios).SelectMany(e => e.Series.Select(x => (x.Id, e.Id))).ToDictionary(p => p.Item1, p => p.Item2);
        return exec.Where(x => x.Sessao.SemanaNumero == semana).SelectMany(x => x.Series)
            .Where(s => Realizada(s) && s.SeriePrescritaId is { } id && exercicioDaSerie.ContainsKey(id))
            .Select(s => exercicioDaSerie[s.SeriePrescritaId!.Value])
            .ToHashSet();
    }

    private static List<SeriePlano> Plano(ExercicioPrescritoDto ex, int semana) =>
        ex.Series.Where(s => s.Semana == semana).OrderBy(s => s.Numero).Select(s => new SeriePlano(s.Id, s.Numero, s.Tipo, s.CargaKg)).ToList();

    /// <summary>Estrutura de séries da última semana com prescrição (base do mês seguinte).</summary>
    private static List<SeriePlano> ModeloDaUltimaSemana(ExercicioPrescritoDto ex, int ultima)
    {
        var semana = ex.Series.Where(s => s.Semana <= ultima).Select(s => s.Semana).DefaultIfEmpty(0).Max();
        return Plano(ex, semana);
    }

    private async Task RegistrarDecisoesDoNovoMesAsync(Guid clienteId, MesocicloDto anterior, Guid novoId, int semanaBase,
        Dictionary<Guid, Sugestao> sugestoes, CancellationToken ct)
    {
        var novo = await treino.MesocicloAsync(clienteId, novoId, ct);
        if (novo is null) return;
        var agora = relogio.GetUtcNow();
        // Casados pela posição (ordem da sessão e do exercício), que o mês novo copia do anterior.
        var antigos = anterior.Sessoes.OrderBy(s => s.Ordem).Select(s => s.Exercicios.OrderBy(e => e.Ordem).ToList()).ToList();
        var novos = novo.Sessoes.OrderBy(s => s.Ordem).Select(s => s.Exercicios.OrderBy(e => e.Ordem).ToList()).ToList();
        foreach (var (velhos, atuais) in antigos.Zip(novos))
            foreach (var (velho, atual) in velhos.Zip(atuais))
            {
                var series = Plano(atual, 1);
                if (!sugestoes.TryGetValue(velho.Id, out var s) || series.Count != s.Depois.Count) continue;
                // Grava o que o mês novo recebeu de fato (o criador pode ter arredondado, RN-011).
                var aplicada = s with { Motivo = $"Mês {anterior.Numero}, semana {semanaBase}: {s.Motivo}", Depois = series.Select(x => x.Carga).ToList() };
                var d = new DecisaoProgressao(clienteId, novoId, atual.Id, atual.ExercicioId, semanaBase, 1, series.Select(x => x.Id).ToList(), aplicada);
                d.Aceitar(clienteId, agora); // gerar o mês é a aprovação do autor (RN-049)
                repo.Adicionar(d);
            }
        await repo.SalvarAsync(ct);
    }

    private static (SessaoDto, ExercicioPrescritoDto)? Localizar(MesocicloDto m, Guid exercicioPrescritoId) =>
        m.Sessoes.SelectMany(s => s.Exercicios.Select(e => (s, e))).Where(p => p.e.Id == exercicioPrescritoId)
            .Select(p => ((SessaoDto, ExercicioPrescritoDto)?)(p.s, p.e)).FirstOrDefault();

    private static List<decimal?> ArredondarInformadas(List<decimal?>? cargas, IEscadaCargas escada)
    {
        if (cargas is null) throw new ArgumentException("Informe as cargas para alterar.");
        if (cargas.Any(c => c is < 0 or > 9999.99m)) throw new ArgumentException("Carga fora do limite.");
        return cargas.Select(c => c is { } v && v > 0 ? escada.Arredondar(v) : c).ToList(); // RN-011
    }

    private static IEscadaCargas EscadaPara(ExercicioPrescritoDto ex, IReadOnlyDictionary<string, Degraus>? degraus) =>
        new EscadaDegraus(degraus?.GetValueOrDefault(ex.TipoEquipamento));

    private static IReadOnlyList<decimal?> Executar(Func<IReadOnlyList<decimal?>> acao)
    {
        try { return acao(); }
        catch (ArgumentException e) { throw new ErroValidacao(e.Message); }
        catch (InvalidOperationException e) { throw new ErroValidacao(e.Message); }
    }

    private static Dictionary<Guid, decimal?> Mapa(Guid[] series, IReadOnlyList<decimal?> cargas) =>
        series.Zip(cargas).ToDictionary(p => p.First, p => p.Second);

    private static bool Realizada(SerieExecutadaDto s) => s.Status == "realizada";

    private static ItemRevisaoDto ParaDto(Item i)
    {
        var d = i.Decisao;
        var tipos = i.Exercicio.Series.ToDictionary(s => s.Id);
        return new ItemRevisaoDto(d.Id, d.ExercicioPrescritoId, i.Exercicio.Nome, i.Sessao.Nome, d.RegraAplicada, d.Motivo, d.Status,
            d.SeriesDestino.Select((id, n) => new SerieRevisaoDto(id,
                tipos.GetValueOrDefault(id)?.Numero ?? n + 1, tipos.GetValueOrDefault(id)?.Tipo ?? "trabalho",
                d.CargasAntes[n], d.CargasDepois[n])).ToList());
    }
}

/// <summary>Adapta os degraus do perfil de academia (RN-011) ao motor. Sem perfil para o equipamento: degrau de 1 kg.</summary>
internal sealed class EscadaDegraus(Degraus? degraus) : IEscadaCargas
{
    private readonly Degraus _d = degraus ?? new Degraus(1m);
    public decimal Arredondar(decimal carga) => _d.Arredondar(carga);
    public decimal Acima(decimal carga) => _d.Acima(carga);
    public decimal Abaixo(decimal carga) => _d.Abaixo(carga);
}
