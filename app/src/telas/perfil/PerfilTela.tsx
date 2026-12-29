import { useEffect } from 'react';
import { Pressable, ScrollView, StyleSheet, Text } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../../App';
import { useDadosTreino } from '../../execucao/DadosTreinoContext';
import { estilos } from '../../tema';
import { SecaoAcademia } from './SecaoAcademia';
import { SecaoPersonal } from './SecaoPersonal';
import { SecaoConsentimento, SecaoDadosPessoais, SecaoEvitados, SecaoPeso, SecaoRestricoes } from './secoes';

/** T12 · Perfil */
export function PerfilTela({ navigation }: NativeStackScreenProps<RotasPrivadas, 'Perfil'>) {
  const insets = useSafeAreaInsets();
  const { recarregar } = useDadosTreino();
  // Incrementos, alertas e substitutos mudam o treino em cache.
  useEffect(() => () => void recarregar(), [recarregar]);
  return (
    <ScrollView
      style={estilos.tela}
      contentContainerStyle={[e.conteudo, { paddingTop: insets.top + 12, paddingBottom: insets.bottom + 24 }]}
      keyboardShouldPersistTaps="handled"
    >
      <Pressable accessibilityRole="button" onPress={() => navigation.goBack()} hitSlop={8} style={e.voltar}>
        <Text style={estilos.link}>‹ Voltar</Text>
      </Pressable>
      <Text style={estilos.titulo}>Perfil</Text>
      <Pressable accessibilityRole="button" onPress={() => navigation.navigate('Conta')} style={e.voltar}>
        <Text style={estilos.link}>Conta, senha e aparelhos ›</Text>
      </Pressable>
      <SecaoDadosPessoais />
      <SecaoAcademia />
      <SecaoEvitados />
      <SecaoConsentimento />
      <SecaoRestricoes />
      <SecaoPeso />
      <SecaoPersonal />
    </ScrollView>
  );
}

const e = StyleSheet.create({ conteudo: { padding: 16, gap: 12 }, voltar: { alignSelf: 'flex-start' } });
