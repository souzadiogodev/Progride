using Treino.Domain;

namespace Treino.Application;

public record SessaoExecutadaDto(
    Guid Id, Guid SessaoId, int SemanaNumero, DateTimeOffset IniciadaEm, DateTimeOffset? ConcluidaEm,
    string Status, int VersaoMesociclo);

public record SerieExecutadaDto(
    Guid Id, Guid SessaoExecutadaId, Guid? SeriePrescritaId, Guid ExercicioId, int NumeroSerie,
    decimal? CargaKg, int? Reps, int? TempoSeg, string? EsforcoValor, string Status,
    string? MotivoNaoRealizada, Guid? CorrigeSerieId, DateTimeOffset RegistradaEm);

/// <summary>RN-041: ocorrência de dor registrada no treino.</summary>
public record OcorrenciaDorDto(Guid Id, Guid ExercicioId, Guid? SerieExecutadaId, string Descricao, DateTimeOffset RegistradaEm);

public record LoteExecucao(List<SessaoExecutadaDto>? Sessoes, List<SerieExecutadaDto>? Series, List<OcorrenciaDorDto>? Dores = null);

public static class CodigosRejeicao
{
    /// <summary>Dados inválidos: reenviar igual não adianta.</summary>
    public const string Invalida = "invalida";
    /// <summary>O id já existe com conteúdo diferente: o servidor não sobrescreve (RN-039C, append-only).</summary>
    public const string Conflito = "conflito";
    /// <summary>Sessão/série inexistente ou de outro usuário (não revela qual dos dois).</summary>
    public const string NaoEncontrada = "nao_encontrada";
    /// <summary>Correção fora do prazo de 24 h (RN-038).</summary>
    public const string PrazoExpirado = "prazo_expirado";
}

public record Rejeicao(Guid Id, string Codigo, string Mensagem);

/// <summary>
/// Ids confirmados podem ser marcados como sincronizados no app. Rejeitados não devem ser
/// reenviados automaticamente (erro definitivo). Falha HTTP/rede = tentar de novo (RN-039B).
/// </summary>
public record ResultadoLote(List<Guid> Confirmadas, List<Rejeicao> Rejeitadas);

public record SessaoComSeriesDto(SessaoExecutadaDto Sessao, List<SerieExecutadaDto> Series);

public record SessaoPrescritaInfo(Guid MesocicloId, int SemanasTotal);

public interface IRepositorioExecucao
{
    /// <summary>Sessão prescrita de um mesociclo do cliente; null se não existe ou é de outro cliente.</summary>
    Task<SessaoPrescritaInfo?> SessaoPrescritaAsync(Guid clienteId, Guid sessaoId, CancellationToken ct);
    Task<bool> SeriePrescritaPertenceAsync(Guid sessaoId, Guid seriePrescritaId, CancellationToken ct);
    Task<SessaoExecutada?> ObterSessaoAsync(Guid id, CancellationToken ct);
    /// <summary>INSERT ... ON CONFLICT (id) DO NOTHING. True se inseriu; false se o id já existia.</summary>
    Task<bool> InserirSessaoSeNovaAsync(SessaoExecutada s, CancellationToken ct);
    Task<SerieExecutada?> ObterSerieAsync(Guid id, CancellationToken ct);
    /// <summary>INSERT ... ON CONFLICT (id) DO NOTHING. True se inseriu; false se o id já existia.</summary>
    Task<bool> InserirSerieSeNovaAsync(SerieExecutada s, CancellationToken ct);
    Task<OcorrenciaDor?> ObterDorAsync(Guid id, CancellationToken ct);
    /// <summary>INSERT ... ON CONFLICT (id) DO NOTHING. True se inseriu.</summary>
    Task<bool> InserirDorSeNovaAsync(OcorrenciaDor d, CancellationToken ct);
    Task<List<SessaoExecutada>> SessoesDesdeAsync(Guid clienteId, DateTimeOffset desde, CancellationToken ct);
    Task<List<SessaoExecutada>> SessoesDoMesocicloAsync(Guid clienteId, Guid mesocicloId, CancellationToken ct);
    Task<List<SerieExecutada>> SeriesDasSessoesAsync(IReadOnlyCollection<Guid> sessaoIds, CancellationToken ct);
    Task SalvarAsync(CancellationToken ct);
}

public class ServicoExecucao(IRepositorioExecucao repo, TimeProvider relogio)
{
    public const int MaxItensLote = 500;
    public const int MotivoMax = 200;
    private static readonly TimeSpan ToleranciaRelogio = TimeSpan.FromDays(1);

    /// <summary>
    /// RN-039C: grava o lote por id, de forma idempotente. Reenvio idêntico é confirmado;
    /// mesmo id com dados diferentes é rejeitado como conflito, nunca sobrescrito.
    /// </summary>
    public async Task<ResultadoLote> ReceberLoteAsync(Guid clienteId, LoteExecucao lote, CancellationToken ct)
    {
        var sessoes = lote.Sessoes ?? [];
        var series = lote.Series ?? [];
        var dores = lote.Dores ?? [];
        if (sessoes.Count + series.Count + dores.Count > MaxItensLote)
            throw new ErroValidacao($"Lote muito grande: envie no máximo {MaxItensLote} itens por vez.");

        var r = new ResultadoLote([], []);
        var agora = relogio.GetUtcNow();

        foreach (var s in sessoes)
        {
            var rejeicao = await ReceberSessaoAsync(clienteId, s, agora, ct);
            if (rejeicao is null) r.Confirmadas.Add(s.Id); else r.Rejeitadas.Add(rejeicao);
        }

        // Originais antes das correções, para uma correção poder vir no mesmo lote da série corrigida.
        foreach (var s in series.OrderBy(x => x.CorrigeSerieId.HasValue).ThenBy(x => x.RegistradaEm))
        {
            var rejeicao = await ReceberSerieAsync(clienteId, s, agora, ct);
            if (rejeicao is null) r.Confirmadas.Add(s.Id); else r.Rejeitadas.Add(rejeicao);
        }

        // Depois das séries: a dor pode apontar para uma série do mesmo lote.
        foreach (var d in dores)
        {
            var rejeicao = await ReceberDorAsync(clienteId, d, agora, ct);
            if (rejeicao is null) r.Confirmadas.Add(d.Id); else r.Rejeitadas.Add(rejeicao);
        }

        return r;
    }

    private async Task<Rejeicao?> ReceberSessaoAsync(Guid clienteId, SessaoExecutadaDto d, DateTimeOffset agora, CancellationToken ct)
    {
        Rejeicao Rejeitar(string codigo, string msg) => new(d.Id, codigo, msg);

        if (d.Id == Guid.Empty) return Rejeitar(CodigosRejeicao.Invalida, "Sessão sem id.");
        if (!StatusSessaoExecutada.Todos.Contains(d.Status)) return Rejeitar(CodigosRejeicao.Invalida, $"Status de sessão inválido: '{d.Status}'.");
        if (d.IniciadaEm > agora + ToleranciaRelogio) return Rejeitar(CodigosRejeicao.Invalida, "Data de início no futuro.");

        var existente = await repo.ObterSessaoAsync(d.Id, ct);
        if (existente is null)
        {
            var prescrita = await repo.SessaoPrescritaAsync(clienteId, d.SessaoId, ct);
            if (prescrita is null) return Rejeitar(CodigosRejeicao.NaoEncontrada, "Sessão do mesociclo não encontrada.");
            if (d.SemanaNumero < 1 || d.SemanaNumero > prescrita.SemanasTotal)
                return Rejeitar(CodigosRejeicao.Invalida, $"Semana {d.SemanaNumero} fora do mesociclo.");

            var nova = new SessaoExecutada
            {
                Id = d.Id,
                SessaoId = d.SessaoId,
                ClienteId = clienteId,
                SemanaNumero = d.SemanaNumero,
                IniciadaEm = d.IniciadaEm,
                ConcluidaEm = d.Status == StatusSessaoExecutada.EmAndamento ? null : d.ConcluidaEm ?? agora,
                Status = d.Status,
                VersaoMesociclo = d.VersaoMesociclo,
            };
            if (await repo.InserirSessaoSeNovaAsync(nova, ct)) return null;

            // Outro envio concorrente inseriu o mesmo id primeiro: segue como "já existia".
            existente = await repo.ObterSessaoAsync(d.Id, ct);
            if (existente is null) return Rejeitar(CodigosRejeicao.Invalida, "Falha ao gravar a sessão.");
        }

        if (existente.ClienteId != clienteId) return Rejeitar(CodigosRejeicao.NaoEncontrada, "Sessão do mesociclo não encontrada.");
        if (existente.SessaoId != d.SessaoId || existente.SemanaNumero != d.SemanaNumero)
            return Rejeitar(CodigosRejeicao.Conflito, "Já existe uma sessão com este id e dados diferentes.");

        // RN-042: a sessão pode ser encerrada depois (concluída ou parcial).
        if (existente.AtualizarStatus(d.Status, d.ConcluidaEm)) await repo.SalvarAsync(ct);
        return null;
    }

    private async Task<Rejeicao?> ReceberSerieAsync(Guid clienteId, SerieExecutadaDto d, DateTimeOffset agora, CancellationToken ct)
    {
        Rejeicao Rejeitar(string codigo, string msg) => new(d.Id, codigo, msg);

        var erro = Validar(d, agora);
        if (erro is not null) return Rejeitar(CodigosRejeicao.Invalida, erro);

        var sessao = await repo.ObterSessaoAsync(d.SessaoExecutadaId, ct);
        if (sessao is null || sessao.ClienteId != clienteId)
            return Rejeitar(CodigosRejeicao.NaoEncontrada, "Sessão executada não encontrada.");

        var nova = new SerieExecutada
        {
            Id = d.Id,
            SessaoExecutadaId = d.SessaoExecutadaId,
            SeriePrescritaId = d.SeriePrescritaId,
            ExercicioId = d.ExercicioId,
            NumeroSerie = d.NumeroSerie,
            CargaKg = d.Status == StatusSerieExecutada.Realizada ? d.CargaKg : null,
            Reps = d.Status == StatusSerieExecutada.Realizada ? d.Reps : null,
            TempoSeg = d.Status == StatusSerieExecutada.Realizada ? d.TempoSeg : null,
            EsforcoValor = d.Status == StatusSerieExecutada.Realizada ? d.EsforcoValor : null,
            RirNormalizado = d.Status == StatusSerieExecutada.Realizada ? Sensacao.ParaRir(d.EsforcoValor) : null, // RN-036
            Status = d.Status,
            MotivoNaoRealizada = d.Status == StatusSerieExecutada.NaoRealizada ? d.MotivoNaoRealizada?.Trim() : null,
            CorrigeSerieId = d.CorrigeSerieId,
            RegistradaEm = d.RegistradaEm,
            RecebidaEm = agora,
        };

        var existente = await repo.ObterSerieAsync(d.Id, ct);
        if (existente is null)
        {
            if (d.SeriePrescritaId is { } sp && !await repo.SeriePrescritaPertenceAsync(sessao.SessaoId, sp, ct))
                return Rejeitar(CodigosRejeicao.Invalida, "A série prescrita não pertence a esta sessão.");

            if (d.CorrigeSerieId is { } corrigida)
            {
                // RN-038: correção é um registro novo que aponta para o original, dentro de 24 h.
                var original = await repo.ObterSerieAsync(corrigida, ct);
                if (original is null || original.SessaoExecutadaId != d.SessaoExecutadaId)
                    return Rejeitar(CodigosRejeicao.NaoEncontrada, "A série a corrigir não foi encontrada nesta sessão.");
                // Vale a hora em que a correção foi feita no aparelho: offline, ela pode chegar bem depois (RN-039A).
                if (d.RegistradaEm - original.RegistradaEm > SerieExecutada.PrazoCorrecao)
                    return Rejeitar(CodigosRejeicao.PrazoExpirado, "Séries só podem ser corrigidas até 24 h depois do registro.");
            }

            if (await repo.InserirSerieSeNovaAsync(nova, ct)) return null;
            existente = await repo.ObterSerieAsync(d.Id, ct); // envio concorrente ganhou a corrida
            if (existente is null) return Rejeitar(CodigosRejeicao.Invalida, "Falha ao gravar a série.");
        }

        // Id de outro usuário: a sessão da série existente não é deste cliente.
        if (existente.SessaoExecutadaId != d.SessaoExecutadaId)
        {
            var dona = await repo.ObterSessaoAsync(existente.SessaoExecutadaId, ct);
            if (dona?.ClienteId != clienteId) return Rejeitar(CodigosRejeicao.NaoEncontrada, "Série não encontrada.");
        }

        // RN-039C: reenvio idêntico confirma; conteúdo diferente nunca sobrescreve em silêncio.
        return existente.MesmoConteudo(nova)
            ? null
            : Rejeitar(CodigosRejeicao.Conflito, "Esta série já foi registrada com outros valores. Para alterar, envie uma correção.");
    }

    /// <summary>RN-041 com as mesmas garantias das séries: idempotente, sem sobrescrever, só do próprio usuário.</summary>
    private async Task<Rejeicao?> ReceberDorAsync(Guid clienteId, OcorrenciaDorDto d, DateTimeOffset agora, CancellationToken ct)
    {
        Rejeicao Rejeitar(string codigo, string msg) => new(d.Id, codigo, msg);

        var descricao = d.Descricao?.Trim() ?? "";
        if (d.Id == Guid.Empty || d.ExercicioId == Guid.Empty) return Rejeitar(CodigosRejeicao.Invalida, "Ocorrência sem id ou exercício.");
        if (descricao.Length is 0 or > OcorrenciaDor.DescricaoMax)
            return Rejeitar(CodigosRejeicao.Invalida, $"Descreva a dor (até {OcorrenciaDor.DescricaoMax} caracteres).");
        if (d.RegistradaEm > agora + ToleranciaRelogio) return Rejeitar(CodigosRejeicao.Invalida, "Data de registro no futuro.");

        var nova = new OcorrenciaDor
        {
            Id = d.Id, ClienteId = clienteId, ExercicioId = d.ExercicioId, SerieExecutadaId = d.SerieExecutadaId,
            Descricao = descricao, RegistradaEm = d.RegistradaEm,
        };

        var existente = await repo.ObterDorAsync(d.Id, ct);
        if (existente is null)
        {
            if (d.SerieExecutadaId is { } serieId && !await SerieDoClienteAsync(clienteId, serieId, ct))
                return Rejeitar(CodigosRejeicao.NaoEncontrada, "Série não encontrada.");
            if (await repo.InserirDorSeNovaAsync(nova, ct)) return null;
            existente = await repo.ObterDorAsync(d.Id, ct); // envio concorrente ganhou a corrida
            if (existente is null) return Rejeitar(CodigosRejeicao.Invalida, "Falha ao gravar a ocorrência.");
        }

        if (existente.ClienteId != clienteId) return Rejeitar(CodigosRejeicao.NaoEncontrada, "Ocorrência não encontrada.");
        return existente.MesmoConteudo(nova)
            ? null
            : Rejeitar(CodigosRejeicao.Conflito, "Esta ocorrência já foi registrada com outros dados.");
    }

    private async Task<bool> SerieDoClienteAsync(Guid clienteId, Guid serieId, CancellationToken ct)
    {
        var serie = await repo.ObterSerieAsync(serieId, ct);
        if (serie is null) return false;
        var sessao = await repo.ObterSessaoAsync(serie.SessaoExecutadaId, ct);
        return sessao?.ClienteId == clienteId;
    }

    private static string? Validar(SerieExecutadaDto d, DateTimeOffset agora)
    {
        if (d.Id == Guid.Empty || d.SessaoExecutadaId == Guid.Empty || d.ExercicioId == Guid.Empty) return "Série sem id, sessão ou exercício.";
        if (d.CorrigeSerieId == d.Id) return "Uma série não pode corrigir a si mesma.";
        if (d.NumeroSerie < 1 || d.NumeroSerie > 50) return "Número da série inválido.";
        if (d.RegistradaEm > agora + ToleranciaRelogio) return "Data de registro no futuro.";
        if (!StatusSerieExecutada.Todos.Contains(d.Status)) return $"Status de série inválido: '{d.Status}'.";
        if (d.MotivoNaoRealizada?.Length > MotivoMax) return $"Motivo muito longo (máx. {MotivoMax}).";
        if (d.Status == StatusSerieExecutada.NaoRealizada) return null; // RN-040

        // RN-035: carga real, reps ou tempo, e sensação
        if (d.Reps is null && d.TempoSeg is null) return "Informe as repetições ou o tempo.";
        if (d.Reps is < 0 or > 1000) return "Repetições inválidas.";
        if (d.TempoSeg is < 0 or > 36000) return "Tempo inválido.";
        if (d.CargaKg is < 0 or > 9999.99m) return "Carga inválida.";
        if (d.CargaKg is { } c && decimal.Round(c, 2) != c) return "Carga com mais de 2 casas decimais.";
        // RN-036: no Modelo Padrão a sensação é obrigatória
        if (!Sensacao.Todos.Contains(d.EsforcoValor)) return "Informe a sensação: sobrou, apertado ou no_talo.";
        return null;
    }

    /// <summary>
    /// Sessões recentes com as séries efetivas (a correção substitui o original, RN-038).
    /// Usado pela tela Hoje e pelo "última vez" do treino em execução.
    /// </summary>
    public async Task<List<SessaoComSeriesDto>> RecentesAsync(Guid clienteId, int dias, CancellationToken ct)
    {
        dias = Math.Clamp(dias, 1, 120);
        return await ComSeriesEfetivasAsync(await repo.SessoesDesdeAsync(clienteId, relogio.GetUtcNow().AddDays(-dias), ct), ct);
    }

    /// <summary>Execução de um mesociclo inteiro (motor de progressão, RN-042D/RN-046).</summary>
    public async Task<List<SessaoComSeriesDto>> DoMesocicloAsync(Guid clienteId, Guid mesocicloId, CancellationToken ct) =>
        await ComSeriesEfetivasAsync(await repo.SessoesDoMesocicloAsync(clienteId, mesocicloId, ct), ct);

    /// <summary>Mais recente primeiro; a correção substitui o original (RN-038).</summary>
    private async Task<List<SessaoComSeriesDto>> ComSeriesEfetivasAsync(List<SessaoExecutada> sessoes, CancellationToken ct)
    {
        var series = await repo.SeriesDasSessoesAsync(sessoes.Select(s => s.Id).ToList(), ct);
        var corrigidas = series.Where(s => s.CorrigeSerieId.HasValue).Select(s => s.CorrigeSerieId!.Value).ToHashSet();
        var efetivasPorSessao = series.Where(x => !corrigidas.Contains(x.Id)).ToLookup(x => x.SessaoExecutadaId);

        return sessoes
            .OrderByDescending(s => s.IniciadaEm)
            .Select(s => new SessaoComSeriesDto(
                new SessaoExecutadaDto(s.Id, s.SessaoId, s.SemanaNumero, s.IniciadaEm, s.ConcluidaEm, s.Status, s.VersaoMesociclo),
                efetivasPorSessao[s.Id].OrderBy(x => x.RegistradaEm).Select(ParaDto).ToList()))
            .ToList();
    }

    private static SerieExecutadaDto ParaDto(SerieExecutada x) =>
        new(x.Id, x.SessaoExecutadaId, x.SeriePrescritaId, x.ExercicioId, x.NumeroSerie, x.CargaKg, x.Reps, x.TempoSeg,
            x.EsforcoValor, x.Status, x.MotivoNaoRealizada, x.CorrigeSerieId, x.RegistradaEm);
}
