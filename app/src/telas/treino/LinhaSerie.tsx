import { memo, useState } from 'react';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import type { ExercicioPrescrito, SerieExecutada, SeriePrescrita, Sensacao } from '../../api/tipos';
import type { Degraus } from '../../dominio/degraus';
import type { SerieLocal } from '../../execucao/armazem';
import type { PuloSerie, RegistroSerie } from '../../execucao/useSessaoExecucao';
import { formatarKg, formatarNumero, lerNumero, ROTULO_SENSACAO, ROTULO_SENSACAO_CURTO } from '../../formato';
import { cores } from '../../tema';
import { Cronometro } from './Cronometro';

type Props = {
  exercicio: ExercicioPrescrito;
  prescrita: SeriePrescrita;
  degraus: Degraus;
  ultima: SerieExecutada | undefined;
  registrada: SerieLocal | undefined;
  /** Carga inicial quando o exercício feito é um substituto (a carga prescrita é de outro equipamento). */
  cargaInicial?: number | null;
  aoRegistrar: (r: RegistroSerie) => void;
  aoPular: (p: PuloSerie) => void;
};

const SENSACOES: Sensacao[] = ['sobrou', 'apertado', 'no_talo'];
const ROTULO_TIPO: Record<SeriePrescrita['tipo'], string> = { aquecimento: 'aquec.', trabalho: '', back_off: 'back-off' };

const textoUltima = (s: SerieExecutada | undefined) => {
  if (!s) return '—';
  const valor = s.tempoSeg != null ? `${s.tempoSeg}s` : `${s.cargaKg != null ? formatarNumero(s.cargaKg) + '×' : ''}${s.reps ?? ''}`;
  return s.esforcoValor ? `${valor} ${ROTULO_SENSACAO_CURTO[s.esforcoValor]}` : valor;
};

/** RN-035C: indicador discreto ↑/↓ em relação ao alvo — nunca erro. */
function indicadorAlvo(exercicio: ExercicioPrescrito, prescrita: SeriePrescrita, s: SerieLocal): string {
  if (s.status !== 'realizada') return '';
  if (prescrita.cargaKg != null && s.cargaKg != null && s.cargaKg !== prescrita.cargaKg) return s.cargaKg > prescrita.cargaKg ? ' ↑' : ' ↓';
  const [min, max, feito] = exercicio.tempoMinSeg != null
    ? [exercicio.tempoMinSeg, exercicio.tempoMaxSeg, s.tempoSeg]
    : [exercicio.repsMin, exercicio.repsMax, s.reps];
  if (feito == null || min == null) return '';
  if (feito < min) return ' ↓';
  if (max != null && feito > max) return ' ↑';
  return '';
}

export const LinhaSerie = memo(function LinhaSerie({ exercicio, prescrita, degraus, ultima, registrada, cargaInicial, aoRegistrar, aoPular }: Props) {
  const porTempo = exercicio.tipoMedida === 'tempo';
  const usaCarga = !porTempo && prescrita.intensidadeTipo === 'carga';
  // RN-035: carga e reps já vêm com o alvo (ou com a última vez, se não houver alvo)
  const [carga, setCarga] = useState(() => {
    const inicial = cargaInicial !== undefined ? cargaInicial ?? ultima?.cargaKg : prescrita.cargaKg ?? ultima?.cargaKg;
    return inicial != null ? formatarNumero(inicial) : '';
  });
  const [quantidade, setQuantidade] = useState(() => {
    const alvo = porTempo ? exercicio.tempoMaxSeg ?? exercicio.tempoMinSeg : exercicio.repsMax ?? exercicio.repsMin;
    return alvo != null ? String(alvo) : '';
  });
  const [corrigindo, setCorrigindo] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  const editando = !registrada || corrigindo;

  const passo = (direcao: 1 | -1) => {
    const atual = lerNumero(carga) ?? 0;
    setCarga(formatarNumero(direcao === 1 ? degraus.acima(atual) : degraus.abaixo(atual))); // RN-035B
  };

  const salvar = (sensacao: Sensacao) => {
    const qtd = lerNumero(quantidade);
    const kg = usaCarga ? lerNumero(carga) : null;
    if (qtd == null || qtd < 0 || !Number.isInteger(qtd)) return setErro(porTempo ? 'Informe o tempo em segundos.' : 'Informe as repetições.');
    if (kg != null && (kg < 0 || kg > 9999)) return setErro('Carga inválida.');
    setErro(null);
    setCorrigindo(false);
    aoRegistrar({
      exercicioId: exercicio.exercicioId,
      seriePrescritaId: prescrita.id,
      numeroSerie: prescrita.numero,
      cargaKg: kg == null ? null : Math.round(kg * 100) / 100,
      reps: porTempo ? null : qtd,
      tempoSeg: porTempo ? qtd : null,
      sensacao,
      corrigeSerieId: corrigindo ? registrada?.id : null,
    });
  };

  const tipo = ROTULO_TIPO[prescrita.tipo];
  const alvo = porTempo ? 'tempo' : usaCarga ? formatarKg(prescrita.cargaKg) : 'livre';

  return (
    <View style={e.linha}>
      <View style={e.cabecalho}>
        <Text style={e.numero}>{prescrita.numero}</Text>
        <Text style={e.alvo}>
          {alvo}
          {tipo ? <Text style={e.suave}> · {tipo}</Text> : null}
        </Text>
        <Text style={e.suave}>última: {textoUltima(ultima)}</Text>
      </View>

      {!editando && registrada ? (
        <View style={e.registrada}>
          <Text style={registrada.status === 'realizada' ? e.feita : e.pulada}>
            {registrada.status === 'realizada'
              ? `✓ ${textoUltima(registrada)}${indicadorAlvo(exercicio, prescrita, registrada)}`
              : `Pulada${registrada.motivoNaoRealizada ? ` · ${registrada.motivoNaoRealizada}` : ''}`}
          </Text>
          <Pressable accessibilityRole="button" onPress={() => setCorrigindo(true)} hitSlop={8}>
            <Text style={e.link}>corrigir</Text>
          </Pressable>
        </View>
      ) : (
        <>
          {porTempo && (
            <Cronometro alvoMinSeg={exercicio.tempoMinSeg} alvoMaxSeg={exercicio.tempoMaxSeg} aoParar={(seg) => setQuantidade(String(seg))} />
          )}
          <View style={e.entradas}>
            {usaCarga && (
              <View style={e.grupo}>
                <Pressable accessibilityLabel="Diminuir carga" style={e.passo} onPress={() => passo(-1)}>
                  <Text style={e.passoTexto}>−</Text>
                </Pressable>
                <TextInput
                  accessibilityLabel="Carga em kg"
                  style={e.campo}
                  value={carga}
                  onChangeText={setCarga}
                  keyboardType="decimal-pad"
                  selectTextOnFocus
                />
                <Pressable accessibilityLabel="Aumentar carga" style={e.passo} onPress={() => passo(1)}>
                  <Text style={e.passoTexto}>+</Text>
                </Pressable>
              </View>
            )}
            <View style={e.grupo}>
              <TextInput
                accessibilityLabel={porTempo ? 'Tempo em segundos' : 'Repetições'}
                style={e.campo}
                value={quantidade}
                onChangeText={setQuantidade}
                keyboardType="number-pad"
                selectTextOnFocus
              />
              <Text style={e.suave}>{porTempo ? 's' : 'reps'}</Text>
            </View>
          </View>
          <View style={e.sensacoes}>
            {SENSACOES.map((s) => (
              <Pressable key={s} accessibilityRole="button" style={e.sensacao} onPress={() => salvar(s)}>
                <Text style={e.sensacaoTexto}>{ROTULO_SENSACAO[s]}</Text>
              </Pressable>
            ))}
          </View>
          <View style={e.rodape}>
            {erro ? <Text style={e.erro}>{erro}</Text> : <View />}
            {!corrigindo ? (
              <Pressable
                accessibilityRole="button"
                hitSlop={8}
                onPress={() => aoPular({ exercicioId: exercicio.exercicioId, seriePrescritaId: prescrita.id, numeroSerie: prescrita.numero, motivo: null })}
              >
                <Text style={e.link}>pular série</Text>
              </Pressable>
            ) : (
              <Pressable accessibilityRole="button" hitSlop={8} onPress={() => setCorrigindo(false)}>
                <Text style={e.link}>cancelar</Text>
              </Pressable>
            )}
          </View>
        </>
      )}

      {/* RN-037: No talo num exercício "pare no apertado" é aceito, mas avisado na hora */}
      {registrada?.esforcoValor === 'no_talo' && exercicio.limiteEsforco === 'parar_no_apertado' && !editando && (
        <Text style={e.aviso}>⚠ Este exercício era para parar no APERTADO. A série conta para a progressão.</Text>
      )}
    </View>
  );
});

const e = StyleSheet.create({
  linha: { borderTopColor: cores.borda, borderTopWidth: 1, paddingVertical: 10, gap: 8 },
  cabecalho: { flexDirection: 'row', alignItems: 'baseline', gap: 10 },
  numero: { color: cores.texto, fontWeight: '700', width: 18 },
  alvo: { color: cores.texto, fontSize: 15, flex: 1 },
  suave: { color: cores.textoSuave, fontSize: 13 },
  entradas: { flexDirection: 'row', gap: 12, flexWrap: 'wrap' },
  grupo: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  campo: {
    backgroundColor: cores.superficie, borderColor: cores.borda, borderWidth: 1, borderRadius: 10,
    color: cores.texto, fontSize: 18, minWidth: 64, minHeight: 44, textAlign: 'center', paddingHorizontal: 8,
  },
  passo: { backgroundColor: cores.superficie, borderRadius: 10, width: 44, height: 44, alignItems: 'center', justifyContent: 'center' },
  passoTexto: { color: cores.texto, fontSize: 22, fontWeight: '700' },
  sensacoes: { flexDirection: 'row', gap: 8 },
  sensacao: { flex: 1, backgroundColor: cores.superficie, borderColor: cores.primaria, borderWidth: 1, borderRadius: 10, minHeight: 44, alignItems: 'center', justifyContent: 'center' },
  sensacaoTexto: { color: cores.texto, fontWeight: '600' },
  rodape: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  registrada: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  feita: { color: cores.primaria, fontSize: 15, fontWeight: '600' },
  pulada: { color: cores.textoSuave, fontSize: 15 },
  link: { color: cores.primaria, fontSize: 13 },
  erro: { color: cores.erro, fontSize: 13 },
  aviso: { color: '#FBBF24', fontSize: 13 },
});
