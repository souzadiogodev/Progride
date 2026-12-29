import { useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../../App';
import { listarTreinados } from '../../api/evolucao';
import { cores, estilos } from '../../tema';
import { Chip } from '../comum/Chip';
import { usePedido } from '../perfil/usePedido';
import { Corpo } from './Corpo';
import { Musculos } from './Musculos';

type Props = NativeStackScreenProps<RotasPrivadas, 'Evolucao'>;

/** T10 · Evolução: por exercício (RN-056), por músculo (RN-057) e do corpo (RN-054). */
export function EvolucaoTela({ navigation }: Props) {
  const insets = useSafeAreaInsets();
  const [aba, setAba] = useState<'exercicios' | 'musculos' | 'corpo'>('exercicios');

  return (
    <View style={[estilos.tela, { paddingTop: insets.top }]}>
      <Pressable accessibilityRole="button" onPress={() => navigation.goBack()} style={e.voltar} hitSlop={8}>
        <Text style={estilos.link}>‹ Voltar</Text>
      </Pressable>
      <ScrollView contentContainerStyle={[e.conteudo, { paddingBottom: insets.bottom + 24 }]} keyboardShouldPersistTaps="handled">
        <Text accessibilityRole="header" style={e.titulo}>Evolução</Text>
        <View style={e.linha}>
          <Chip rotulo="Exercícios" ativo={aba === 'exercicios'} onPress={() => setAba('exercicios')} />
          <Chip rotulo="Músculos" ativo={aba === 'musculos'} onPress={() => setAba('musculos')} />
          <Chip rotulo="Corpo" ativo={aba === 'corpo'} onPress={() => setAba('corpo')} />
        </View>
        {aba === 'exercicios' && <Exercicios abrir={(exercicioId, nome) => navigation.navigate('EvolucaoExercicio', { exercicioId, nome })} />}
        {aba === 'musculos' && <Musculos />}
        {aba === 'corpo' && <Corpo />}
      </ScrollView>
    </View>
  );
}

function Exercicios({ abrir }: { abrir: (exercicioId: string, nome: string) => void }) {
  const { valor, erro } = usePedido(listarTreinados);
  if (erro) return <Text style={estilos.erro}>{erro}</Text>;
  if (!valor) return <ActivityIndicator color={cores.primaria} />;
  if (valor.length === 0) return <Text style={estilos.subtitulo}>Nenhum exercício registrado ainda. Faça o primeiro treino para ver a evolução.</Text>;
  return valor.map((x) => (
    <Pressable key={x.exercicioId} accessibilityRole="button" style={e.item} onPress={() => abrir(x.exercicioId, x.nome)}>
      <View style={{ flex: 1 }}>
        <Text style={e.nome}>{x.nome}</Text>
        <Text style={e.nota}>
          {x.sessoes} {x.sessoes === 1 ? 'treino' : 'treinos'} · último em {new Date(x.ultimaEm).toLocaleDateString('pt-BR')}
        </Text>
        {x.estagnado && <Text style={e.aviso}>sem melhorar há 3 treinos ou mais</Text>}
      </View>
      <Text style={e.seta}>›</Text>
    </Pressable>
  ));
}

const e = StyleSheet.create({
  voltar: { alignSelf: 'flex-start', paddingHorizontal: 4 },
  conteudo: { padding: 16, paddingTop: 0, gap: 12 },
  titulo: { color: cores.texto, fontSize: 28, fontWeight: '800' },
  linha: { flexDirection: 'row', gap: 8 },
  item: { flexDirection: 'row', alignItems: 'center', backgroundColor: cores.superficie, borderRadius: 14, padding: 14 },
  nome: { color: cores.texto, fontSize: 16, fontWeight: '700' },
  nota: { color: cores.textoSuave, fontSize: 13 },
  aviso: { color: cores.aviso, fontSize: 13 },
  seta: { color: cores.textoSuave, fontSize: 22 },
});
