import { useCallback, useEffect, useMemo, useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../../App';
import type { ExercicioPrescrito, Mesociclo, Sessao, SessaoComSeries } from '../../api/tipos';
import type { Degraus } from '../../dominio/degraus';
import { useDadosTreino } from '../../execucao/DadosTreinoContext';
import { sincronizador } from '../../execucao/sincronizador';
import { useSessaoExecucao, type PuloSerie, type RegistroSerie } from '../../execucao/useSessaoExecucao';
import { cores, estilos } from '../../tema';
import { Botao } from '../Botao';
import { AcaoConfirmada } from '../comum/AcaoConfirmada';
import { CartaoExercicio } from './CartaoExercicio';
import { IndicadorSync } from './IndicadorSync';
import { TimerDescanso } from './TimerDescanso';

type Props = NativeStackScreenProps<RotasPrivadas, 'Treino'>;

const DESCANSO_PADRAO_SEG = 90;
const INTERVALO_SYNC_MS = 30_000;

/** RN-025: em superset o descanso só começa depois do último exercício do grupo. */
function ehUltimoDoSuperset(doDia: ExercicioPrescrito[], exercicio: ExercicioPrescrito) {
  if (!exercicio.grupoSuperset) return true;
  const grupo = doDia.filter((e) => e.grupoSuperset === exercicio.grupoSuperset);
  return grupo[grupo.length - 1]?.id === exercicio.id;
}

export function TreinoTela({ route, navigation }: Props) {
  const { dados, degraus, recarregar } = useDadosTreino();
  const mesociclo = dados?.mesociclo;
  const sessao = mesociclo?.sessoes.find((s) => s.id === route.params.sessaoId);

  if (!mesociclo || !sessao) {
    return (
      <View style={[estilos.tela, estilos.conteudo]}>
        <Text style={estilos.subtitulo}>Sessão não encontrada no mesociclo ativo.</Text>
        <Botao titulo="Voltar" onPress={() => navigation.goBack()} />
      </View>
    );
  }

  return (
    <Execucao
      key={`${sessao.id}-${route.params.semana}`}
      mesociclo={mesociclo}
      sessao={sessao}
      semana={route.params.semana}
      degraus={degraus}
      recentes={dados.recentes}
      aoEncerrar={(id) => navigation.replace('Resumo', { sessaoExecutadaId: id, sessaoId: sessao.id })}
      aoVoltar={() => navigation.goBack()}
      aoDescartar={() => {
        // Recarrega depois do envio: o histórico em memória pode ter séries do treino descartado.
        void sincronizador.sincronizar().then(recarregar);
        navigation.goBack();
      }}
    />
  );
}

type PropsExecucao = {
  mesociclo: Mesociclo;
  sessao: Sessao;
  semana: number;
  degraus: (tipoEquipamento: string) => Degraus;
  recentes: SessaoComSeries[];
  aoEncerrar: (sessaoExecutadaId: string) => void;
  aoVoltar: () => void;
  aoDescartar: () => void;
};

function Execucao({ mesociclo, sessao, semana, degraus, recentes, aoEncerrar, aoVoltar, aoDescartar }: PropsExecucao) {
  const insets = useSafeAreaInsets();
  const { sessaoExecutada, registradas, totalPrescritas, registrar, pular, registrarDor, encerrar, descartar } = useSessaoExecucao(mesociclo, sessao, semana);
  const [fimDescanso, setFimDescanso] = useState<number | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [encerrando, setEncerrando] = useState(false);
  const deload = mesociclo.semanas.find((s) => s.numero === semana)?.tipo === 'deload';

  // Envio periódico durante o treino (docs/02, fluxo de sincronização)
  useEffect(() => {
    const id = setInterval(() => void sincronizador.sincronizar(), INTERVALO_SYNC_MS);
    return () => clearInterval(id);
  }, []);

  const visiveis = useMemo(
    () => sessao.exercicios.filter((e) => e.series.some((s) => s.semana === semana)),
    [sessao.exercicios, semana],
  );

  // Falha ao gravar no aparelho nunca pode passar em silêncio (RN-039A).
  const gravando = useCallback((acao: Promise<void>) => {
    acao.then(() => setErro(null), () => setErro('Não foi possível salvar a série neste aparelho. Tente de novo.'));
  }, []);
  const aoPular = useCallback((p: PuloSerie) => gravando(pular(p)), [gravando, pular]);

  const aoRegistrar = useCallback(
    (exercicio: ExercicioPrescrito, r: RegistroSerie) => {
      gravando(registrar(r));
      // Tocar na sensação inicia o descanso (T04); correção não reinicia o timer.
      if (!r.corrigeSerieId && ehUltimoDoSuperset(visiveis, exercicio))
        setFimDescanso(Date.now() + (exercicio.descansoSeg ?? DESCANSO_PADRAO_SEG) * 1000);
    },
    [gravando, registrar, visiveis],
  );

  const pularDescanso = useCallback(() => setFimDescanso(null), []);

  const descartarTreino = async () => {
    try {
      await descartar();
    } catch {
      setErro('Não foi possível descartar o treino neste aparelho. Tente de novo.');
      return;
    }
    aoDescartar();
  };

  const finalizar = async () => {
    setEncerrando(true);
    const encerrada = await encerrar();
    if (encerrada) aoEncerrar(encerrada.id);
    else aoVoltar();
  };

  return (
    <View style={[estilos.tela, { paddingTop: insets.top }]}>
      <View style={e.topo}>
        {/* Voltar não encerra: sem série nada foi gravado; com série, o treino fica em andamento na tela Hoje. */}
        <Pressable accessibilityRole="button" onPress={aoVoltar} hitSlop={8} style={e.voltar}>
          <Text style={estilos.link}>‹ Voltar</Text>
        </Pressable>
        <Text style={e.titulo}>
          {sessao.nome} · Semana {semana}
        </Text>
        <IndicadorSync />
        {erro && <Text style={estilos.erro}>{erro}</Text>}
        <View style={e.barra} accessibilityLabel={`${registradas.size} de ${totalPrescritas} séries`}>
          <View style={[e.barraCheia, { width: `${totalPrescritas ? Math.min(100, (registradas.size / totalPrescritas) * 100) : 0}%` }]} />
        </View>
      </View>

      <ScrollView contentContainerStyle={[e.lista, { paddingBottom: 120 + insets.bottom }]} keyboardShouldPersistTaps="handled">
        {deload && (
          <Text style={e.deload}>Semana de deload: cargas mais leves e menos séries para recuperar.</Text>
        )}
        {visiveis.map((ex, i) => (
          <CartaoExercicio
            key={ex.id}
            exercicio={ex}
            sessoes={mesociclo.sessoes}
            posicao={`${i + 1}/${visiveis.length}`}
            semana={semana}
            degraus={degraus}
            recentes={recentes}
            sessaoExecutadaId={sessaoExecutada?.id}
            registradas={registradas}
            aoRegistrar={aoRegistrar}
            aoPular={aoPular}
            aoRegistrarDor={registrarDor}
          />
        ))}
        <Text style={e.progresso}>
          {registradas.size} de {totalPrescritas} séries registradas
        </Text>
        <Botao titulo={registradas.size === 0 ? 'Sair sem registrar' : 'Encerrar treino'} onPress={finalizar} carregando={encerrando || !sessaoExecutada} />
        {registradas.size > 0 && (
          <AcaoConfirmada
            rotulo="Descartar treino"
            pergunta={`Começou o treino errado? ${registradas.size === 1 ? 'A série marcada não vai' : `As ${registradas.size} séries marcadas não vão`} contar no histórico nem nas cargas. Não dá para desfazer.`}
            confirmar="Descartar"
            desativado={encerrando}
            aoConfirmar={descartarTreino}
          />
        )}
      </ScrollView>

      <View style={[e.timer, { bottom: 16 + insets.bottom }]} pointerEvents="box-none">
        <TimerDescanso fimEm={fimDescanso} aoTerminar={pularDescanso} />
      </View>
    </View>
  );
}

const e = StyleSheet.create({
  topo: { paddingHorizontal: 16, paddingVertical: 12, borderBottomColor: cores.borda, borderBottomWidth: 1, gap: 4 },
  titulo: { color: cores.texto, fontSize: 20, fontWeight: '700' },
  voltar: { alignSelf: 'flex-start' },
  lista: { padding: 16, gap: 16 },
  deload: { color: cores.texto, backgroundColor: '#1E293B', borderRadius: 12, padding: 12 },
  progresso: { color: cores.textoSuave, textAlign: 'center' },
  timer: { position: 'absolute', left: 16, right: 16 },
  barra: { height: 6, borderRadius: 3, backgroundColor: cores.superficie, overflow: 'hidden', marginTop: 4 },
  barraCheia: { height: 6, backgroundColor: cores.primaria },
});
