import type { Incremento } from '../api/tipos';

// Espelho de Academia.Domain.Degraus para os botões −/+ da execução (RN-011, RN-035B).
// Contas em centésimos de kg (inteiros) para evitar erro de ponto flutuante (ex.: 0,1 + 0,2).

const paraCent = (kg: number) => Math.round(kg * 100);
const paraKg = (cent: number) => cent / 100;

export class Degraus {
  private readonly incremento: number;
  private readonly minimo: number;
  private readonly maximo: number | null;
  private readonly valores: number[] | null;

  constructor(i: Incremento) {
    const valores = i.valoresEspecificos?.length
      ? [...new Set(i.valoresEspecificos.map(paraCent))].sort((a, b) => a - b)
      : null;
    this.valores = valores;
    this.incremento = Math.max(paraCent(i.incrementoKg), 1);
    this.minimo = paraCent(i.cargaMinKg);
    this.maximo = i.cargaMaxKg == null ? null : paraCent(i.cargaMaxKg);
  }

  /**
   * Menor peso de verdade do aparelho; mínimo 0 no perfil quer dizer "não informado".
   * Na barra livre isso é o peso da própria barra: sem ele no perfil, não dá para sugerir (RN-011).
   */
  menor(tipoEquipamento: string): number | null {
    if (tipoEquipamento === 'barra' && this.minimo === 0 && !this.valores) return null;
    return this.minimo > 0 && !this.valores ? paraKg(this.minimo) : this.acima(0);
  }

  /** Próximo peso válido estritamente acima. */
  acima(kg: number): number {
    const c = paraCent(kg);
    if (this.valores) return paraKg(this.valores.find((v) => v > c) ?? this.valores[this.valores.length - 1]);
    const passos = Math.floor((c - this.minimo) / this.incremento) + 1;
    return paraKg(this.limitar(this.minimo + Math.max(passos, 0) * this.incremento));
  }

  /** Peso válido estritamente abaixo. */
  abaixo(kg: number): number {
    const c = paraCent(kg);
    if (this.valores) return paraKg([...this.valores].reverse().find((v) => v < c) ?? this.valores[0]);
    const passos = Math.ceil((c - this.minimo) / this.incremento) - 1;
    return paraKg(this.limitar(this.minimo + Math.max(passos, 0) * this.incremento));
  }

  private limitar(c: number): number {
    if (c < this.minimo) return this.minimo;
    if (this.maximo != null && c > this.maximo)
      return this.minimo + Math.floor((this.maximo - this.minimo) / this.incremento) * this.incremento;
    return c;
  }
}

/** Sem perfil para o equipamento: degrau genérico de 1 kg. */
const PADRAO: Incremento = { tipoEquipamento: 'outro', incrementoKg: 1, cargaMinKg: 0, cargaMaxKg: null, valoresEspecificos: null };

export function degrausPorEquipamento(incrementos: Incremento[]): (tipo: string) => Degraus {
  const mapa = new Map(incrementos.map((i) => [i.tipoEquipamento, new Degraus(i)]));
  const padrao = new Degraus(PADRAO);
  return (tipo) => mapa.get(tipo) ?? padrao;
}
