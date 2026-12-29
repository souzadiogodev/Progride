import { useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { concluirOnboarding } from '../../api/perfil';
import { useAuth } from '../../auth/AuthContext';
import { estilos } from '../../tema';
import { Botao } from '../Botao';
import { SecaoAcademia } from './SecaoAcademia';
import { SecaoConsentimento, SecaoDadosPessoais, SecaoEvitados, SecaoPeso, SecaoRestricoes } from './secoes';

/** T02: passos curtos. O consentimento pode ser recusado; sem ele, os dados de saúde não são pedidos (RN-003). */
export function OnboardingTela() {
  const insets = useSafeAreaInsets();
  const { usuario, atualizarUsuario } = useAuth();
  const [passo, setPasso] = useState(0);

  const avancar = () => setPasso((p) => p + 1);

  const passos = [
    <SecaoConsentimento key="consentimento" />,
    <SecaoDadosPessoais key="dados" aoSalvar={avancar} />,
    <SecaoAcademia key="academia" aoSalvar={avancar} />,
    <SecaoEvitados key="evitados" />,
    ...(usuario?.consentiuSaude ? [<SecaoRestricoes key="restricoes" />, <SecaoPeso key="peso" />] : []),
  ];
  /** Dados e academia têm o próprio "Salvar e continuar". */
  const salvaNaSecao = passo === 1 || passo === 2;
  const ultimo = passo >= passos.length - 1;

  const terminar = () => {
    // Sem conexão, o app abre assim mesmo e pergunta de novo no próximo login.
    concluirOnboarding().catch(() => {});
    atualizarUsuario({ onboardingConcluido: true });
  };

  return (
    <ScrollView
      style={estilos.tela}
      contentContainerStyle={[e.conteudo, { paddingTop: insets.top + 20, paddingBottom: insets.bottom + 24 }]}
      keyboardShouldPersistTaps="handled"
    >
      <Text style={estilos.titulo}>Vamos ajustar o app a você</Text>
      <Text style={estilos.rotulo}>Passo {passo + 1} de {passos.length}. Dá para mudar tudo depois, no Perfil.</Text>
      {passos[passo]}
      {salvaNaSecao ? (
        <Pressable accessibilityRole="button" onPress={avancar} style={e.pularPasso}>
          <Text style={estilos.link}>Pular este passo</Text>
        </Pressable>
      ) : (
        <Botao titulo={ultimo ? 'Concluir' : 'Continuar'} onPress={ultimo ? terminar : avancar} />
      )}
      <View style={e.rodape}>
        {passo > 0 ? (
          <Pressable accessibilityRole="button" onPress={() => setPasso(passo - 1)}><Text style={estilos.link}>Voltar</Text></Pressable>
        ) : <View />}
        {!ultimo && <Pressable accessibilityRole="button" onPress={terminar}><Text style={estilos.link}>Pular tudo</Text></Pressable>}
      </View>
    </ScrollView>
  );
}

const e = StyleSheet.create({
  conteudo: { padding: 16, gap: 12 },
  pularPasso: { alignSelf: 'center' },
  rodape: { flexDirection: 'row', justifyContent: 'space-between' },
});
