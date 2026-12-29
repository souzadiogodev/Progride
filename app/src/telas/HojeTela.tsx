import { useCallback, useEffect, useMemo, useState } from 'react';
import { AppState, Pressable, RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useFocusEffect } from '@react-navigation/native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../App';
import { pendenciaProgressao, type Pendencia } from '../api/progressao';
import { useAuth } from '../auth/AuthContext';
import { armazem, type SessaoLocal } from '../execucao/armazem';
import { semanaEm, sessaoDoDia, sessoesFeitasNaSemana } from '../execucao/dadosTreino';
import { useDadosTreino } from '../execucao/DadosTreinoContext';
import { cores, estilos } from '../tema';
import { Botao } from './Botao';
import { IndicadorSync } from './treino/IndicadorSync';

type Props = NativeStackScreenProps<RotasPrivadas, 'Hoje'>;

const capitalizar = (s: string) => s.charAt(0).toUpperCase() + s.slice(1);

/** T03 · Hoje */
export function HojeTela({ navigation }: Props) {
  const insets = useSafeAreaInsets();
  const { usuario, sair } = useAuth();
  const { dados, carregando, erro, recarregar } = useDadosTreino();
  const [emAndamento, setEmAndamento] = useState<SessaoLocal | null>(null);
  const [pendencia, setPendencia] = useState<Pendencia | null>(null);

  const [encerradas, setEncerradas] = useState<SessaoLocal[]>([]);
  const [hoje, setHoje] = useState(() => new Date());

  // Voltar ao app no dia seguinte: atualiza a data e os dados (não no meio de um treino, RN-039E).
  useEffect(() => {
    const ouvinte = AppState.addEventListener('change', (s) => {
      if (s !== 'active') return;
      setHoje(new Date());
      if (navigation.isFocused()) void recarregar();
    });
    return () => ouvinte.remove();
  }, [navigation, recarregar]);

  useFocusEffect(
    useCallback(() => {
      setHoje(new Date());
      void armazem.sessaoEmAndamento().then(setEmAndamento);
      void armazem.sessoesEncerradas().then(setEncerradas);
      // RN-049G: aviso de revisão ao virar a semana. Sem conexão, só não mostra (o treino segue offline).
      pendenciaProgressao().then((p) => setPendencia(p ?? null), () => setPendencia(null));
    }, []),
  );

  const mesociclo = dados?.mesociclo ?? null;
  const semana = mesociclo ? semanaEm(mesociclo, hoje) : null;

  const { feitas, sugerida } = useMemo(() => {
    if (!mesociclo || semana == null) return { feitas: new Set<string>(), sugerida: null };
    const f = sessoesFeitasNaSemana(dados?.recentes ?? [], encerradas, mesociclo, semana);
    return { feitas: f, sugerida: sessaoDoDia(mesociclo, f, hoje) };
  }, [dados?.recentes, encerradas, hoje, mesociclo, semana]);

  const semanaInfo = mesociclo?.semanas.find((s) => s.numero === semana);
  const alertas = useMemo(
    () => [...new Set(sugerida?.exercicios.flatMap((e) => e.alertas) ?? [])],
    [sugerida],
  );
  const continuar = emAndamento && mesociclo?.sessoes.find((s) => s.id === emAndamento.sessaoId);
  // Um treino antigo esquecido aberto não esconde o de hoje.
  const continuarEhODeHoje = !!continuar && emAndamento?.semanaNumero === semana;

  const abrir = (sessaoId: string, numeroSemana: number) => navigation.navigate('Treino', { sessaoId, semana: numeroSemana });

  return (
    <ScrollView
      style={estilos.tela}
      contentContainerStyle={[e.conteudo, { paddingTop: insets.top + 16, paddingBottom: insets.bottom + 24 }]}
      refreshControl={<RefreshControl refreshing={carregando} onRefresh={recarregar} tintColor={cores.primaria} />}
    >
      <View style={e.topo}>
        <Text style={estilos.titulo}>Olá, {usuario?.nome.split(' ')[0]}!</Text>
        <View style={e.links}>
          <Pressable accessibilityRole="button" onPress={() => navigation.navigate('Evolucao')} hitSlop={8}>
            <Text style={estilos.link}>Evolução</Text>
          </Pressable>
          <Pressable accessibilityRole="button" onPress={() => navigation.navigate('Mesociclo')} hitSlop={8}>
            <Text style={estilos.link}>Mesociclo</Text>
          </Pressable>
          <Pressable accessibilityRole="button" onPress={() => navigation.navigate('Perfil')} hitSlop={8}>
            <Text style={estilos.link}>Perfil</Text>
          </Pressable>
          <Pressable accessibilityRole="button" onPress={sair} hitSlop={8}>
            <Text style={estilos.link}>Sair</Text>
          </Pressable>
        </View>
      </View>
      <IndicadorSync />

      {dados?.doCache && (
        <Text style={e.faixa}>Servidor indisponível no momento — o treino de hoje continua funcionando. (pode estar desatualizado)</Text>
      )}
      {erro && !dados && <Text style={estilos.erro}>{erro} Puxe para tentar de novo.</Text>}

      {pendencia && (
        <Pressable
          accessibilityRole="button"
          onPress={() => navigation.navigate('RevisaoProgressao', { mesocicloId: pendencia.mesocicloId, semana: pendencia.semanaDestino ?? undefined })}
          style={e.revisao}
        >
          <Text style={e.revisaoTitulo}>
            {pendencia.gerarProximoMes ? `🎉 Mês ${pendencia.numero} concluído` : `📈 Cargas da semana ${pendencia.semanaDestino} prontas`}
          </Text>
          <Text style={e.revisaoTexto}>
            {pendencia.gerarProximoMes
              ? `Toque para gerar o Mês ${pendencia.numero + 1} a partir do que você executou.`
              : `${pendencia.pendentes} ${pendencia.pendentes === 1 ? 'exercício' : 'exercícios'} para revisar. Toque para ver o que sobe e o que mantém.`}
          </Text>
        </Pressable>
      )}

      {continuar && (
        <View style={e.cartao}>
          <Text style={e.rotulo}>Treino em andamento</Text>
          <Text style={e.titulo}>{continuar.nome} · Semana {emAndamento.semanaNumero}</Text>
          <Botao titulo="Continuar treino" onPress={() => abrir(continuar.id, emAndamento.semanaNumero)} />
        </View>
      )}

      {dados && !mesociclo && (
        <View style={e.cartao}>
          <Text style={estilos.subtitulo}>Nenhum mesociclo ativo.</Text>
          <Botao titulo="Montar meu treino" onPress={() => navigation.navigate('Mesociclo')} />
        </View>
      )}
      {mesociclo && semana == null && (
        <Text style={estilos.subtitulo}>O mesociclo {mesociclo.numero} não está em andamento hoje.</Text>
      )}

      {mesociclo && semana != null && (
        <>
          <Text style={e.rotulo}>
            Mês {mesociclo.numero} · {capitalizar(mesociclo.fase)} · Semana {semana} de {mesociclo.semanasTotal}
          </Text>
          {semanaInfo?.tipo === 'deload' && (
            <Text style={e.faixa}>Semana de deload{semanaInfo.observacao ? `: ${semanaInfo.observacao}` : ' — cargas mais leves e menos séries.'}</Text>
          )}

          {sugerida && !continuarEhODeHoje ? (
            <View style={e.cartao}>
              <Text style={e.rotulo}>Treino de hoje</Text>
              <Text style={e.titulo}>
                {sugerida.nome} · {sugerida.exercicios.filter((x) => x.series.some((s) => s.semana === semana)).length} exercícios
              </Text>
              {alertas.map((a) => (
                <Text key={a} style={e.alerta}>⚠ {a}</Text>
              ))}
              <Botao titulo="Começar treino" onPress={() => abrir(sugerida.id, semana)} />
            </View>
          ) : (
            !sugerida && <Text style={estilos.subtitulo}>Todas as sessões da semana foram feitas. 💪</Text>
          )}

          {/* RN-023: pode treinar outra sessão da semana em outro dia */}
          <Text style={[e.rotulo, { marginTop: 8 }]}>Sessões da semana</Text>
          {mesociclo.sessoes.map((s) => (
            <Pressable key={s.id} accessibilityRole="button" style={e.sessao} onPress={() => abrir(s.id, semana)}>
              <Text style={e.sessaoNome}>{s.nome}</Text>
              <Text style={feitas.has(s.id) ? e.feita : e.pendente}>{feitas.has(s.id) ? '✓ feita' : 'pendente'}</Text>
            </Pressable>
          ))}
        </>
      )}
    </ScrollView>
  );
}

const e = StyleSheet.create({
  conteudo: { padding: 20, gap: 12 },
  topo: { flexDirection: 'row', flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'center' },
  links: { flexDirection: 'row', gap: 4 },
  cartao: { backgroundColor: cores.superficie, borderRadius: 16, padding: 16, gap: 6 },
  revisao: { backgroundColor: '#163322', borderColor: cores.primaria, borderWidth: 1, borderRadius: 16, padding: 16, gap: 4 },
  revisaoTitulo: { color: cores.primaria, fontSize: 17, fontWeight: '800' },
  revisaoTexto: { color: cores.texto, fontSize: 14 },
  rotulo: { color: cores.textoSuave, fontSize: 13, textTransform: 'uppercase', letterSpacing: 0.5 },
  titulo: { color: cores.texto, fontSize: 20, fontWeight: '700' },
  faixa: { color: cores.texto, backgroundColor: '#1E293B', borderRadius: 12, padding: 12 },
  alerta: { color: '#FBBF24', fontSize: 13 },
  sessao: {
    flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center',
    borderColor: cores.borda, borderWidth: 1, borderRadius: 12, padding: 14,
  },
  sessaoNome: { color: cores.texto, fontSize: 16 },
  feita: { color: cores.primaria },
  pendente: { color: cores.textoSuave },
});
