import { useEffect, useState } from 'react';
import { Pressable, Text } from 'react-native';
import { cores } from '../../tema';
import { formatarTempo } from '../../formato';

/** Timer de descanso (T04). `fimEm` = instante em ms; null esconde. Toque para pular. */
export function TimerDescanso({ fimEm, aoTerminar }: { fimEm: number | null; aoTerminar: () => void }) {
  const [agora, setAgora] = useState(() => Date.now());

  useEffect(() => {
    if (fimEm == null) return;
    const id = setInterval(() => setAgora(Date.now()), 500);
    return () => clearInterval(id);
  }, [fimEm]);

  const restante = fimEm == null ? 0 : Math.max(0, Math.ceil((fimEm - agora) / 1000));

  useEffect(() => {
    if (fimEm != null && restante === 0) aoTerminar();
  }, [aoTerminar, fimEm, restante]);

  if (fimEm == null || restante === 0) return null;
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel="Pular descanso"
      onPress={aoTerminar}
      style={{ backgroundColor: cores.superficie, borderColor: cores.primaria, borderWidth: 1, borderRadius: 12, padding: 14, alignItems: 'center' }}
    >
      <Text style={{ color: cores.texto, fontSize: 18, fontWeight: '700' }}>⏱ Descanso {formatarTempo(restante)}</Text>
      <Text style={{ color: cores.textoSuave, fontSize: 12 }}>toque para pular</Text>
    </Pressable>
  );
}
