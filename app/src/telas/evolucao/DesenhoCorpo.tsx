import { memo } from 'react';
import Svg, { ClipPath, Defs, Path, Rect } from 'react-native-svg';
import { cores } from '../../tema';
import type { Forma } from './musculosDoCorpo';

const ALTURA = 1448;
/** Só a parte com desenho: o original tem margem em volta. */
const QUADRO = { x: 44, y: 84, largura: 636, altura: 1272 };

type Props = {
  formas: Forma[];
  /** De frente começa em 0; de costas o desenho fica ao lado, a partir de 724. */
  inicioX: 0 | 724;
  descricao: string;
  cor: (grupoId: string) => string;
  escolhido: string | null;
  aoTocar: (grupoId: string) => void;
};

/** Um lado do corpo, com cada grupo pintado e tocável. Peça sem grupo (mãos, cabeça) fica neutra. */
export const DesenhoCorpo = memo(function DesenhoCorpo({ formas, inicioX, descricao, cor, escolhido, aoTocar }: Props) {
  const idCorte = (i: number) => `corte-${inicioX}-${i}`;
  return (
    <Svg viewBox={`${inicioX + QUADRO.x} ${QUADRO.y} ${QUADRO.largura} ${QUADRO.altura}`} width="100%" height="100%" accessibilityLabel={descricao}>
      <Defs>
        {formas.map((f, i) => f.faixa && (
          <ClipPath key={i} id={idCorte(i)}><Rect x={f.faixa[0]} y={0} width={f.faixa[1] - f.faixa[0]} height={ALTURA} /></ClipPath>
        ))}
      </Defs>
      {formas.map(({ d, grupoId, faixa }, i) => (
        <Path
          key={i}
          d={d}
          clipPath={faixa ? `url(#${idCorte(i)})` : undefined}
          fill={grupoId ? cor(grupoId) : cores.borda}
          stroke={grupoId && grupoId === escolhido ? cores.texto : 'none'}
          strokeWidth={5}
          onPress={grupoId ? () => aoTocar(grupoId) : undefined}
        />
      ))}
    </Svg>
  );
});
