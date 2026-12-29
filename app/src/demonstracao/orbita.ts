import type { GestureResponderEvent } from 'react-native';
import { Vector3 } from 'three';

export type Vista = { alvo: Vector3; afastamento: Vector3 };

const RAIO = { min: 0.35, max: 8 };
const POLAR = { min: 0.12, max: 1.62 }; // não passa por baixo do chão
const GIRO_POR_PONTO = 0.008;
const limitar = (v: number, { min, max }: { min: number; max: number }) => Math.min(max, Math.max(min, v));

/** Câmera que gira em volta de um alvo: um dedo gira, dois dedos (ou a roda do mouse) aproximam. */
export class Orbita {
  readonly alvo = new Vector3();
  private raio = 3;
  private azimute = 0;
  private polar = 1.2;
  private ultimo: { x: number; y: number; abertura: number | null } | null = null;

  olhar({ alvo, afastamento }: Vista) {
    this.alvo.copy(alvo);
    this.raio = afastamento.length();
    this.azimute = Math.atan2(afastamento.x, afastamento.z);
    this.polar = Math.acos(afastamento.y / this.raio);
  }

  /** `folga` afasta a câmera em tela estreita, para o corpo inteiro caber. */
  posicao(folga: number, destino: Vector3) {
    return destino.setFromSphericalCoords(this.raio * folga, this.polar, this.azimute).add(this.alvo);
  }

  aproximar(fator: number) {
    this.raio = limitar(this.raio * fator, RAIO);
  }

  soltar() {
    this.ultimo = null;
  }

  arrastar({ nativeEvent: { touches, pageX, pageY } }: GestureResponderEvent) {
    const [a, b] = touches;
    const abertura = a && b ? Math.hypot(a.pageX - b.pageX, a.pageY - b.pageY) : null;
    const { ultimo } = this;
    this.ultimo = { x: pageX, y: pageY, abertura };
    if (!ultimo) return;
    if (abertura && ultimo.abertura) this.aproximar(ultimo.abertura / abertura);
    else if (!abertura && !ultimo.abertura) {
      this.azimute -= (pageX - ultimo.x) * GIRO_POR_PONTO;
      this.polar = limitar(this.polar - (pageY - ultimo.y) * GIRO_POR_PONTO, POLAR);
    }
  }
}
