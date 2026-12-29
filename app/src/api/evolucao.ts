import { api, ErroApi } from './cliente';
import type { Sensacao } from './tipos';

export type ExercicioTreinado = { exercicioId: string; nome: string; sessoes: number; ultimaEm: string };
export type SerieEvolucao = { numeroSerie: number; cargaKg: number | null; reps: number | null; tempoSeg: number | null; esforcoValor: Sensacao | null };
/** Uma sessão no gráfico (RN-056). Medida que não se aplica ao exercício vem nula. */
export type PontoEvolucao = {
  sessaoExecutadaId: string;
  data: string;
  mesocicloNumero: number;
  semanaNumero: number;
  deload: boolean;
  cargaMaxKg: number | null;
  forcaEstimadaKg: number | null;
  volumeKg: number | null;
  repsMax: number | null;
  tempoMaxSeg: number | null;
  series: SerieEvolucao[];
};
export type EvolucaoExercicio = { exercicioId: string; nome: string; pontos: PontoEvolucao[] };

export const listarTreinados = () => api<ExercicioTreinado[]>('/treino/evolucao');

export type ExercicioDoGrupo = { exercicioId: string; nome: string; series: number; principal: boolean };
export type GrupoTrabalhado = { grupoMuscularId: string; nome: string; series: number; exercicios: ExercicioDoGrupo[] };
/** RN-057: todos os grupos, do mais treinado ao sem treino. */
export type MapaMuscular = { mesocicloNumero: number; semana: number; semanasTotal: number; grupos: GrupoTrabalhado[] };

/** Sem número, a semana de hoje. null quando não há mesociclo ativo. */
export const obterMapaMuscular = (semana: number | null) =>
  ouNada(api<MapaMuscular>(`/treino/evolucao/mapa-muscular${semana == null ? '' : `?semana=${semana}`}`));

async function ouNada<T>(pedido: Promise<T>): Promise<T | null> {
  try {
    return await pedido;
  } catch (e) {
    if (e instanceof ErroApi && e.status === 404) return null;
    throw e;
  }
}

/** Sem pontos quando o exercício ainda não foi feito. */
export async function obterEvolucao(exercicioId: string): Promise<PontoEvolucao[]> {
  return (await ouNada(api<EvolucaoExercicio>(`/treino/evolucao/${encodeURIComponent(exercicioId)}`)))?.pontos ?? [];
}
