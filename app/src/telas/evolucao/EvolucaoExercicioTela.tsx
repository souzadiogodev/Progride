import { useCallback, useMemo, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../../App';
import { obterEvolucao, type PontoEvolucao, type SerieEvolucao } from '../../api/evolucao';
import { medidasDe, recorde, serieDa, variacao, type Medida } from '../../dominio/evolucao';
import { formatarNumero } from '../../formato';
import { cores, estilos } from '../../tema';
import { Chip } from '../comum/Chip';
import { usePedido } from '../perfil/usePedido';
import { GraficoLinha } from './GraficoLinha';

type Props = NativeStackScreenProps<RotasPrivadas, 'EvolucaoExercicio'>;

const dia = (d: Date) => d.toLocaleDateString('pt-BR');
const comSinal = (n: number) => `${n > 0 ? '+' : '−'}${formatarNumero(Math.abs(n))}`;

const textoSerie = (s: SerieEvolucao) => {
  if (s.tempoSeg != null) return `${s.tempoSeg} s`;
  return s.cargaKg ? `${formatarNumero(s.cargaKg)}×${s.reps ?? 0}` : `${s.reps ?? 0} reps`;
};

/** T10 · Evolução de um exercício, atravessando os mesociclos (RN-056). */
export function EvolucaoExercicioTela({ route, navigation }: Props) {
  const insets = useSafeAreaInsets();
  const { exercicioId, nome } = route.params;
  const { valor, erro } = usePedido(useCallback(async () => ({ evolucao: await obterEvolucao(exercicioId) }), [exercicioId]));
  const evolucao = valor?.evolucao;

  return (
    <View style={[estilos.tela, { paddingTop: insets.top }]}>
      <Pressable accessibilityRole="button" onPress={() => navigation.goBack()} style={e.voltar} hitSlop={8}>
        <Text style={estilos.link}>‹ Voltar</Text>
      </Pressable>
      <ScrollView contentContainerStyle={[e.conteudo, { paddingBottom: insets.bottom + 24 }]}>
        <Text accessibilityRole="header" style={e.titulo}>{nome}</Text>
        {erro && <Text style={estilos.erro}>{erro}</Text>}
        {!valor && !erro && <ActivityIndicator color={cores.primaria} />}
        {valor && !evolucao && <Text style={estilos.subtitulo}>Você ainda não registrou este exercício. Depois do primeiro treino, a evolução aparece aqui.</Text>}
        {evolucao?.estagnado && <Text style={e.aviso}>Sem melhorar há 3 treinos ou mais. Vale rever descanso, técnica ou trocar por uma variação.</Text>}
        {evolucao && <Conteudo pontos={evolucao.pontos} />}
      </ScrollView>
    </View>
  );
}

function Conteudo({ pontos }: { pontos: PontoEvolucao[] }) {
  const medidas = useMemo(() => medidasDe(pontos), [pontos]);
  const [escolhida, setEscolhida] = useState<Medida['id'] | null>(null);
  const medida = medidas.find((m) => m.id === escolhida) ?? medidas[0];
  const serie = useMemo(() => (medida ? serieDa(pontos, medida.id) : []), [pontos, medida]);
  const mudanca = variacao(serie);

  return (
    <>
      {medida && (
        <>
          <View style={e.linha}>
            {medidas.map((m) => <Chip key={m.id} rotulo={m.rotulo} ativo={m.id === medida.id} onPress={() => setEscolhida(m.id)} />)}
          </View>
          <Text style={e.nota}>{medida.explicacao}</Text>
          <GraficoLinha pontos={serie} unidade={medida.unidade} legendaVazado="semana de deload" />
          <Text style={e.resumo}>
            {mudanca == null
              ? 'Com mais um treino, dá para comparar.'
              : mudanca.diferenca === 0
                ? `Igual ao treino de ${dia(mudanca.desde)}.`
                : `${comSinal(mudanca.diferenca)} ${medida.unidade} desde ${dia(mudanca.desde)}.`}
          </Text>
        </>
      )}

      <Text accessibilityRole="header" style={e.secao}>Recordes</Text>
      <View style={e.cartao}>
        {medidas.map((m) => {
          const r = recorde(serieDa(pontos, m.id));
          return r && (
            <View key={m.id} style={e.recorde}>
              <Text style={e.rotulo}>{m.rotulo}</Text>
              <Text style={e.valor}>{formatarNumero(r.valor)} {m.unidade}</Text>
              <Text style={e.data}>{dia(r.data)}</Text>
            </View>
          );
        })}
      </View>

      <Text accessibilityRole="header" style={e.secao}>Treinos</Text>
      <View style={e.cartao}>
        {[...pontos].reverse().map((p) => (
          <View key={p.sessaoExecutadaId} style={e.treino}>
            <Text style={e.rotulo}>
              {dia(new Date(p.data))}{'  '}<Text style={e.nota}>Mês {p.mesocicloNumero} · Semana {p.semanaNumero}{p.deload ? ' · deload' : ''}</Text>
            </Text>
            <Text style={e.series}>{p.series.map(textoSerie).join('   ')}</Text>
            {p.forcaEstimadaKg != null && p.volumeKg != null && (
              <Text style={e.nota}>Força {formatarNumero(p.forcaEstimadaKg)} kg · Volume {formatarNumero(p.volumeKg)} kg</Text>
            )}
          </View>
        ))}
      </View>
    </>
  );
}

const e = StyleSheet.create({
  voltar: { alignSelf: 'flex-start', paddingHorizontal: 4 },
  conteudo: { padding: 16, paddingTop: 0, gap: 12 },
  titulo: { color: cores.texto, fontSize: 24, fontWeight: '800' },
  linha: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  nota: { color: cores.textoSuave, fontSize: 13 },
  aviso: { color: cores.aviso, fontSize: 14 },
  resumo: { color: cores.texto, fontSize: 16, fontWeight: '700' },
  secao: { color: cores.texto, fontSize: 18, fontWeight: '700', marginTop: 8 },
  cartao: { backgroundColor: cores.superficie, borderRadius: 16, paddingHorizontal: 14, paddingVertical: 6 },
  recorde: { flexDirection: 'row', alignItems: 'center', paddingVertical: 8, gap: 8 },
  rotulo: { flex: 1, color: cores.texto, fontSize: 15 },
  valor: { color: cores.texto, fontSize: 15, fontWeight: '700' },
  data: { color: cores.textoSuave, fontSize: 13, minWidth: 76, textAlign: 'right' },
  treino: { paddingVertical: 10, gap: 4, borderBottomWidth: StyleSheet.hairlineWidth, borderBottomColor: cores.borda },
  series: { color: cores.texto, fontSize: 15, fontWeight: '600' },
});
