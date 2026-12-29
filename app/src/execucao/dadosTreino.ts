import { buscarExecucoesRecentes, buscarMesocicloAtivo, buscarPerfilAcademia } from '../api/treino';
import { foiFeita, type Incremento, type Mesociclo, type SerieExecutada, type Sessao, type SessaoComSeries, type SessaoExecutada } from '../api/tipos';
import { armazem } from './armazem';

// RN-039E: o mesociclo ativo e o histórico recente ficam em cache para o treino funcionar sem internet.

const CHAVE_CACHE = 'dados-treino';
const DIAS_HISTORICO = 45;

export type DadosTreino = {
  mesociclo: Mesociclo | null;
  incrementos: Incremento[];
  recentes: SessaoComSeries[];
  /** true = veio do cache porque a API não respondeu. */
  doCache: boolean;
};

export async function carregarDadosTreino(): Promise<DadosTreino> {
  try {
    const [mesociclo, perfil, recentes] = await Promise.all([
      buscarMesocicloAtivo(),
      buscarPerfilAcademia(),
      buscarExecucoesRecentes(DIAS_HISTORICO),
    ]);
    const dados: DadosTreino = { mesociclo, incrementos: perfil.incrementos, recentes, doCache: false };
    await armazem.gravarCache(CHAVE_CACHE, dados);
    return dados;
  } catch (e) {
    const cache = await armazem.lerCache<DadosTreino>(CHAVE_CACHE);
    if (cache) return { ...cache, doCache: true };
    throw e;
  }
}

/**
 * Semana de hoje (1..total) pela data de início; null antes de começar ou depois de terminar.
 * Calculada no aparelho: o valor do servidor envelhece com o app aberto ou sem conexão.
 */
export function semanaEm(m: Pick<Mesociclo, 'dataInicio' | 'semanasTotal'>, hoje: Date): number | null {
  const [ano, mes, dia] = m.dataInicio.split('-').map(Number);
  const dias = Math.round((Date.UTC(hoje.getFullYear(), hoje.getMonth(), hoje.getDate()) - Date.UTC(ano, mes - 1, dia)) / 86_400_000);
  const semana = Math.floor(dias / 7) + 1;
  return dias >= 0 && semana <= m.semanasTotal ? semana : null;
}

/** Dia ISO: 1 = segunda … 7 = domingo (RN-023). */
export const diaDaSemana = (d: Date) => ((d.getDay() + 6) % 7) + 1;

/** Sessões da semana já concluídas ou encerradas parcialmente, no servidor ou só neste aparelho. */
export function sessoesFeitasNaSemana(recentes: SessaoComSeries[], locais: SessaoExecutada[], mesociclo: Mesociclo, semana: number): Set<string> {
  const ids = new Set(mesociclo.sessoes.map((s) => s.id));
  return new Set(
    [...recentes.map((r) => r.sessao), ...locais]
      .filter((s) => s.semanaNumero === semana && ids.has(s.sessaoId) && foiFeita(s))
      .map((s) => s.sessaoId),
  );
}

/** Sessão sugerida para hoje: a do dia da semana; se já feita ou não houver, a próxima pendente (RN-023). */
export function sessaoDoDia(mesociclo: Mesociclo, feitas: Set<string>, hoje: Date): Sessao | null {
  const dia = diaDaSemana(hoje);
  const doDia = mesociclo.sessoes.find((s) => s.diaSemanaSugerido === dia && !feitas.has(s.id));
  return doDia ?? mesociclo.sessoes.find((s) => !feitas.has(s.id)) ?? null;
}

/**
 * "Última vez" (T04): séries realizadas do exercício na sessão mais recente em que ele apareceu,
 * indexadas pelo número da série. Ignora a sessão em andamento.
 */
export function ultimaVez(
  recentes: SessaoComSeries[],
  exercicioId: string,
  ignorarSessaoExecutadaId?: string,
): Map<number, SerieExecutada> {
  const mapa = new Map<number, SerieExecutada>();
  const ordenadas = [...recentes].sort((a, b) => b.sessao.iniciadaEm.localeCompare(a.sessao.iniciadaEm));
  for (const r of ordenadas) {
    if (r.sessao.id === ignorarSessaoExecutadaId) continue;
    const series = r.series.filter((s) => s.exercicioId === exercicioId && s.status === 'realizada');
    if (series.length === 0) continue;
    for (const s of series) mapa.set(s.numeroSerie, s);
    break;
  }
  return mapa;
}
