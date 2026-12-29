import type { PontoEvolucao } from '../api/evolucao';

/** Um valor no tempo, pronto para o gráfico. */
export type Ponto = { chave: string; data: Date; valor: number; /** Deload: aparece vazado e não conta como queda (RN-056). */ vazado?: boolean };

export type Medida = { id: keyof PontoEvolucao & ('forcaEstimadaKg' | 'cargaMaxKg' | 'volumeKg' | 'repsMax' | 'tempoMaxSeg'); rotulo: string; unidade: string; explicacao: string };

const MEDIDAS: Medida[] = [
  { id: 'forcaEstimadaKg', rotulo: 'Força', unidade: 'kg', explicacao: 'Força estimada: quanto você faria em 1 repetição, pela melhor série do dia.' },
  { id: 'cargaMaxKg', rotulo: 'Carga', unidade: 'kg', explicacao: 'O maior peso do dia.' },
  { id: 'volumeKg', rotulo: 'Volume', unidade: 'kg', explicacao: 'Peso × repetições, somando todas as séries do dia.' },
  { id: 'tempoMaxSeg', rotulo: 'Tempo', unidade: 's', explicacao: 'O maior tempo do dia.' },
  { id: 'repsMax', rotulo: 'Repetições', unidade: 'reps', explicacao: 'Mais repetições numa série do dia.' },
];

/** Só as medidas que o exercício tem: prancha mostra tempo; supino, força, carga, volume e repetições. */
export const medidasDe = (pontos: PontoEvolucao[]) => MEDIDAS.filter((m) => pontos.some((p) => p[m.id] != null));

export const serieDa = (pontos: PontoEvolucao[], medida: Medida['id']): Ponto[] =>
  pontos.flatMap((p) => (p[medida] == null ? [] : [{ chave: p.sessaoExecutadaId, data: new Date(p.data), valor: p[medida], vazado: p.deload }]));

/** O maior valor; no empate, a primeira vez em que aconteceu. */
export const recorde = (pontos: Ponto[]): Ponto | null => pontos.reduce<Ponto | null>((r, p) => (r == null || p.valor > r.valor ? p : r), null);

/** Do primeiro ao último treino, sem contar deload. null com menos de dois pontos. */
export function variacao(pontos: Ponto[]): { desde: Date; diferenca: number } | null {
  const contam = pontos.filter((p) => !p.vazado);
  if (contam.length < 2) return null;
  return { desde: contam[0].data, diferenca: Math.round((contam[contam.length - 1].valor - contam[0].valor) * 10) / 10 };
}

/** Eixo com 3 ou 4 marcas em números redondos que cobrem os dados. */
export function marcasDoEixo(valores: number[]): number[] {
  const min = Math.min(...valores);
  const max = Math.max(...valores);
  const bruto = (max - min || Math.abs(max) * 0.1 || 1) / 2;
  const base = 10 ** Math.floor(Math.log10(bruto));
  const passo = ([1, 2, 2.5, 5].find((m) => m * base >= bruto) ?? 10) * base;
  const marcas: number[] = [];
  for (let i = Math.floor(min / passo); marcas.length === 0 || marcas[marcas.length - 1] < max; i++) marcas.push(Math.round(i * passo * 100) / 100);
  return marcas.length > 1 ? marcas : [marcas[0], marcas[0] + passo];
}
