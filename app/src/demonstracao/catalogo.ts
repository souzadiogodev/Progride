import { lerIndice, limparAntigos } from './arquivos';

type Ponto = [number, number, number];
export type VistaDoVideo = { alvo: Ponto; afastamento: Ponto };
export type Animacao = {
  modelo: string;
  musculos: string;
  corpo: string;
  video: string;
  vista: { geral: VistaDoVideo; frente: VistaDoVideo };
};
type Indice = { corpo: string; exercicios: Record<string, Omit<Animacao, 'corpo'>> };

/** null = o exercício ainda não tem animação aprovada. Falha = sem internet e nada guardado (RN-039F). */
export async function obterAnimacao(exercicioId: string): Promise<Animacao | null> {
  const { corpo, exercicios } = (await lerIndice()) as Indice;
  const validos = new Set([corpo, ...Object.values(exercicios).flatMap((x) => [x.modelo, x.musculos])]);
  void limparAntigos(validos).catch(() => undefined); // faxina: não pode atrapalhar a abertura
  const animacao = exercicios[exercicioId.toLowerCase()];
  return animacao ? { ...animacao, corpo } : null;
}
