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

/** Sem pontos quando o exercício ainda não foi feito. */
export async function obterEvolucao(exercicioId: string): Promise<PontoEvolucao[]> {
  try {
    return (await api<EvolucaoExercicio>(`/treino/evolucao/${encodeURIComponent(exercicioId)}`)).pontos;
  } catch (e) {
    if (e instanceof ErroApi && e.status === 404) return [];
    throw e;
  }
}
