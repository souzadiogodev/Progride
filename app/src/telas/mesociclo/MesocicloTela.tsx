import { useCallback, useMemo, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useFocusEffect } from '@react-navigation/native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../../App';
import { descartarRascunho, listarMesociclos, obterMesociclo } from '../../api/mesociclos';
import { ErroApi } from '../../api/cliente';
import type { Mesociclo, MesocicloResumo } from '../../api/tipos';
import { ROTULO_FASE } from '../../editor/rascunho';
import { faixa, formatarKg, ROTULO_LIMITE } from '../../formato';
import { cores, estilos } from '../../tema';
import { Botao } from '../Botao';
import { AcaoConfirmada } from '../comum/AcaoConfirmada';

type Props = NativeStackScreenProps<RotasPrivadas, 'Mesociclo'>;

const ROTULO_STATUS: Record<MesocicloResumo['status'], string> = {
  rascunho: 'rascunho', publicado: 'publicado', ativo: 'ativo', encerrado: 'encerrado',
};

/** T07 · Mesociclo: cabeçalho, semanas → sessões → exercícios com as cargas, e os outros mesociclos. */
export function MesocicloTela({ route, navigation }: Props) {
  const insets = useSafeAreaInsets();
  const [lista, setLista] = useState<MesocicloResumo[] | null>(null);
  const [m, setM] = useState<Mesociclo | null>(null);
  const [semana, setSemana] = useState(1);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const idPedido = route.params?.id;

  useFocusEffect(
    useCallback(() => {
      let ativo = true;
      (async () => {
        try {
          const todos = await listarMesociclos();
          const alvo = idPedido ?? todos.find((x) => x.status === 'ativo')?.id ?? todos[0]?.id;
          const detalhe = alvo ? await obterMesociclo(alvo) : null;
          if (!ativo) return;
          setLista(todos);
          setM(detalhe);
          setSemana(detalhe?.semanaAtual ?? 1);
          setErro(null);
        } catch {
          if (ativo) setErro('Esta função precisa de internet.');
        }
      })();
      return () => {
        ativo = false;
      };
    }, [idPedido]),
  );

  const proximoNumero = useMemo(() => Math.max(0, ...(lista ?? []).map((x) => x.numero)) + 1, [lista]);

  if (erro) return <View style={[estilos.tela, estilos.conteudo]}><Text style={estilos.erro}>{erro}</Text></View>;
  if (!lista) return <View style={[estilos.tela, estilos.conteudo]}><ActivityIndicator color={cores.primaria} /></View>;

  const descartar = async () => {
    if (!m) return;
    try {
      await descartarRascunho(m.id);
      setAviso(null);
      // Recarrega a tela no mesociclo ativo.
      navigation.replace('Mesociclo');
    } catch (e) {
      setAviso(e instanceof ErroApi && e.status !== 0 ? e.message : 'Esta função precisa de internet.');
    }
  };
  const novoVazio = () => navigation.navigate('EditorMesociclo', { numero: proximoNumero });
  const novoCopia = () => m && navigation.navigate('EditorMesociclo', { copiarDe: m.id, numero: proximoNumero });

  return (
    <ScrollView style={estilos.tela} contentContainerStyle={[s.conteudo, { paddingTop: insets.top + 12, paddingBottom: insets.bottom + 24 }]}>
      <Pressable accessibilityRole="button" onPress={() => navigation.goBack()} hitSlop={8}>
        <Text style={estilos.link}>‹ Voltar</Text>
      </Pressable>

      {!m && <Text style={estilos.subtitulo}>Você ainda não tem mesociclos.</Text>}

      {m && (
        <>
          <Text style={estilos.titulo}>Mês {m.numero}</Text>
          <Text style={s.info}>
            {ROTULO_FASE[m.fase] ?? m.fase} · {m.semanasTotal} semanas · {m.status}
            {m.semanaAtual ? ` · semana ${m.semanaAtual} agora` : ''} · v{m.versao}
          </Text>
          {m.briefing ? <Text style={s.briefing}>{m.briefing}</Text> : null}
          {m.status !== 'encerrado' && (
            <Botao titulo="Editar" onPress={() => navigation.navigate('EditorMesociclo', { mesocicloId: m.id })} />
          )}

          {m.status === 'rascunho' && (
            <AcaoConfirmada rotulo="Descartar rascunho" pergunta="Apagar este rascunho? O treino ativo não muda." confirmar="Apagar" aoConfirmar={descartar} />
          )}
          {aviso && <Text style={estilos.erro}>{aviso}</Text>}

          <View style={s.linha}>
            {m.semanas.map((w) => (
              <Pressable
                key={w.numero}
                accessibilityRole="button"
                onPress={() => setSemana(w.numero)}
                style={[s.chip, semana === w.numero && s.chipAtivo]}
              >
                <Text style={[s.chipTexto, semana === w.numero && { color: cores.textoPrimaria }]}>
                  {w.numero}{w.tipo === 'deload' ? ' D' : ''}
                </Text>
              </Pressable>
            ))}
          </View>

          {m.sessoes.map((sessao) => (
            <View key={sessao.id} style={s.cartao}>
              <Text style={s.sessao}>{sessao.nome}</Text>
              {sessao.exercicios.map((e) => {
                const series = e.series.filter((x) => x.semana === semana);
                if (series.length === 0) return null;
                return (
                  <View key={e.id} style={s.exercicio}>
                    <Text style={s.nome}>
                      {e.grupoSuperset ? `[${e.grupoSuperset}] ` : ''}{e.nome}
                    </Text>
                    <Text style={estilos.rotulo}>{faixa(e)} · {ROTULO_LIMITE[e.limiteEsforco]}</Text>
                    <Text style={s.cargas}>
                      {series.map((x) => (x.cargaKg != null ? formatarKg(x.cargaKg) : 'livre') + (x.tipo === 'back_off' ? ' (back-off)' : '')).join(' · ')}
                    </Text>
                  </View>
                );
              })}
            </View>
          ))}
        </>
      )}

      <Text style={s.secao}>Novo mesociclo</Text>
      <View style={s.linha}>
        <Pressable accessibilityRole="button" style={s.chip} onPress={novoVazio}>
          <Text style={s.chipTexto}>Começar do zero</Text>
        </Pressable>
        {m && (
          <Pressable accessibilityRole="button" style={s.chip} onPress={novoCopia}>
            <Text style={s.chipTexto}>Copiar o mês {m.numero}</Text>
          </Pressable>
        )}
      </View>

      {lista.length > 1 && <Text style={s.secao}>Todos os mesociclos</Text>}
      {lista.length > 1 &&
        lista.map((x) => (
          <Pressable key={x.id} accessibilityRole="button" style={s.item} onPress={() => navigation.setParams({ id: x.id })}>
            <Text style={s.nome}>Mês {x.numero} · {ROTULO_FASE[x.fase] ?? x.fase}{x.origem === 'ia' ? ' · do personal' : ''}</Text>
            <Text style={x.status === 'ativo' ? s.ativo : estilos.rotulo}>{ROTULO_STATUS[x.status]}</Text>
          </Pressable>
        ))}
    </ScrollView>
  );
}

const s = StyleSheet.create({
  conteudo: { padding: 16, gap: 12 },
  info: { color: cores.textoSuave, fontSize: 14 },
  briefing: { color: cores.texto, backgroundColor: cores.superficie, borderRadius: 12, padding: 12 },
  linha: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  chip: { borderColor: cores.primaria, borderWidth: 1, borderRadius: 999, paddingHorizontal: 14, paddingVertical: 8 },
  chipAtivo: { backgroundColor: cores.primaria },
  chipTexto: { color: cores.texto, fontSize: 14 },
  cartao: { backgroundColor: cores.superficie, borderRadius: 16, padding: 14, gap: 10 },
  sessao: { color: cores.texto, fontSize: 18, fontWeight: '700' },
  exercicio: { gap: 2, borderTopColor: cores.borda, borderTopWidth: 1, paddingTop: 8 },
  nome: { color: cores.texto, fontSize: 15 },
  cargas: { color: cores.primaria, fontSize: 14 },
  secao: { color: cores.textoSuave, fontSize: 13, textTransform: 'uppercase', letterSpacing: 0.5, marginTop: 12 },
  item: { flexDirection: 'row', justifyContent: 'space-between', borderColor: cores.borda, borderWidth: 1, borderRadius: 12, padding: 14 },
  ativo: { color: cores.primaria },
});
