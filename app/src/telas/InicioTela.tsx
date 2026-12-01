import { Text, View } from 'react-native';
import { useAuth } from '../auth/AuthContext';
import { API_URL } from '../api/cliente';
import { estilos } from '../tema';
import { Botao } from './Botao';

// Placeholder da tela Hoje (T03) até o M1
export function InicioTela() {
  const { usuario, sair } = useAuth();
  return (
    <View style={[estilos.tela, estilos.conteudo]}>
      <Text style={estilos.titulo}>Olá, {usuario?.nome.split(' ')[0]}!</Text>
      <Text style={estilos.subtitulo}>Você está conectado ao Progride.</Text>
      <Text style={estilos.rotulo}>Servidor: {API_URL}</Text>
      <Botao titulo="Sair" onPress={sair} />
    </View>
  );
}
