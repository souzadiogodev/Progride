using Catalogo.Application;
using Treino.Domain;

namespace Treino.Application;

public record ExercicioDoGrupoDto(Guid ExercicioId, string Nome, decimal Series, bool Principal);
public record GrupoTrabalhadoDto(Guid GrupoMuscularId, string Nome, decimal Series, IReadOnlyList<ExercicioDoGrupoDto> Exercicios);

/// <summary>Todos os grupos do catálogo, inclusive os sem treino (Series = 0).</summary>
public record MapaMuscularDto(int MesocicloNumero, int Semana, int SemanasTotal, IReadOnlyList<GrupoTrabalhadoDto> Grupos);

/// <summary>T10: séries por músculo numa semana do mesociclo ativo (RN-057).</summary>
public class ServicoMapaMuscular(IRepositorioEvolucao evolucao, IRepositorioMesociclos mesociclos, IConsultaCatalogo catalogo, TimeProvider relogio)
{
    /// <summary>
    /// Sem <paramref name="semana"/>, vale a de hoje (ou a mais próxima do mesociclo).
    /// Null quando não há mesociclo ativo ou a semana não existe nele.
    /// </summary>
    public async Task<MapaMuscularDto?> DaSemanaAsync(Guid clienteId, int? semana, CancellationToken ct)
    {
        if (await mesociclos.AtivoAsync(clienteId, ct) is not { } meso) return null;
        var numero = semana ?? SemanaMaisProxima(meso);
        if (numero < 1 || numero > meso.SemanasTotal) return null;

        var feitas = await evolucao.SeriesDaSemanaAsync(clienteId, meso.Id, numero, ct);
        var exercicios = await catalogo.ObterAsync(feitas.Select(f => f.ExercicioId), ct);
        var porGrupo = SeriesPorGrupo.Calcular(feitas
            .Where(f => exercicios.ContainsKey(f.ExercicioId))
            .Select(f => new ExercicioDaSemana(f.ExercicioId, f.Series, Ids(exercicios[f.ExercicioId].Principais), Ids(exercicios[f.ExercicioId].Secundarios))));

        var grupos = (await catalogo.GruposAsync(ct)).Select(g =>
        {
            var partes = porGrupo.GetValueOrDefault(g.Id) ?? [];
            return new GrupoTrabalhadoDto(g.Id, g.Nome, partes.Sum(p => p.Series),
                partes.Select(p => new ExercicioDoGrupoDto(p.ExercicioId, exercicios[p.ExercicioId].Nome, p.Series, p.Principal)).ToList());
        });
        return new MapaMuscularDto(meso.Numero, numero, meso.SemanasTotal, grupos.OrderByDescending(g => g.Series).ThenBy(g => g.Nome).ToList());
    }

    private int SemanaMaisProxima(Mesociclo m)
    {
        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);
        return m.SemanaEm(hoje) ?? (hoje < m.DataInicio ? 1 : m.SemanasTotal);
    }

    private static List<Guid> Ids(IEnumerable<GrupoMuscularDto> grupos) => grupos.Select(g => g.Id).ToList();
}
