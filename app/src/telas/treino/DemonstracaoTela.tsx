import { Component, lazy, Suspense, useCallback, useEffect, useState, type ReactNode } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, View } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../../App';
import { obterAnimacao, type Animacao } from '../../demonstracao/catalogo';
import type { NomeVista } from '../../demonstracao/modelo';
import { VideoReserva } from '../../demonstracao/video';
import { cores, estilos } from '../../tema';
import { Botao } from '../Botao';
import { Chip } from '../comum/Chip';

type Props = NativeStackScreenProps<RotasPrivadas, 'Demonstracao'>;
type Estado = { tipo: 'carregando' | 'semAnimacao' | 'semInternet' } | { tipo: 'pronta' | 'soVideo'; animacao: Animacao };

const Cena = lazy(() => import('../../demonstracao/Cena'));

const VISTAS: [NomeVista, string][] = [
  ['geral', 'Geral'], ['frente', 'Frente'], ['lado', 'Lado'], ['costas', 'Costas'], ['pegada', 'Pegada'], ['pes', 'Pés'],
];
const VELOCIDADES: [number, string][] = [[0, 'Pausa'], [0.5, '0,5×'], [1, '1×']];

/** T05 · Demonstração 3D do exercício (RN-096, RN-096A). */
export function DemonstracaoTela({ route, navigation }: Props) {
  const insets = useSafeAreaInsets();
  const { exercicioId, nome } = route.params;
  const [estado, setEstado] = useState<Estado>({ tipo: 'carregando' });
  const [vista, setVista] = useState<{ nome: NomeVista; vez: number }>({ nome: 'geral', vez: 0 });
  const [velocidade, setVelocidade] = useState(1);
  const [musculos, setMusculos] = useState(true);

  const carregar = useCallback(async () => {
    setEstado({ tipo: 'carregando' });
    try {
      const animacao = await obterAnimacao(exercicioId);
      setEstado(animacao ? { tipo: 'pronta', animacao } : { tipo: 'semAnimacao' });
    } catch {
      setEstado({ tipo: 'semInternet' });
    }
  }, [exercicioId]);
  useEffect(() => { void carregar(); }, [carregar]);

  const semInternet = useCallback(() => setEstado({ tipo: 'semInternet' }), []);
  const usarVideo = useCallback(() => setEstado((s) => (s.tipo === 'pronta' ? { ...s, tipo: 'soVideo' } : s)), []);

  return (
    <View style={[estilos.tela, { paddingTop: insets.top, paddingBottom: insets.bottom }]}>
      <View style={e.topo}>
        <Pressable accessibilityRole="button" onPress={() => navigation.goBack()} hitSlop={8}>
          <Text style={estilos.link}>‹ Voltar</Text>
        </Pressable>
        <Text accessibilityRole="header" style={e.nome} numberOfLines={2}>{nome}</Text>
      </View>

      <View style={e.palco}>
        {estado.tipo === 'carregando' && <Carregando />}
        {estado.tipo === 'semAnimacao' && <Text style={e.aviso}>Este exercício ainda não tem demonstração 3D.</Text>}
        {estado.tipo === 'semInternet' && (
          <View style={e.falha}>
            <Text style={e.aviso}>A demonstração 3D precisa de internet.</Text>
            <Botao titulo="Tentar de novo" onPress={() => void carregar()} />
          </View>
        )}
        {estado.tipo === 'soVideo' && <VideoReserva arquivo={estado.animacao.video} />}
        {estado.tipo === 'pronta' && (
          <SeFalhar3D aoFalhar={usarVideo}>
            <Suspense fallback={<Carregando />}>
              <Cena animacao={estado.animacao} vista={vista} velocidade={velocidade} musculos={musculos} aoFalhar={semInternet} />
            </Suspense>
          </SeFalhar3D>
        )}
      </View>

      {estado.tipo === 'pronta' && (
        <View style={e.controles}>
          <View style={[e.linha, e.vistas]}>
            {VISTAS.map(([v, rotulo]) => (
              <Chip key={v} rotulo={rotulo} ativo={vista.nome === v} onPress={() => setVista((a) => ({ nome: v, vez: a.vez + 1 }))} />
            ))}
          </View>
          <View style={e.linha}>
            {VELOCIDADES.map(([v, rotulo]) => <Chip key={v} rotulo={rotulo} ativo={velocidade === v} onPress={() => setVelocidade(v)} />)}
            <Chip rotulo="Músculos" ativo={musculos} onPress={() => setMusculos((m) => !m)} />
          </View>
          {/* Apagada, mas no lugar: sumir mudaria o tamanho da cena. */}
          <Text style={[e.legenda, !musculos && { opacity: 0 }]} aria-hidden={!musculos}>
            <Text style={{ color: '#FF6A45' }}>● principal</Text>{'   '}<Text style={{ color: '#F0A040' }}>● secundário</Text>
          </Text>
        </View>
      )}
    </View>
  );
}

const Carregando = () => <ActivityIndicator accessibilityLabel="Carregando a demonstração" color={cores.primaria} />;

/** Aparelho sem 3D não pode derrubar o app no meio do treino: troca pelo vídeo. */
class SeFalhar3D extends Component<{ aoFalhar: () => void; children: ReactNode }, { falhou: boolean }> {
  state = { falhou: false };
  static getDerivedStateFromError = () => ({ falhou: true });
  componentDidCatch() { this.props.aoFalhar(); }
  render() { return this.state.falhou ? null : this.props.children; }
}

const e = StyleSheet.create({
  topo: { flexDirection: 'row', alignItems: 'center', paddingRight: 16 },
  nome: { flex: 1, color: cores.texto, fontSize: 18, fontWeight: '800' },
  palco: { flex: 1, justifyContent: 'center', backgroundColor: '#0B0C0F' },
  aviso: { color: cores.textoSuave, fontSize: 15, textAlign: 'center' },
  falha: { padding: 24, gap: 8 },
  controles: { padding: 12, gap: 10 },
  linha: { flexDirection: 'row', flexWrap: 'wrap', gap: 8, justifyContent: 'center' },
  vistas: { alignSelf: 'center', maxWidth: 270 }, // em duas linhas, sem deixar um botão sozinho
  legenda: { textAlign: 'center', fontSize: 13 },
});
