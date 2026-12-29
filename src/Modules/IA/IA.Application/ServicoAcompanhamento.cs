using IA.Domain;

namespace IA.Application;

public record FichaDto(int Versao, string Conteudo, DateTimeOffset CriadoEm);
public record DiarioDto(Guid Id, DateTimeOffset IniciadoEm, DateTimeOffset EncerradoEm, string Texto);

/// <summary>Abertura da conversa: o que o personal precisa lembrar.</summary>
/// <param name="Retomado">A conversa anterior não foi encerrada: segue a mesma, sem diário dela.</param>
/// <param name="MemoriaOmitida">Há anotações que podem citar saúde e o consentimento não está ativo (RN-079).</param>
public record AberturaDto(Guid AcompanhamentoId, bool Retomado, FichaDto? Ficha, IReadOnlyList<DiarioDto> UltimosDiarios, bool MemoriaOmitida);

public record EncerramentoDto(string? Diario, string? Ficha);
/// <summary>O que o próprio usuário vê no app (RN-077).</summary>
public record MemoriaDto(IReadOnlyList<FichaDto> Fichas, IReadOnlyList<DiarioDto> Diarios);

public interface IRepositorioMemoria
{
    Task<Acompanhamento?> AbertoAsync(Guid usuarioId, CancellationToken ct);
    Task<Acompanhamento?> ObterAsync(Guid usuarioId, Guid id, CancellationToken ct);
    Task<List<Acompanhamento>> EncerradosAsync(Guid usuarioId, int limite, CancellationToken ct);
    /// <summary>Mais nova primeiro.</summary>
    Task<List<FichaAtleta>> FichasAsync(Guid usuarioId, int limite, CancellationToken ct);
    void Adicionar(Acompanhamento a);
    void Adicionar(FichaAtleta f);
    /// <summary>False quando outra requisição gravou primeiro (conversa já aberta ou mesma versão da ficha).</summary>
    Task<bool> SalvarAsync(CancellationToken ct);
    Task ApagarFichasAsync(Guid usuarioId, CancellationToken ct);
    Task ApagarDiariosAsync(Guid usuarioId, CancellationToken ct);
}

/// <summary>ADR-012: memória do personal com IA entre as conversas (RN-077, RN-079).</summary>
public class ServicoAcompanhamento(IRepositorioMemoria repo, TimeProvider relogio)
{
    public const int DiariosNaAbertura = 3;
    public const int LimiteLista = 50;

    public async Task<AberturaDto> IniciarAsync(Guid usuarioId, bool consentiuSaude, CancellationToken ct)
    {
        var aberto = await repo.AbertoAsync(usuarioId, ct);
        var retomado = aberto is not null;
        if (aberto is null)
        {
            aberto = new Acompanhamento(usuarioId, relogio.GetUtcNow());
            repo.Adicionar(aberto);
            if (!await repo.SalvarAsync(ct))
            {
                aberto = await repo.AbertoAsync(usuarioId, ct) ?? throw new ArgumentException("Não deu para abrir a conversa. Tente de novo.");
                retomado = true;
            }
        }

        var ficha = (await repo.FichasAsync(usuarioId, 1, ct)).FirstOrDefault();
        var diarios = await repo.EncerradosAsync(usuarioId, DiariosNaAbertura, ct);
        // RN-079: o que foi escrito com consentimento pode citar saúde; sem ele hoje, não volta para a conversa.
        bool Visivel(bool podeTerSaude) => consentiuSaude || !podeTerSaude;
        var fichaVisivel = ficha is not null && Visivel(ficha.PodeTerSaude);
        var diariosVisiveis = diarios.Where(d => Visivel(d.PodeTerSaude)).ToList();
        return new AberturaDto(aberto.Id, retomado, fichaVisivel ? Mapear(ficha!) : null, diariosVisiveis.Select(Mapear).ToList(),
            (ficha is not null && !fichaVisivel) || diariosVisiveis.Count < diarios.Count);
    }

    /// <summary>Grava o diário e a ficha nova; a anterior fica guardada. Null se a conversa não é do usuário.</summary>
    public async Task<FichaDto?> EncerrarAsync(Guid usuarioId, Guid id, EncerramentoDto e, bool consentiuSaude, CancellationToken ct)
    {
        var acompanhamento = await repo.ObterAsync(usuarioId, id, ct);
        if (acompanhamento is null) return null;
        var atual = (await repo.FichasAsync(usuarioId, 1, ct)).FirstOrDefault();
        // Reenvio do mesmo encerramento (a resposta se perdeu): confirma sem gravar de novo.
        if (acompanhamento.EncerradoEm is not null && atual is not null && acompanhamento.Diario == e.Diario?.Trim() && atual.Conteudo == e.Ficha?.Trim())
            return Mapear(atual);

        var agora = relogio.GetUtcNow();
        acompanhamento.Encerrar(e.Diario, consentiuSaude, agora);
        var ficha = new FichaAtleta(usuarioId, (atual?.Versao ?? 0) + 1, e.Ficha, consentiuSaude, agora);
        repo.Adicionar(ficha);
        if (!await repo.SalvarAsync(ct)) throw new ArgumentException("A ficha mudou enquanto a conversa era encerrada. Tente de novo.");
        return Mapear(ficha);
    }

    public async Task<MemoriaDto> MemoriaAsync(Guid usuarioId, CancellationToken ct) => new(
        (await repo.FichasAsync(usuarioId, LimiteLista, ct)).Select(Mapear).ToList(),
        (await repo.EncerradosAsync(usuarioId, LimiteLista, ct)).Select(Mapear).ToList());

    public Task ApagarFichasAsync(Guid usuarioId, CancellationToken ct) => repo.ApagarFichasAsync(usuarioId, ct);
    public Task ApagarDiariosAsync(Guid usuarioId, CancellationToken ct) => repo.ApagarDiariosAsync(usuarioId, ct);

    private static FichaDto Mapear(FichaAtleta f) => new(f.Versao, f.Conteudo, f.CriadoEm);
    private static DiarioDto Mapear(Acompanhamento a) => new(a.Id, a.IniciadoEm, a.EncerradoEm!.Value, a.Diario!);
}
