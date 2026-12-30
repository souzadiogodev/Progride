import { memo } from 'react';
import Svg, { ClipPath, Defs, Path, Rect } from 'react-native-svg';
import { cores } from '../../tema';
import type { LadoDoCorpo } from './musculosDoCorpo';

const ALTURA = 1448;

type Props = {
  lado: LadoDoCorpo;
  descricao: string;
  cor: (grupoId: string) => string;
  escolhido: string | null;
  aoTocar: (grupoId: string) => void;
};

/** Um lado do corpo, com cada grupo pintado e tocável. Peça sem grupo (mãos, cabeça) fica neutra. */
export const DesenhoCorpo = memo(function DesenhoCorpo({ lado: { formas, quadro }, descricao, cor, escolhido, aoTocar }: Props) {
  const idCorte = (i: number) => `corte-${quadro.x}-${i}`;
  return (
    <Svg viewBox={`${quadro.x} ${quadro.y} ${quadro.largura} ${quadro.altura}`} width="100%" height="100%" accessibilityLabel={descricao}>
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
