import { Pressable, StyleSheet, Text } from 'react-native';
import { cores } from '../../tema';

type Props = { rotulo: string; onPress: () => void; ativo?: boolean; desativado?: boolean };

export function Chip({ rotulo, onPress, ativo, desativado }: Props) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ selected: !!ativo, disabled: !!desativado }}
      disabled={desativado}
      onPress={onPress}
      style={[e.chip, ativo && e.ativo, desativado && { opacity: 0.4 }]}
    >
      <Text style={[e.texto, ativo && { color: cores.textoPrimaria }]}>{rotulo}</Text>
    </Pressable>
  );
}

const e = StyleSheet.create({
  chip: { borderColor: cores.primaria, borderWidth: 1, borderRadius: 999, paddingHorizontal: 12, paddingVertical: 8 },
  ativo: { backgroundColor: cores.primaria },
  texto: { color: cores.texto, fontSize: 13 },
});
