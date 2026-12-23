using System.Globalization;

namespace Progressao.Domain;

/// <summary>Pesos válidos do equipamento (RN-010/011). A Application adapta os degraus do perfil de academia.</summary>
public interface IEscadaCargas
{
    decimal Arredondar(decimal carga);
    decimal Acima(decimal carga);
    decimal Abaixo(decimal carga);
}

public static class Regras
{
    public const string Sobe = "RN-043";
    public const string Mantem = "RN-044";
    public const string Deload = "RN-045";
    public const string Reduz = "RN-046";
    public const string Restricao = "RN-047";
    public const string SemExecucao = "RN-049B";
}

public static class TiposSerie
{
    public const string Trabalho = "trabalho";
}

/// <summary>Série prescrita (origem ou destino).</summary>
public sealed record SeriePlano(Guid Id, int Numero, string Tipo, decimal? Carga);

/// <summary>Série feita (efetiva, já com correções aplicadas — RN-038).</summary>
public sealed record SerieFeita(int Numero, decimal? Carga, int? Reps, int? TempoSeg, string? Sensacao, bool Realizada);

/// <summary>Uma sessão em que o exercício foi feito. Prescritas = o plano da semana dela (RN-046).</summary>
public sealed record SessaoFeita(int Semana, DateTimeOffset Data, IReadOnlyList<SerieFeita> Series, IReadOnlyList<SeriePlano>? Prescritas = null);

public sealed record ExercicioMotor(
    int? RepsMin, int? RepsMax, int? TempoMinSeg, int? TempoMaxSeg,
    string LimiteEsforco, bool ComRestricao);

public sealed record EntradaMotor(
    ExercicioMotor Exercicio,
    string Fase,
    int SemanaOrigem,
    bool OrigemDeload,
    bool DestinoDeload,
    IReadOnlyList<SeriePlano> PrescritasOrigem,
    IReadOnlyList<SeriePlano> PrescritasDestino,
    /// <summary>Todas as sessões do exercício até a semana de origem, da mais recente para a mais antiga.</summary>
    IReadOnlyList<SessaoFeita> Sessoes,
    /// <summary>RN-045: semana de referência do deload (null = sem referência no mesociclo).</summary>
    int? SemanaReferenciaDeload,
    IReadOnlyList<SeriePlano> PrescritasReferencia);

/// <summary>Cargas alinhadas às séries de destino (mesma ordem).</summary>
public sealed record Sugestao(string Regra, string Motivo, IReadOnlyList<decimal?> Antes, IReadOnlyList<decimal?> Depois);

/// <summary>
/// Perfil de progressão padrão (RN-043 a RN-049B). Puro: não acessa banco nem relógio.
/// A decisão é por exercício (RN-043A); ao subir/reduzir, cada série anda 1 degrau a partir da própria carga real.
/// </summary>
public static class MotorProgressao
{
    /// <summary>RN-046A: abaixo do mínimo para reduzir = 2+ reps abaixo (tempo: 20% abaixo).</summary>
    public const int FolgaRepsReducao = 2;
    public const decimal FatorTempoReducao = 0.8m;
    /// <summary>RN-045: grupo com restrição ativa faz o deload a ~80% da carga.</summary>
    public const decimal FatorDeloadRestricao = 0.8m;
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static Sugestao Calcular(EntradaMotor e, IEscadaCargas escada)
    {
        var destino = e.PrescritasDestino;
        var prescrito = destino.Select(s => s.Carga).ToList();

        if (e.DestinoDeload) return Deload(e, escada);

        // RN-045: a semana depois do deload volta para a prescrição (o deload não serve de base).
        if (e.OrigemDeload)
            return new(Regras.Deload, "Semana anterior foi deload: segue as cargas prescritas.", prescrito, prescrito);

        var naOrigem = e.Sessoes.Where(s => s.Semana == e.SemanaOrigem).ToList();
        if (naOrigem.Count == 0) // RN-049B: repete as cargas da semana que não foi feita
            return new(Regras.SemExecucao, $"Sem registro na semana {e.SemanaOrigem}: mantém a carga.", prescrito,
                destino.Select(s => Arredondar(PorNumero(e.PrescritasOrigem, s) ?? s.Carga, escada)).ToList());

        var ultima = naOrigem[0];
        // RN-042D: parte da carga real da última sessão
        var antes = destino.Select(s => Base(s, ultima, e.PrescritasOrigem)).Select(c => Arredondar(c, escada)).ToList();
        var resumo = Resumo(ultima, e);

        if (e.Exercicio.ComRestricao) // RN-047
            return new(Regras.Restricao, $"{resumo}. Restrição ativa no grupo muscular: mantém a carga.", antes, antes);

        var trabalho = NumerosTrabalho(e.PrescritasOrigem, ultima);
        var feitas = trabalho.Select(n => ultima.Series.FirstOrDefault(s => s.Numero == n && s.Realizada)).ToList();
        var subiuPorConta = SubiuPorConta(ultima, e.PrescritasOrigem, trabalho);

        if (DeveReduzir(e, trabalho, subiuPorConta)) // RN-046
            return new(Regras.Reduz, $"{resumo}: abaixo do mínimo da faixa na mesma carga em 2 sessões seguidas — desce 1 degrau.",
                antes, antes.Select(c => c is { } v && v > 0 ? escada.Abaixo(v) : c).ToList());

        var bateuTopo = feitas.Count > 0 && feitas.All(s => s is not null && NoTopo(s, e.Exercicio));
        if (bateuTopo)
        {
            if (e.Exercicio.LimiteEsforco == "parar_no_apertado" && feitas.Any(s => s!.Sensacao == "no_talo")) // RN-043 / RN-044
                return new(Regras.Mantem, $"{resumo}: bateu o topo, mas foi no talo num exercício que para no apertado — mantém.", antes, antes);

            if (antes.All(c => c is null or 0))
                return new(Regras.Mantem, $"{resumo}: bateu o topo. Exercício sem carga: aumente o tempo ou as reps.", antes, antes);

            return new(Regras.Sobe, $"{resumo}: topo da faixa em todas as séries — sobe 1 degrau.",
                antes, antes.Select(c => c is { } v && v > 0 ? escada.Acima(v) : c).ToList());
        }

        var motivo = subiuPorConta && feitas.Any(s => s is not null && AbaixoDoMinimo(s, e.Exercicio, 1))
            ? $"{resumo}: você subiu a carga e as reps caíram — mantém e busca o mínimo da faixa."
            : $"{resumo}: ainda não fechou o topo da faixa em todas as séries — mantém.";
        if (e.Fase == "secar") motivo += " Na fase secar, manter é sucesso."; // RN-048
        return new(Regras.Mantem, motivo, antes, antes);
    }

    private static Sugestao Deload(EntradaMotor e, IEscadaCargas escada)
    {
        var prescrito = e.PrescritasDestino.Select(s => s.Carga).ToList();
        if (e.SemanaReferenciaDeload is not { } refSemana)
            return new(Regras.Deload, "Semana de deload sem semana de referência no mesociclo: segue as cargas prescritas.", prescrito, prescrito);

        var sessaoRef = e.Sessoes.FirstOrDefault(s => s.Semana == refSemana);
        var depois = e.PrescritasDestino.Select(s =>
        {
            var carga = Arredondar(sessaoRef is null ? PorNumero(e.PrescritasReferencia, s) ?? s.Carga : Base(s, sessaoRef, e.PrescritasReferencia), escada);
            return e.Exercicio.ComRestricao && carga is { } c && c > 0 ? escada.Arredondar(c * FatorDeloadRestricao) : carga;
        }).ToList();

        var motivo = $"Deload: cargas da semana {refSemana}, nada no talo.";
        if (e.Exercicio.ComRestricao) motivo += " Grupo com restrição: ~80% da carga.";
        return new(Regras.Deload, motivo, prescrito, depois);
    }

    /// <summary>Carga real da série de mesmo número; senão a prescrita na origem; senão a prescrita no destino.</summary>
    private static decimal? Base(SeriePlano destino, SessaoFeita sessao, IReadOnlyList<SeriePlano> origem)
    {
        var feita = sessao.Series.FirstOrDefault(s => s.Numero == destino.Numero && s.Realizada && s.Carga is not null);
        return feita?.Carga ?? PorNumero(origem, destino) ?? destino.Carga;
    }

    private static decimal? PorNumero(IReadOnlyList<SeriePlano> plano, SeriePlano serie) =>
        plano.FirstOrDefault(p => p.Numero == serie.Numero)?.Carga;

    private static decimal? Arredondar(decimal? carga, IEscadaCargas escada) =>
        carga is { } c && c > 0 ? escada.Arredondar(c) : carga;

    /// <summary>RN-043A: só as séries de trabalho decidem; sem prescrição, vale o que foi feito.</summary>
    private static List<int> NumerosTrabalho(IReadOnlyList<SeriePlano> origem, SessaoFeita sessao)
    {
        var trabalho = origem.Where(s => s.Tipo == TiposSerie.Trabalho).Select(s => s.Numero).ToList();
        return trabalho.Count > 0 ? trabalho : sessao.Series.Select(s => s.Numero).Distinct().ToList();
    }

    private static bool SubiuPorConta(SessaoFeita sessao, IReadOnlyList<SeriePlano> origem, List<int> trabalho) =>
        trabalho.Any(n =>
            sessao.Series.FirstOrDefault(s => s.Numero == n && s.Realizada)?.Carga is { } feita
            && origem.FirstOrDefault(p => p.Numero == n)?.Carga is { } plano
            && feita > plano);

    /// <summary>RN-046: 2 sessões seguidas do exercício abaixo do mínimo (RN-046A) na mesma carga; subir por conta própria não conta.</summary>
    private static bool DeveReduzir(EntradaMotor e, List<int> trabalho, bool subiuPorConta)
    {
        if (subiuPorConta || e.Sessoes.Count < 2) return false;
        var (a, b) = (e.Sessoes[0], e.Sessoes[1]);
        bool Abaixo(SessaoFeita s) => trabalho.Any(n =>
            s.Series.FirstOrDefault(x => x.Numero == n && x.Realizada) is { } x && AbaixoDoMinimo(x, e.Exercicio, FolgaRepsReducao));
        bool MesmaCarga() => trabalho.All(n =>
            a.Series.FirstOrDefault(x => x.Numero == n && x.Realizada)?.Carga == b.Series.FirstOrDefault(x => x.Numero == n && x.Realizada)?.Carga);
        // A sessão anterior em que a carga subiu por conta própria também não conta.
        if (b.Prescritas is { } planoAnterior && SubiuPorConta(b, planoAnterior, trabalho)) return false;
        return Abaixo(a) && Abaixo(b) && MesmaCarga();
    }

    /// <summary>RN-043B: sem máximo definido, o alvo é o próprio mínimo.</summary>
    private static bool NoTopo(SerieFeita s, ExercicioMotor ex) =>
        (ex.RepsMax ?? ex.RepsMin) is { } reps ? s.Reps >= reps
        : (ex.TempoMaxSeg ?? ex.TempoMinSeg) is { } tempo && s.TempoSeg >= tempo;

    /// <param name="folga">Quantas reps abaixo do mínimo contam (1 = qualquer queda).</param>
    private static bool AbaixoDoMinimo(SerieFeita s, ExercicioMotor ex, int folga)
    {
        if (ex.RepsMin is { } min) return s.Reps is { } r && r <= min - folga;
        if (ex.TempoMinSeg is { } tmin)
            return s.TempoSeg is { } t && (folga >= FolgaRepsReducao ? t <= tmin * FatorTempoReducao : t < tmin);
        return false;
    }

    /// <summary>Ex.: "26×6/6/5 (faixa 8–10)" ou "24×12/12/12".</summary>
    private static string Resumo(SessaoFeita s, EntradaMotor e)
    {
        var feitas = s.Series.Where(x => x.Realizada).OrderBy(x => x.Numero).ToList();
        var ex = e.Exercicio;
        var valores = string.Join("/", feitas.Select(x => ex.RepsMin is null && x.TempoSeg is { } t ? $"{t}s" : $"{x.Reps}"));
        var cargas = feitas.Select(x => x.Carga).Distinct().ToList();
        var carga = cargas.Count == 1 && cargas[0] is { } c && c > 0 ? $"{c.ToString("0.##", PtBr)} kg × " : "";
        static string Intervalo(int? min, int? max) => max is null || max == min ? $"{min}" : $"{min}–{max}";
        var faixa = ex.RepsMin is not null ? $" (faixa {Intervalo(ex.RepsMin, ex.RepsMax)})"
            : ex.TempoMinSeg is not null ? $" (alvo {Intervalo(ex.TempoMinSeg, ex.TempoMaxSeg)}s)" : "";
        return $"{carga}{valores}{faixa}";
    }
}
