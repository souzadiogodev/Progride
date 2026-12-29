import { memo, useCallback, useEffect, useMemo, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import type { RotasPrivadas } from '../../../App';
import type { ExercicioPrescrito, SeriePrescrita, Sessao, SessaoComSeries, Substituto } from '../../api/tipos';
import { cargaDaTroca } from '../../dominio/cargaDaTroca';
import type { Degraus } from '../../dominio/degraus';
import type { SerieLocal } from '../../execucao/armazem';
import { ultimaVez } from '../../execucao/dadosTreino';
import type { PuloSerie, RegistroSerie } from '../../execucao/useSessaoExecucao';
import { faixa, formatarTempo, ROTULO_LIMITE } from '../../formato';
import { cores } from '../../tema';
import { AcoesExercicio } from './AcoesExercicio';
import { CabecalhoSeries, LinhaSerie } from './LinhaSerie';

type Props = {
  exercicio: ExercicioPrescrito;
  /** Sessões do mesociclo, para achar a carga planejada do substituto (RN-015A). */
  sessoes: Sessao[];
  posicao: string;
  semana: number;
  degraus: (tipoEquipamento: string) => Degraus;
  recentes: SessaoComSeries[];
  sessaoExecutadaId: string | undefined;
  registradas: Map<string, SerieLocal>;
  aoRegistrar: (e: ExercicioPrescrito, r: RegistroSerie) => void;
  aoPular: (p: PuloSerie) => void;
  aoRegistrarDor: (exercicioId: string, descricao: string, serieExecutadaId: string | null) => Promise<void>;
};

/** Ao retomar a sessão, o exercício em uso é o da última série registrada deste exercício. */
function substitutoEmUso(e: ExercicioPrescrito, series: SeriePrescrita[], registradas: Map<string, SerieLocal>): Substituto | null {
  const feitas = series.map((s) => registradas.get(s.id)).filter((s): s is SerieLocal => s?.status === 'realizada');
  const ultima = feitas.sort((a, b) => a.registradaEm.localeCompare(b.registradaEm)).pop();
  if (!ultima || ultima.exercicioId === e.exercicioId) return null;
  return e.substitutos.find((s) => s.id === ultima.exercicioId) ?? null;
}

export const CartaoExercicio = memo(function CartaoExercicio(p: Props) {
  const { exercicio, semana, recentes, sessaoExecutadaId, registradas } = p;
  const { navigate } = useNavigation<NativeStackNavigationProp<RotasPrivadas>>();
  const series = useMemo(() => exercicio.series.filter((s) => s.semana === semana), [exercicio.series, semana]);
  const [substituto, setSubstituto] = useState<Substituto | null>(null);

  // As séries locais chegam junto com a sessão (retomada): só então dá para saber se havia troca.
  useEffect(() => {
    if (sessaoExecutadaId) setSubstituto(substitutoEmUso(exercicio, series, registradas));
    // eslint-disable-next-line react-hooks/exhaustive-deps -- só ao carregar a sessão; depois a troca é do usuário
  }, [sessaoExecutadaId]);

  // T04 "Trocar exercício": a execução grava o exercício realmente feito.
  const feito = useMemo<ExercicioPrescrito>(
    () => (substituto
      ? { ...exercicio, exercicioId: substituto.id, nome: substituto.nome, tipoEquipamento: substituto.tipoEquipamento, tipoMedida: substituto.tipoMedida }
      : exercicio),
    [exercicio, substituto],
  );
  const ultima = useMemo(() => ultimaVez(recentes, feito.exercicioId, sessaoExecutadaId), [recentes, feito.exercicioId, sessaoExecutadaId]);
  const degraus = p.degraus(feito.tipoEquipamento);
  const cargaInicial = (numeroSerie: number) => (substituto
    ? cargaDaTroca({ exercicioId: substituto.id, tipoEquipamento: substituto.tipoEquipamento, semana, numeroSerie, sessoes: p.sessoes, ultima, degraus })
    : undefined);
  const aoRegistrar = useCallback((r: RegistroSerie) => p.aoRegistrar(exercicio, r), [p.aoRegistrar, exercicio]);

  // RN-041: a dor fica ligada ao exercício em uso e à última série feita dele, se houver
  const registrarDor = useCallback(async (descricao: string) => {
    const ultimaFeita = series.map((s) => registradas.get(s.id)).filter((s): s is SerieLocal => s?.exercicioId === feito.exercicioId).pop();
    await p.aoRegistrarDor(feito.exercicioId, descricao, ultimaFeita?.id ?? null);
  }, [feito.exercicioId, p.aoRegistrarDor, registradas, series]);

  if (series.length === 0) return null;

  const feitas = series.filter((s) => registradas.has(s.id)).length;
  const daVez = series.find((s) => !registradas.has(s.id))?.id;
  const completo = feitas === series.length;

  return (
    <View style={[e.cartao, completo && e.cartaoCompleto]}>
      <View style={e.topo}>
        <Text style={e.posicao}>
          EXERCÍCIO {p.posicao}
          {exercicio.grupoSuperset ? `  ·  SUPERSET ${exercicio.grupoSuperset}` : ''}
        </Text>
        <Text style={[e.contador, completo && e.contadorCompleto]}>{completo ? '✓ ' : ''}{feitas}/{series.length} séries</Text>
      </View>
      <Text style={e.nome}>{feito.nome}</Text>
      {substituto && <Text style={e.troca}>no lugar de {exercicio.nome}</Text>}
      <View style={e.atalhos}>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={`Ver ${feito.nome} em 3D`}
        hitSlop={8}
        style={e.ver3d}
        onPress={() => navigate('Demonstracao', { exercicioId: feito.exercicioId, nome: feito.nome })}
      >
        <Text style={e.ver3dTexto}>▶ Ver em 3D</Text>
      </Pressable>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={`Ver evolução de ${feito.nome}`}
        hitSlop={8}
        style={e.ver3d}
        onPress={() => navigate('EvolucaoExercicio', { exercicioId: feito.exercicioId, nome: feito.nome })}
      >
        <Text style={e.ver3dTexto}>Evolução</Text>
      </Pressable>
      </View>

      <View style={e.chips}>
        {faixa(exercicio) ? <Text style={[e.chip, e.chipMeta]}>🎯 {faixa(exercicio)}</Text> : null}
        {exercicio.descansoSeg ? <Text style={e.chip}>⏱ descanso {formatarTempo(exercicio.descansoSeg)}</Text> : null}
        <Text style={[e.chip, exercicio.limiteEsforco === 'parar_no_apertado' && e.chipAlerta]}>{ROTULO_LIMITE[exercicio.limiteEsforco]}</Text>
      </View>

      {/* RN-030: restrição ativa no grupo muscular */}
      {exercicio.alertas.map((a) => (
        <Text key={a} style={e.alerta}>⚠ {a}</Text>
      ))}
      {exercicio.observacao ? <Text style={e.obs}>💬 {exercicio.observacao}</Text> : null}

      <CabecalhoSeries porTempo={feito.tipoMedida === 'tempo'} />
      {series.map((s) => (
        <LinhaSerie
          // Trocar o exercício recria a linha: carga inicial e degraus passam a ser do substituto.
          key={`${s.id}-${feito.exercicioId}`}
          exercicio={feito}
          prescrita={substituto ? { ...s, cargaKg: null } : s}
          cargaInicial={cargaInicial(s.numero)}
          degraus={degraus}
          ultima={ultima.get(s.numero)}
          registrada={registradas.get(s.id)}
          aoRegistrar={aoRegistrar}
          aoPular={p.aoPular}
          daVez={s.id === daVez}
        />
      ))}
      <AcoesExercicio
        nomeOriginal={exercicio.nome}
        substitutos={exercicio.substitutos}
        substitutoAtual={substituto}
        aoTrocar={setSubstituto}
        aoRegistrarDor={registrarDor}
      />
    </View>
  );
});

const e = StyleSheet.create({
  cartao: { backgroundColor: '#14171D', borderColor: cores.borda, borderWidth: 1, borderRadius: 16, padding: 14, gap: 6 },
  cartaoCompleto: { borderColor: '#1F5134' },
  topo: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  posicao: { color: cores.textoSuave, fontSize: 11, fontWeight: '700', letterSpacing: 0.5 },
  contador: { color: cores.textoSuave, fontSize: 12, fontWeight: '700' },
  contadorCompleto: { color: cores.primaria },
  nome: { color: cores.texto, fontSize: 20, fontWeight: '800' },
  troca: { color: cores.primaria, fontSize: 13 },
  atalhos: { flexDirection: 'row', gap: 20 },
  ver3d: { alignSelf: 'flex-start', paddingVertical: 4 },
  ver3dTexto: { color: cores.primaria, fontSize: 14, fontWeight: '700' },
  chips: { flexDirection: 'row', flexWrap: 'wrap', gap: 6, marginTop: 2 },
  chip: { color: cores.texto, backgroundColor: cores.superficie, borderRadius: 999, paddingHorizontal: 10, paddingVertical: 4, fontSize: 13, overflow: 'hidden' },
  chipMeta: { backgroundColor: '#163322', color: cores.primaria, fontWeight: '700' },
  chipAlerta: { backgroundColor: '#3A2A0E', color: '#FBBF24', fontWeight: '700' },
  alerta: { color: '#FBBF24', fontSize: 13 },
  obs: { color: cores.textoSuave, fontSize: 13 },
});
