import { formatarNumero } from '../formato';

// Mesmos limites da API (PerfilAcademia).
const MAXIMO_KG = 9999.99;
const MAXIMO_ITENS = 200;

export type ListaLida = { pesos: number[]; erro: string | null };

/**
 * Lê "5 10 12,5 15" em pesos sem repetição, do menor ao maior. Separa por espaço, linha ou ponto e vírgula;
 * a vírgula colada é decimal, menos em "5,10,15" (mais de uma vírgula), que é claramente uma lista.
 */
export function lerPesos(texto: string): ListaLida {
  const partes = texto
    .split(/[;\s]+/)
    .flatMap((p) => ((p.replace(/,$/, '').match(/,/g)?.length ?? 0) > 1 ? p.split(',') : [p.replace(/^,|,$/g, '')]))
    .filter((p) => p !== '');
  const pesos: number[] = [];
  for (const p of partes) {
    if (!/^\d+([.,]\d{1,2})?$/.test(p)) return { pesos: [], erro: `Não entendi "${p}". Separe os pesos com espaço, por exemplo: 5 10 12,5 15.` };
    const kg = Number(p.replace(',', '.'));
    if (kg <= 0 || kg > MAXIMO_KG) return { pesos: [], erro: `"${p}" não é um peso válido.` };
    pesos.push(kg);
  }
  if (pesos.length === 0) return { pesos: [], erro: 'Escreva pelo menos um peso.' };
  const unicos = [...new Set(pesos)].sort((a, b) => a - b);
  if (unicos.length > MAXIMO_ITENS) return { pesos: [], erro: `São no máximo ${MAXIMO_ITENS} pesos.` };
  return { pesos: unicos, erro: null };
}

/** Sem ponto de milhar, que seria relido como decimal. */
export const escreverPesos = (pesos: number[]) => pesos.map((p) => formatarNumero(p).replace(/\./g, '')).join(' ');
