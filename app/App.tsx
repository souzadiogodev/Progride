import { ActivityIndicator, View } from 'react-native';
import { DarkTheme, NavigationContainer } from '@react-navigation/native';
import { createNativeStackNavigator } from '@react-navigation/native-stack';
import { StatusBar } from 'expo-status-bar';
import { AuthProvider, useAuth } from './src/auth/AuthContext';
import { LoginTela } from './src/telas/LoginTela';
import { CadastroTela } from './src/telas/CadastroTela';
import { InicioTela } from './src/telas/InicioTela';
import { cores } from './src/tema';

export type RotasPublicas = { Login: undefined; Cadastro: undefined };
export type RotasPrivadas = { Inicio: undefined };

const Publica = createNativeStackNavigator<RotasPublicas>();
const Privada = createNativeStackNavigator<RotasPrivadas>();

const tema = {
  ...DarkTheme,
  colors: { ...DarkTheme.colors, background: cores.fundo, card: cores.fundo, primary: cores.primaria },
};

function Rotas() {
  const { carregando, usuario } = useAuth();

  if (carregando) {
    return (
      <View style={{ flex: 1, alignItems: 'center', justifyContent: 'center', backgroundColor: cores.fundo }}>
        <ActivityIndicator color={cores.primaria} />
      </View>
    );
  }

  return usuario ? (
    <Privada.Navigator screenOptions={{ headerShown: false }}>
      <Privada.Screen name="Inicio" component={InicioTela} />
    </Privada.Navigator>
  ) : (
    <Publica.Navigator>
      <Publica.Screen name="Login" component={LoginTela} options={{ headerShown: false }} />
      <Publica.Screen name="Cadastro" component={CadastroTela} options={{ title: 'Criar conta' }} />
    </Publica.Navigator>
  );
}

export default function App() {
  return (
    <AuthProvider>
      <NavigationContainer theme={tema}>
        <StatusBar style="light" />
        <Rotas />
      </NavigationContainer>
    </AuthProvider>
  );
}
