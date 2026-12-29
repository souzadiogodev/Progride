import { Text } from 'react-native';
import { estilos } from '../../tema';

export function VideoReserva(_: { arquivo: string }) {
  return <Text style={[estilos.rotulo, { padding: 24, textAlign: 'center' }]}>Este aparelho não conseguiu abrir a demonstração 3D.</Text>;
}
