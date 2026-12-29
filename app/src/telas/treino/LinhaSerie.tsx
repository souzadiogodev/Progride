import { memo, useEffect, useState } from 'react';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import type { ExercicioPrescrito, SerieExecutada, SeriePrescrita, Sensacao } from '../../api/tipos';
import type { Degraus } from '../../dominio/degraus';
import type { SerieLocal } from '../../execucao/armazem';
import type { PuloSerie, RegistroSerie } from '../../execucao/useSessaoExecucao';
import { faixa, formatarNumero, lerNumero, numeroParaCampo, ROTULO_SENSACAO, ROTULO_SENSACAO_CURTO } from '../../formato';
import { cores } from '../../tema';
import { Cronometro } from './Cronometro';

type Props = {
  exercicio: ExercicioPrescrito;
  prescrita: SeriePrescrita;
  degraus: Degraus;
  ultima: SerieExecutada | undefined;
  registrada: SerieLocal | undefined;
  /** Só no substituto (RN-015A): a carga prescrita é de outro equipamento. null = sem sugestão. */
  cargaInicial?: number | null;
  aoRegistrar: (r: RegistroSerie) => void;
  aoPular: (p: PuloSerie) => void;
  /** Série da vez: aberta com os campos grandes. As outras ficam compactas (toque para abrir). */
  daVez: boolean;
};

const SENSACOES: Sensacao[] = ['sobrou', 'apertado', 'no_talo'];
const ROTULO_TIPO: Record<SeriePrescrita['tipo'], string> = { aquecimento: 'Aquecimento', trabalho: '', back_off: 'Back-off (mais leve)' };
const SELO_TIPO: Record<SeriePrescrita['tipo'], string | null> = { aquecimento: 'A', trabalho: null, back_off: 'B' };
/** Cores da escala de esforço (RN-036): verde folga, amarelo apertado, vermelho limite. */
const COR_SENSACAO: Record<Sensacao, string> = { sobrou: '#4ADE80', apertado: '#FBBF24', no_talo: '#F87171' };
const DICA_SENSACAO: Record<Sensacao, string> = { sobrou: 'dava +2', apertado: 'dava +1', no_talo: 'não dava mais' };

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

export const LinhaSerie = memo(function LinhaSerie({ exercicio, prescrita, degraus, ultima, registrada, cargaInicial, aoRegistrar, aoPular, daVez }: Props) {
  const porTempo = exercicio.tipoMedida === 'tempo';
  // Decide pelo exercício feito, não pela prescrição: sem meta de carga, o peso real ainda precisa ser registrado (RN-035).
  const usaCarga = exercicio.tipoMedida === 'carga_reps' && exercicio.tipoEquipamento !== 'peso_corporal';
  // RN-035: carga e reps já vêm com o alvo (ou com a última vez, se não houver alvo)
  const [carga, setCarga] = useState(() => {
    const inicial = cargaInicial !== undefined ? cargaInicial : prescrita.cargaKg ?? ultima?.cargaKg;
    return inicial != null ? numeroParaCampo(inicial) : '';
  });
  const [quantidade, setQuantidade] = useState(() => {
    const alvo = porTempo ? exercicio.tempoMaxSeg ?? exercicio.tempoMinSeg : exercicio.repsMax ?? exercicio.repsMin;
    return alvo != null ? String(alvo) : '';
  });
  const [corrigindo, setCorrigindo] = useState(false);
  const [abertaManual, setAbertaManual] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  // Ao registrar, a linha fecha e a próxima série abre sozinha.
  useEffect(() => { if (registrada) setAbertaManual(false); }, [registrada]);

  const editando = corrigindo || (!registrada && (daVez || abertaManual));

  /** A correção parte do que foi registrado, não da meta. */
  const corrigir = () => {
    if (registrada?.status === 'realizada') {
      setCarga(registrada.cargaKg != null ? numeroParaCampo(registrada.cargaKg) : '');
      setQuantidade(String((porTempo ? registrada.tempoSeg : registrada.reps) ?? ''));
    }
    setErro(null);
    setCorrigindo(true);
  };

  const passoCarga = (direcao: 1 | -1) => {
    const atual = lerNumero(carga) ?? 0;
    setCarga(numeroParaCampo(direcao === 1 ? degraus.acima(atual) : degraus.abaixo(atual))); // RN-035B
  };
  const passoQtd = (direcao: 1 | -1) => {
    const atual = lerNumero(quantidade) ?? 0;
    setQuantidade(String(Math.max(0, atual + direcao * (porTempo ? 5 : 1))));
  };

  const salvar = (sensacao: Sensacao) => {
    const qtd = lerNumero(quantidade);
    const kg = usaCarga ? lerNumero(carga) : null;
    if (qtd == null || qtd < 0 || !Number.isInteger(qtd)) return setErro(porTempo ? 'Informe o tempo em segundos.' : 'Informe as repetições.');
    if (usaCarga && kg == null) return setErro('Informe o peso.');
    if (kg != null && (kg < 0 || kg > 9999)) return setErro('Peso inválido.');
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

  const selo = SELO_TIPO[prescrita.tipo];
  const meta = `${usaCarga && prescrita.cargaKg != null ? `${formatarNumero(prescrita.cargaKg)} kg × ` : ''}${faixa(exercicio)}`;
  const feita = registrada?.status === 'realizada';

  return (
    <View style={[e.linha, editando && e.linhaAberta, feita && !editando && e.linhaFeita]}>
      {/* Linha compacta: Série | Anterior | Meta (ou o que foi feito) */}
      <View style={e.resumo}>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={`Abrir série ${prescrita.numero}`}
        onPress={() => (registrada ? corrigir() : setAbertaManual(true))}
        style={e.resumoToque}
      >
        <View style={[e.selo, feita && e.seloFeito, editando && e.seloDaVez]}>
          <Text style={[e.seloTexto, (feita || editando) && e.seloTextoEscuro]}>{feita && !editando ? '✓' : selo ?? prescrita.numero}</Text>
        </View>
        <Text style={[e.col, e.colAnterior]} numberOfLines={1}>{textoUltima(ultima)}</Text>
        {!editando && registrada ? (
          <View style={e.colMeta}>
            <Text style={feita ? e.feita : e.pulada} numberOfLines={1}>
              {feita ? `${textoFeito(registrada)}${indicadorAlvo(exercicio, prescrita, registrada)}` : 'Pulada'}
            </Text>
            {feita && registrada.esforcoValor ? (
              <Text style={[e.etiqueta, { color: COR_SENSACAO[registrada.esforcoValor] }]}>{ROTULO_SENSACAO[registrada.esforcoValor]}</Text>
            ) : null}
          </View>
        ) : (
          <Text style={[e.col, e.colMeta, e.meta]} numberOfLines={1}>{meta}</Text>
        )}
      </Pressable>
        {!editando && registrada ? (
          <Pressable accessibilityRole="button" accessibilityLabel={`Editar série ${prescrita.numero}`} onPress={corrigir} hitSlop={10} style={e.botaoEditar}>
            <Text style={e.link}>editar</Text>
          </Pressable>
        ) : null}
      </View>

      {ROTULO_TIPO[prescrita.tipo] && editando ? <Text style={e.tipo}>{ROTULO_TIPO[prescrita.tipo]}</Text> : null}

      {editando && (
        <View style={e.editor}>
          {porTempo && (
            <Cronometro alvoMinSeg={exercicio.tempoMinSeg} alvoMaxSeg={exercicio.tempoMaxSeg} aoContar={(seg) => setQuantidade(String(seg))} />
          )}
          <View style={e.entradas}>
            {usaCarga && (
              <Campo
                rotulo="PESO (kg)"
                valor={carga}
                aoMudar={setCarga}
                aoPasso={passoCarga}
                teclado="decimal-pad"
                dica={prescrita.cargaKg != null ? `meta ${formatarNumero(prescrita.cargaKg)}` : cargaInicial != null ? 'para começar' : 'sem meta'}
              />
            )}
            <Campo
              rotulo={porTempo ? 'TEMPO (s)' : 'REPS'}
              valor={quantidade}
              aoMudar={setQuantidade}
              aoPasso={passoQtd}
              teclado="number-pad"
              dica={faixa(exercicio) ? `meta ${faixa(exercicio)}` : ''}
            />
          </View>

          <Text style={e.pergunta}>Como foi? <Text style={e.suave}>(toque para salvar)</Text></Text>
          <View style={e.sensacoes}>
            {SENSACOES.map((s) => (
              <Pressable
                key={s}
                accessibilityRole="button"
                accessibilityLabel={`Salvar: ${ROTULO_SENSACAO[s]}`}
                style={({ pressed }) => [e.sensacao, { borderColor: COR_SENSACAO[s] }, pressed && { backgroundColor: COR_SENSACAO[s] + '33' }]}
                onPress={() => salvar(s)}
              >
                <Text style={[e.sensacaoTexto, { color: COR_SENSACAO[s] }]}>{ROTULO_SENSACAO[s]}</Text>
                <Text style={e.sensacaoDica}>{DICA_SENSACAO[s]}</Text>
              </Pressable>
            ))}
          </View>

          <View style={e.rodape}>
            {erro ? <Text style={e.erro}>{erro}</Text> : <View />}
            {corrigindo ? (
              <Pressable accessibilityRole="button" hitSlop={10} onPress={() => setCorrigindo(false)}>
                <Text style={e.link}>cancelar</Text>
              </Pressable>
            ) : (
              <Pressable
                accessibilityRole="button"
                hitSlop={10}
                onPress={() => aoPular({ exercicioId: exercicio.exercicioId, seriePrescritaId: prescrita.id, numeroSerie: prescrita.numero, motivo: null })}
              >
                <Text style={e.linkSuave}>pular esta série</Text>
              </Pressable>
            )}
          </View>
        </View>
      )}

      {/* RN-037: No talo num exercício "pare no apertado" é aceito, mas avisado na hora */}
      {registrada?.esforcoValor === 'no_talo' && exercicio.limiteEsforco === 'parar_no_apertado' && !editando && (
        <Text style={e.aviso}>⚠ Este exercício era para parar no APERTADO. A série conta para a progressão.</Text>
      )}
    </View>
  );
});

const textoFeito = (s: SerieLocal) =>
  s.tempoSeg != null ? `${s.tempoSeg} s` : `${s.cargaKg != null ? `${formatarNumero(s.cargaKg)} kg × ` : ''}${s.reps ?? ''}`;

type PropsCampo = {
  rotulo: string;
  valor: string;
  aoMudar: (v: string) => void;
  aoPasso: (d: 1 | -1) => void;
  teclado: 'decimal-pad' | 'number-pad';
  dica: string;
};

/** Campo numérico grande com rótulo em cima, − / + dos lados e a meta embaixo. */
function Campo({ rotulo, valor, aoMudar, aoPasso, teclado, dica }: PropsCampo) {
  return (
    <View style={e.campoBloco}>
      <Text style={e.campoRotulo}>{rotulo}</Text>
      <View style={e.campoLinha}>
        <Pressable accessibilityLabel={`Diminuir ${rotulo}`} style={e.passo} onPress={() => aoPasso(-1)}>
          <Text style={e.passoTexto}>−</Text>
        </Pressable>
        <TextInput
          accessibilityLabel={rotulo}
          style={e.campo}
          value={valor}
          onChangeText={aoMudar}
          keyboardType={teclado}
          selectTextOnFocus
        />
        <Pressable accessibilityLabel={`Aumentar ${rotulo}`} style={e.passo} onPress={() => aoPasso(1)}>
          <Text style={e.passoTexto}>+</Text>
        </Pressable>
      </View>
      {dica ? <Text style={e.campoDica}>{dica}</Text> : null}
    </View>
  );
}

/** Cabeçalho da tabela de séries (usado pelo cartão do exercício). */
export function CabecalhoSeries({ porTempo }: { porTempo: boolean }) {
  return (
    <View style={[e.resumo, e.cabecalho]}>
      <Text style={[e.cabecalhoTexto, { width: 32, textAlign: 'center' }]}>SÉRIE</Text>
      <Text style={[e.cabecalhoTexto, e.colAnterior]}>ÚLTIMA VEZ</Text>
      <Text style={[e.cabecalhoTexto, e.colMeta]}>{porTempo ? 'META' : 'META (PESO × REPS)'}</Text>
    </View>
  );
}

const e = StyleSheet.create({
  linha: { borderRadius: 12, paddingHorizontal: 8, paddingVertical: 8, gap: 10 },
  linhaAberta: { backgroundColor: cores.superficie, borderColor: cores.primaria, borderWidth: 1 },
  linhaFeita: { opacity: 0.9 },
  resumo: { flexDirection: 'row', alignItems: 'center', gap: 10, minHeight: 36 },
  resumoToque: { flex: 1, flexDirection: 'row', alignItems: 'center', gap: 10, minHeight: 36 },
  botaoEditar: { paddingHorizontal: 10, paddingVertical: 8, borderRadius: 8, borderWidth: 1, borderColor: cores.primaria },
  cabecalho: { paddingHorizontal: 8, minHeight: 20, marginTop: 6 },
  cabecalhoTexto: { color: cores.textoSuave, fontSize: 11, fontWeight: '700', letterSpacing: 0.5 },
  selo: { width: 32, height: 32, borderRadius: 16, backgroundColor: cores.superficie, borderColor: cores.borda, borderWidth: 1, alignItems: 'center', justifyContent: 'center' },
  seloFeito: { backgroundColor: cores.primaria, borderColor: cores.primaria },
  seloDaVez: { backgroundColor: cores.texto, borderColor: cores.texto },
  seloTexto: { color: cores.texto, fontWeight: '700' },
  seloTextoEscuro: { color: cores.textoPrimaria },
  col: { fontSize: 15 },
  colAnterior: { width: 92, color: cores.textoSuave },
  colMeta: { flex: 1, flexDirection: 'row', alignItems: 'center', gap: 8 },
  meta: { color: cores.texto, fontWeight: '600' },
  feita: { color: cores.texto, fontSize: 15, fontWeight: '700' },
  pulada: { color: cores.textoSuave, fontSize: 15, fontStyle: 'italic' },
  etiqueta: { fontSize: 12, fontWeight: '700' },
  tipo: { color: '#93C5FD', fontSize: 13, fontWeight: '600', marginLeft: 42 },
  editor: { gap: 12 },
  entradas: { flexDirection: 'row', gap: 12 },
  campoBloco: { flex: 1, gap: 4 },
  campoRotulo: { color: cores.textoSuave, fontSize: 12, fontWeight: '700', letterSpacing: 0.5, textAlign: 'center' },
  campoLinha: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  campo: {
    flex: 1, backgroundColor: cores.fundo, borderColor: cores.borda, borderWidth: 1, borderRadius: 10,
    color: cores.texto, fontSize: 24, fontWeight: '700', minHeight: 52, textAlign: 'center', paddingHorizontal: 4, minWidth: 0,
  },
  campoDica: { color: cores.textoSuave, fontSize: 12, textAlign: 'center' },
  passo: { backgroundColor: cores.borda, borderRadius: 10, width: 40, height: 52, alignItems: 'center', justifyContent: 'center' },
  passoTexto: { color: cores.texto, fontSize: 22, fontWeight: '700' },
  pergunta: { color: cores.texto, fontSize: 14, fontWeight: '600' },
  suave: { color: cores.textoSuave, fontWeight: '400' },
  sensacoes: { flexDirection: 'row', gap: 8 },
  sensacao: { flex: 1, borderWidth: 2, borderRadius: 12, minHeight: 56, alignItems: 'center', justifyContent: 'center', paddingVertical: 6 },
  sensacaoTexto: { fontWeight: '800', fontSize: 15 },
  sensacaoDica: { color: cores.textoSuave, fontSize: 11 },
  rodape: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  link: { color: cores.primaria, fontSize: 13, fontWeight: '600' },
  linkSuave: { color: cores.textoSuave, fontSize: 13, textDecorationLine: 'underline' },
  erro: { color: cores.erro, fontSize: 13 },
  aviso: { color: '#FBBF24', fontSize: 13, marginLeft: 42 },
});
