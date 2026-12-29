import type { SerieExecutada, Sessao } from '../api/tipos';
import type { Degraus } from './degraus';

type Troca = {
  exercicioId: string;
  tipoEquipamento: string;
  semana: number;
  numeroSerie: number;
  /** Sessões do mesociclo ativo: o substituto pode ter carga planejada em outro dia. */
  sessoes: Sessao[];
  ultima: ReadonlyMap<number, SerieExecutada>;
  degraus: Degraus;
};

/** A carga da mesma série; se o substituto tinha menos séries, a da última que existe. */
function daSerie(cargas: [numero: number, kg: number | null][], numeroSerie: number): number | null {
  const comCarga = cargas.filter((c): c is [number, number] => c[1] != null).sort(([a], [b]) => a - b);
  return (comCarga.find(([n]) => n === numeroSerie) ?? comCarga[comCarga.length - 1])?.[1] ?? null;
}

/** RN-015A: peso inicial ao trocar de exercício: planejado na semana, depois a última vez, depois o menor do aparelho. */
export function cargaDaTroca(t: Troca): number | null {
  const planejado = t.sessoes.flatMap((s) => s.exercicios).find((e) => e.exercicioId === t.exercicioId);
  const daSemana = (planejado?.series ?? []).filter((s) => s.semana === t.semana && s.tipo === 'trabalho');
  return daSerie(daSemana.map((s) => [s.numero, s.cargaKg]), t.numeroSerie)
    ?? daSerie([...t.ultima].map(([numero, s]) => [numero, s.cargaKg]), t.numeroSerie)
    ?? t.degraus.menor(t.tipoEquipamento);
}
