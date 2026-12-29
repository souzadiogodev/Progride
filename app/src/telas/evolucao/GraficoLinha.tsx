import { useMemo, useState } from 'react';
import { Platform, StyleSheet, Text, View, type GestureResponderEvent } from 'react-native';
import Svg, { Circle, Line, Polyline, Text as Rotulo } from 'react-native-svg';
import { marcasDoEixo, type Ponto } from '../../dominio/evolucao';
import { formatarNumero } from '../../formato';
import { cores } from '../../tema';

type Props = {
  pontos: Ponto[];
  unidade: string;
  /** O que cada ponto vazado quer dizer. */
  legendaVazado?: string;
};

const ALTURA = 200;
const MARGEM = { topo: 12, direita: 14, base: 24, esquerda: 44 };
const RAIO = 4.5;
/** O SVG não herda a fonte do app na web; no celular, sem nome, vale a do sistema. */
const FONTE = Platform.OS === 'web' ? 'system-ui, sans-serif' : undefined;
const diaMes = (d: Date) => d.toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit' });
const completa = (d: Date) => d.toLocaleDateString('pt-BR');

/** Uma medida ao longo do tempo. Tocar ou passar o mouse escolhe o ponto mais próximo; sem toque, vale o último. */
export function GraficoLinha({ pontos, unidade, legendaVazado }: Props) {
  const [largura, setLargura] = useState(0);
  const [chave, setChave] = useState<string | null>(null);

  const { marcas, xy } = useMemo(() => {
    const m = marcasDoEixo(pontos.map((p) => p.valor));
    const inicio = pontos[0].data.getTime();
    const duracao = pontos[pontos.length - 1].data.getTime() - inicio;
    const util = Math.max(largura - MARGEM.esquerda - MARGEM.direita, 1);
    const x = (d: Date) => MARGEM.esquerda + (duracao === 0 ? util / 2 : ((d.getTime() - inicio) / duracao) * util);
    return { marcas: m, xy: pontos.map((p) => ({ x: x(p.data), y: alturaDe(p.valor, m) })) };
  }, [pontos, largura]);

  const indice = Math.max(chave == null ? -1 : pontos.findIndex((p) => p.chave === chave), -1);
  const atual = indice < 0 ? pontos.length - 1 : indice;
  const ponto = pontos[atual];

  const escolher = (x: number) => {
    if (!Number.isFinite(x)) return;
    const perto = xy.reduce((melhor, p, i) => (Math.abs(p.x - x) < Math.abs(xy[melhor].x - x) ? i : melhor), 0);
    setChave(pontos[perto].chave);
  };
  const aoTocar = (ev: GestureResponderEvent) => escolher(ev.nativeEvent.locationX);
  // Só na web: mouse passando por cima. No celular a propriedade é ignorada.
  const mouse = { onPointerMove: (ev: { nativeEvent: { offsetX: number } }) => escolher(ev.nativeEvent.offsetX) } as object;

  return (
    <View style={e.caixa}>
      <Text accessibilityLiveRegion="polite" style={e.leitura}>
        <Text style={e.valor}>{formatarNumero(ponto.valor)} {unidade}</Text>
        {'  '}{completa(ponto.data)}{ponto.vazado && legendaVazado ? ` · ${legendaVazado}` : ''}
      </Text>
      <View
        style={{ height: ALTURA }}
        onLayout={(ev) => setLargura(ev.nativeEvent.layout.width)}
        accessible
        accessibilityLabel={`Gráfico com ${pontos.length} pontos, de ${completa(pontos[0].data)} a ${completa(pontos[pontos.length - 1].data)}. Os valores estão na tabela abaixo.`}
      >
        {largura > 0 && (
          <Svg width={largura} height={ALTURA}>
            {marcas.map((m) => (
              <Line key={m} x1={MARGEM.esquerda} x2={largura - MARGEM.direita} y1={alturaDe(m, marcas)} y2={alturaDe(m, marcas)} stroke={cores.borda} strokeWidth={1} />
            ))}
            {marcas.map((m) => (
              <Rotulo key={`r${m}`} x={MARGEM.esquerda - 8} y={alturaDe(m, marcas) + 4} fill={cores.textoSuave} fontSize={11} fontFamily={FONTE} textAnchor="end">{formatarNumero(m)}</Rotulo>
            ))}
            <Line x1={xy[atual].x} x2={xy[atual].x} y1={MARGEM.topo} y2={ALTURA - MARGEM.base} stroke={cores.textoSuave} strokeWidth={1} opacity={0.5} />
            <Polyline points={xy.map((p) => `${p.x},${p.y}`).join(' ')} fill="none" stroke={cores.primaria} strokeWidth={2} strokeLinejoin="round" strokeLinecap="round" />
            {pontos.map((p, i) => (
              <Circle
                key={p.chave}
                cx={xy[i].x}
                cy={xy[i].y}
                r={i === atual ? RAIO + 1.5 : RAIO}
                fill={p.vazado ? cores.superficie : cores.primaria}
                stroke={p.vazado ? cores.primaria : cores.superficie}
                strokeWidth={2}
              />
            ))}
            {pontos.length > 1 && xy[xy.length - 1].x - xy[0].x > 1 ? (
              <>
                <Rotulo x={xy[0].x} y={ALTURA - 6} fill={cores.textoSuave} fontSize={11} fontFamily={FONTE} textAnchor="start">{diaMes(pontos[0].data)}</Rotulo>
                <Rotulo x={xy[xy.length - 1].x + RAIO} y={ALTURA - 6} fill={cores.textoSuave} fontSize={11} fontFamily={FONTE} textAnchor="end">{diaMes(pontos[pontos.length - 1].data)}</Rotulo>
              </>
            ) : (
              <Rotulo x={xy[0].x} y={ALTURA - 6} fill={cores.textoSuave} fontSize={11} fontFamily={FONTE} textAnchor="middle">{diaMes(pontos[0].data)}</Rotulo>
            )}
          </Svg>
        )}
        {/* Camada lisa por cima: a posição do toque vem sempre em relação ao gráfico inteiro. */}
        <View style={StyleSheet.absoluteFill} onStartShouldSetResponder={() => true} onResponderGrant={aoTocar} onResponderMove={aoTocar} {...mouse} />
      </View>
      {legendaVazado && pontos.some((p) => p.vazado) && <Text style={e.legenda}>○ {legendaVazado}</Text>}
    </View>
  );
}

function alturaDe(valor: number, marcas: number[]) {
  const [min, max] = [marcas[0], marcas[marcas.length - 1]];
  return MARGEM.topo + (1 - (valor - min) / (max - min)) * (ALTURA - MARGEM.topo - MARGEM.base);
}

const e = StyleSheet.create({
  caixa: { backgroundColor: cores.superficie, borderRadius: 16, padding: 12, gap: 8 },
  leitura: { color: cores.textoSuave, fontSize: 14 },
  valor: { color: cores.texto, fontSize: 22, fontWeight: '800' },
  legenda: { color: cores.textoSuave, fontSize: 12 },
});
