import { useCallback, useEffect, useState } from 'react';
import { ActivityIndicator, FlatList, Pressable, StyleSheet, Text, View } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../../App';
import { ErroApi } from '../../api/cliente';
import { aceitarTodas, decidir, gerarProximoMes, obterRevisao, type AcaoDecisao, type ItemRevisao as Item, type Revisao } from '../../api/progressao';
import { useDadosTreino } from '../../execucao/DadosTreinoContext';
import { cores, estilos } from '../../tema';
import { Botao } from '../Botao';
import { ItemRevisao } from './ItemRevisao';

type Props = NativeStackScreenProps<RotasPrivadas, 'RevisaoProgressao'>;

const mensagem = (e: unknown) => (e instanceof ErroApi ? e.message : 'Erro inesperado.');

/** T09 · Revisão de progressão: sugestões do motor para a próxima semana (RN-049, RN-049E). */
export function RevisaoProgressaoTela({ route, navigation }: Props) {
  const insets = useSafeAreaInsets();
  const { recarregar } = useDadosTreino();
  const [revisao, setRevisao] = useState<Revisao | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const { mesocicloId, semana } = route.params ?? {};

  const carregar = useCallback(async () => {
    try {
      setErro(null);
      setRevisao(await obterRevisao(mesocicloId, semana));
    } catch (e) {
      setErro(mensagem(e));
    }
  }, [mesocicloId, semana]);

  useEffect(() => { void carregar(); }, [carregar]);

  // A prescrição mudou: o cache do treino (RN-039E) precisa da versão nova.
  const aposMudar = useCallback(() => void recarregar(), [recarregar]);

  const aoDecidir = useCallback(async (item: Item, acao: AcaoDecisao, cargas?: (number | null)[]) => {
    setOcupado(true);
    try {
      const atualizado = await decidir(item.id, acao, cargas);
      setRevisao((r) => r && {
        ...r,
        pendentes: Math.max(0, r.pendentes - 1),
        itens: r.itens.map((i) => (i.id === atualizado.id ? atualizado : i)),
      });
      aposMudar();
    } catch (e) {
      setErro(mensagem(e));
    } finally {
      setOcupado(false);
    }
  }, [aposMudar]);

  const aceitarTudo = async () => {
    if (!revisao) return;
    setOcupado(true);
    try {
      await aceitarTodas(revisao.mesocicloId, revisao.semanaDestino);
      await carregar();
      aposMudar();
    } catch (e) {
      setErro(mensagem(e));
    } finally {
      setOcupado(false);
    }
  };

  const gerar = async (comecarComDeload: boolean) => {
    if (!revisao) return;
    setOcupado(true);
    try {
      const novo = await gerarProximoMes(revisao.mesocicloId, comecarComDeload);
      // O mês novo nasce como rascunho: revisar no editor e ativar.
      navigation.replace('EditorMesociclo', { mesocicloId: novo.mesocicloId, avisos: novo.avisos });
    } catch (e) {
      setErro(mensagem(e));
      setOcupado(false);
    }
  };

  const cabecalho = revisao && (
    <View style={e.cabecalho}>
      <Text style={estilos.titulo}>Progressão</Text>
      {revisao.fimDoMesociclo ? (
        <>
          <Text style={estilos.subtitulo}>
            O Mês {revisao.numero} terminou. O próximo mês é montado a partir do que você executou na última semana.
          </Text>
          <Botao titulo={`Gerar Mês ${revisao.numero + 1}`} onPress={() => gerar(false)} carregando={ocupado} />
          {/* RN-045 */}
          <Botao titulo="Gerar começando com deload" onPress={() => gerar(true)} carregando={ocupado} />
          <Text style={e.nota}>Com deload, a semana 1 usa cargas da penúltima semana normal e uma série a menos.</Text>
          <Text style={e.nota}>Ele abre como rascunho no editor para você conferir antes de ativar.</Text>
        </>
      ) : (
        <>
          <Text style={e.subtitulo}>
            Mês {revisao.numero} · cargas da <Text style={e.forte}>semana {revisao.semanaDestino}</Text>, calculadas pelo que você fez na semana {revisao.semanaOrigem}.
          </Text>
          {revisao.pendentes > 0 ? (
            <Botao titulo={`Aceitar todas (${revisao.pendentes})`} onPress={aceitarTudo} carregando={ocupado} />
          ) : revisao.itens.length > 0 ? (
            <Text style={e.pronto}>✓ Semana {revisao.semanaDestino} revisada. Bom treino!</Text>
          ) : (
            <Text style={e.nota}>Nada para revisar ainda: registre os treinos da semana {revisao.semanaOrigem} no app.</Text>
          )}
        </>
      )}
      {erro && <Text style={estilos.erro}>{erro}</Text>}
    </View>
  );

  return (
    <View style={[estilos.tela, { paddingTop: insets.top }]}>
      <Pressable accessibilityRole="button" onPress={() => navigation.goBack()} style={e.voltar} hitSlop={8}>
        <Text style={estilos.link}>‹ Voltar</Text>
      </Pressable>
      {!revisao ? (
        <View style={e.centro}>
          {erro ? <Text style={estilos.erro}>{erro}</Text> : <ActivityIndicator color={cores.primaria} />}
        </View>
      ) : (
        <FlatList
          data={revisao.fimDoMesociclo ? [] : revisao.itens}
          keyExtractor={(i) => i.id}
          ListHeaderComponent={cabecalho ?? undefined}
          renderItem={({ item }) => <ItemRevisao key={item.id + item.status} item={item} ocupado={ocupado} aoDecidir={aoDecidir} />}
          contentContainerStyle={[e.lista, { paddingBottom: insets.bottom + 24 }]}
        />
      )}
    </View>
  );
}

const e = StyleSheet.create({
  voltar: { alignSelf: 'flex-start', paddingHorizontal: 4 },
  centro: { flex: 1, alignItems: 'center', justifyContent: 'center', padding: 24 },
  lista: { padding: 16, gap: 12 },
  cabecalho: { gap: 8, marginBottom: 4 },
  subtitulo: { color: cores.textoSuave, fontSize: 15 },
  forte: { color: cores.texto, fontWeight: '700' },
  nota: { color: cores.textoSuave, fontSize: 13 },
  pronto: { color: cores.primaria, fontSize: 15, fontWeight: '700' },
});
