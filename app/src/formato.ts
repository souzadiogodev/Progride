import type { LimiteEsforco, Sensacao } from './api/tipos';

const kg = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 2 });

export const formatarKg = (valor: number | null | undefined) => (valor == null ? '—' : `${kg.format(valor)} kg`);
export const formatarNumero = (valor: number) => kg.format(valor);

const semMilhar = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 2, useGrouping: false });
/** Para campos editáveis: sem ponto de milhar, que seria relido como decimal. */
export const numeroParaCampo = (valor: number) => semMilhar.format(valor);

/** Aceita vírgula ou ponto; vazio/inválido = null. */
export function lerNumero(texto: string): number | null {
  const n = Number(texto.replace(',', '.').trim());
  return texto.trim() === '' || !Number.isFinite(n) ? null : n;
}

export const formatarTempo = (seg: number) => `${Math.floor(seg / 60)}:${String(seg % 60).padStart(2, '0')}`;

export const ROTULO_SENSACAO: Record<Sensacao, string> = { sobrou: 'Sobrou', apertado: 'Apertado', no_talo: 'No talo' };
export const ROTULO_SENSACAO_CURTO: Record<Sensacao, string> = { sobrou: 'sobrou', apertado: 'apert.', no_talo: 'talo' };

// RN-026
export const ROTULO_LIMITE: Record<LimiteEsforco, string> = {
  pode_no_talo: 'Pode ir no talo',
  ultima_no_talo: 'Só a última no talo',
  parar_no_apertado: 'Pare no APERTADO',
};

export function faixa(e: { repsMin: number | null; repsMax: number | null; tempoMinSeg: number | null; tempoMaxSeg: number | null }) {
  if (e.tempoMinSeg != null) return e.tempoMaxSeg && e.tempoMaxSeg !== e.tempoMinSeg ? `${e.tempoMinSeg}–${e.tempoMaxSeg} s` : `${e.tempoMinSeg} s`;
  if (e.repsMin != null) return e.repsMax && e.repsMax !== e.repsMin ? `${e.repsMin}–${e.repsMax} reps` : `${e.repsMin} reps`;
  return '';
}
