import { memo, useEffect, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { formatarTempo } from '../../formato';
import { cores } from '../../tema';

type Props = {
  alvoMinSeg: number | null;
  alvoMaxSeg: number | null;
  /** Segundos decorridos, a cada segundo: salvar sem parar o cronômetro grava o tempo real. */
  aoContar: (segundos: number) => void;
};

const INTERVALO_MS = 250;

/**
 * T04 / RN-013: cronômetro para exercícios por tempo (ex.: prancha).
 * Usa o relógio do sistema (início guardado), então não atrasa se o app ficar em segundo plano.
 */
export const Cronometro = memo(function Cronometro({ alvoMinSeg, alvoMaxSeg, aoContar }: Props) {
  const [inicio, setInicio] = useState<number | null>(null);
  const [agora, setAgora] = useState(() => Date.now());

  useEffect(() => {
    if (inicio == null) return;
    const id = setInterval(() => setAgora(Date.now()), INTERVALO_MS);
    return () => clearInterval(id);
  }, [inicio]);

  const decorrido = inicio == null ? 0 : Math.max(0, Math.floor((agora - inicio) / 1000));
  useEffect(() => {
    if (inicio != null) aoContar(decorrido);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- só quando o segundo muda
  }, [decorrido, inicio]);

  const naFaixa = alvoMinSeg != null && decorrido >= alvoMinSeg;
  const passou = alvoMaxSeg != null && decorrido > alvoMaxSeg;

  const alternar = () => {
    if (inicio == null) {
      const t = Date.now();
      setInicio(t);
      setAgora(t);
      return;
    }
    aoContar(Math.max(0, Math.floor((Date.now() - inicio) / 1000)));
    setInicio(null);
  };

  const cor = passou ? '#FBBF24' : naFaixa ? cores.primaria : cores.texto;

  return (
    <View style={e.linha}>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={inicio == null ? 'Iniciar cronômetro' : 'Parar cronômetro'}
        style={[e.botao, inicio != null && e.botaoParar]}
        onPress={alternar}
      >
        <Text style={e.botaoTexto}>{inicio == null ? '▶ Iniciar' : '■ Parar'}</Text>
      </Pressable>
      {inicio != null && (
        <Text accessibilityLiveRegion="polite" style={[e.tempo, { color: cor }]}>
          {formatarTempo(decorrido)}
        </Text>
      )}
      {inicio != null && naFaixa && <Text style={[e.dica, { color: cor }]}>{passou ? 'acima do alvo' : 'no alvo ✓'}</Text>}
    </View>
  );
});

const e = StyleSheet.create({
  linha: { flexDirection: 'row', alignItems: 'center', gap: 12 },
  botao: { backgroundColor: cores.superficie, borderColor: cores.primaria, borderWidth: 1, borderRadius: 10, paddingHorizontal: 14, minHeight: 44, justifyContent: 'center' },
  botaoParar: { borderColor: cores.erro },
  botaoTexto: { color: cores.texto, fontWeight: '600' },
  tempo: { fontSize: 26, fontWeight: '700', fontVariant: ['tabular-nums'] },
  dica: { fontSize: 13 },
});
