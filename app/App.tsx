import { ActivityIndicator, View } from 'react-native';
import { DarkTheme, NavigationContainer } from '@react-navigation/native';
import { createNativeStackNavigator } from '@react-navigation/native-stack';
import { StatusBar } from 'expo-status-bar';
import { AuthProvider, useAuth } from './src/auth/AuthContext';
import { LoginTela } from './src/telas/LoginTela';
import { CadastroTela } from './src/telas/CadastroTela';
import { HojeTela } from './src/telas/HojeTela';
import { TreinoTela } from './src/telas/treino/TreinoTela';
import { DemonstracaoTela } from './src/telas/treino/DemonstracaoTela';
import { ResumoTela } from './src/telas/treino/ResumoTela';
import { RevisaoProgressaoTela } from './src/telas/progressao/RevisaoProgressaoTela';
import { MesocicloTela } from './src/telas/mesociclo/MesocicloTela';
import { EditorMesocicloTela } from './src/telas/mesociclo/EditorMesocicloTela';
import { EvolucaoTela } from './src/telas/evolucao/EvolucaoTela';
import { EvolucaoExercicioTela } from './src/telas/evolucao/EvolucaoExercicioTela';
import { OnboardingTela } from './src/telas/perfil/OnboardingTela';
import { ContaTela } from './src/telas/perfil/ContaTela';
import { PerfilTela } from './src/telas/perfil/PerfilTela';
import { DadosTreinoProvider } from './src/execucao/DadosTreinoContext';
import { cores } from './src/tema';

export type RotasPublicas = { Login: undefined; Cadastro: undefined };
export type RotasPrivadas = {
  Hoje: undefined;
  Perfil: undefined;
  Conta: undefined;
  Treino: { sessaoId: string; semana: number };
  /** T05: demonstração 3D do exercício em uso. */
  Demonstracao: { exercicioId: string; nome: string };
  /** T10 */
  Evolucao: undefined;
  EvolucaoExercicio: { exercicioId: string; nome: string };
  Resumo: { sessaoExecutadaId: string; sessaoId: string };
  Mesociclo: { id?: string } | undefined;
  /** mesocicloId = editar; copiarDe = novo a partir de outro; nenhum = novo vazio. */
  EditorMesociclo: { mesocicloId?: string; copiarDe?: string; numero?: number; avisos?: string[] };
  /** T09: sem parâmetros, a próxima semana a revisar (RN-049G). */
  RevisaoProgressao: { mesocicloId?: string; semana?: number } | undefined;
};

const Publica = createNativeStackNavigator<RotasPublicas>();
const Inicial = createNativeStackNavigator<{ Onboarding: undefined }>();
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

  // T02: só na primeira vez (contas lembradas de versões antigas não têm o campo e seguem direto)
  if (usuario?.onboardingConcluido === false) {
    return (
      <Inicial.Navigator screenOptions={{ headerShown: false }}>
        <Inicial.Screen name="Onboarding" component={OnboardingTela} />
      </Inicial.Navigator>
    );
  }

  return usuario ? (
    <DadosTreinoProvider>
      <Privada.Navigator screenOptions={{ headerShown: false }}>
        <Privada.Screen name="Hoje" component={HojeTela} />
        <Privada.Screen name="Perfil" component={PerfilTela} />
        <Privada.Screen name="Conta" component={ContaTela} />
        <Privada.Screen name="Treino" component={TreinoTela} />
        <Privada.Screen name="Demonstracao" component={DemonstracaoTela} />
        <Privada.Screen name="Resumo" component={ResumoTela} options={{ gestureEnabled: false }} />
        <Privada.Screen name="Evolucao" component={EvolucaoTela} />
        <Privada.Screen name="EvolucaoExercicio" component={EvolucaoExercicioTela} />
        <Privada.Screen name="Mesociclo" component={MesocicloTela} />
        <Privada.Screen name="EditorMesociclo" component={EditorMesocicloTela} />
        <Privada.Screen name="RevisaoProgressao" component={RevisaoProgressaoTela} />
      </Privada.Navigator>
    </DadosTreinoProvider>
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
