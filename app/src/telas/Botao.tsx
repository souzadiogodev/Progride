import { ActivityIndicator, Pressable, Text } from 'react-native';
import { cores, estilos } from '../tema';

export function Botao({ titulo, onPress, carregando }: { titulo: string; onPress: () => void; carregando?: boolean }) {
  return (
    <Pressable
      accessibilityRole="button"
      disabled={carregando}
      onPress={onPress}
      style={({ pressed }) => [estilos.botao, { opacity: pressed || carregando ? 0.7 : 1 }]}
    >
      {carregando ? <ActivityIndicator color={cores.textoPrimaria} /> : <Text style={estilos.botaoTexto}>{titulo}</Text>}
    </Pressable>
  );
}
