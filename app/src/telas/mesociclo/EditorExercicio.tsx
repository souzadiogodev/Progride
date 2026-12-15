import { memo } from 'react';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import type { LimiteEsforco, SeriePrescrita } from '../../api/tipos';
import type { Acao, ExercicioRascunho } from '../../editor/rascunho';
import { ROTULO_LIMITE } from '../../formato';
import { cores } from '../../tema';
import { CampoNumero } from '../comum/CampoNumero';

type Props = {
  sessao: string;
  exercicio: ExercicioRascunho;
  semana: number;
  travada: number;
  despachar: (a: Acao) => void;
};

const LIMITES: LimiteEsforco[] = ['pode_no_talo', 'ultima_no_talo', 'parar_no_apertado'];
const TIPOS_SERIE: SeriePrescrita['tipo'][] = ['trabalho', 'back_off', 'aquecimento'];
const ROTULO_TIPO: Record<SeriePrescrita['tipo'], string> = { trabalho: 'trabalho', back_off: 'back-off', aquecimento: 'aquec.' };

const proximo = <T,>(lista: T[], atual: T) => lista[(lista.indexOf(atual) + 1) % lista.length];

export const EditorExercicio = memo(function EditorExercicio({ sessao, exercicio: e, semana, travada, despachar }: Props) {
  const porTempo = e.tipoMedida === 'tempo';
  const semCarga = porTempo || e.tipoEquipamento === 'peso_corporal';
  const semanaEditavel = semana > travada;
  // RN-028A: exercício já salvo com série em semana iniciada não pode sair do mesociclo
  const removivel = !e.id || !e.series.some((s) => s.semana <= travada);
  const series = e.series.filter((s) => s.semana === semana);
  const alterar = (campos: Extract<Acao, { tipo: 'exercicio' }>['campos']) =>
    despachar({ tipo: 'exercicio', sessao, exercicio: e.chave, campos });

  return (
    <View style={s.cartao}>
      <View style={s.topo}>
        <Text style={s.nome}>{e.nome}</Text>
        <View style={s.acoes}>
          <Botaozinho rotulo="↑" dica="Mover para cima" onPress={() => despachar({ tipo: 'moverExercicio', sessao, exercicio: e.chave, direcao: -1 })} />
          <Botaozinho rotulo="↓" dica="Mover para baixo" onPress={() => despachar({ tipo: 'moverExercicio', sessao, exercicio: e.chave, direcao: 1 })} />
          {removivel && <Botaozinho rotulo="✕" dica="Remover exercício" onPress={() => despachar({ tipo: 'removerExercicio', sessao, exercicio: e.chave })} />}
        </View>
      </View>

      <View style={s.linha}>
        {porTempo ? (
          <>
            <CampoNumero rotulo="Tempo mín (s)" valor={e.tempoMinSeg} aoMudar={(v) => alterar({ tempoMinSeg: v })} />
            <CampoNumero rotulo="Tempo máx (s)" valor={e.tempoMaxSeg} aoMudar={(v) => alterar({ tempoMaxSeg: v })} />
          </>
        ) : (
          <>
            <CampoNumero rotulo="Reps mín" valor={e.repsMin} aoMudar={(v) => alterar({ repsMin: v })} />
            <CampoNumero rotulo="Reps máx" valor={e.repsMax} aoMudar={(v) => alterar({ repsMax: v })} />
          </>
        )}
        <CampoNumero rotulo="Descanso (s)" valor={e.descansoSeg} aoMudar={(v) => alterar({ descansoSeg: v })} />
        <View style={{ gap: 4 }}>
          <Text style={s.rotulo}>Superset</Text>
          <TextInput
            accessibilityLabel="Letra do superset"
            style={[s.campo, { width: 56 }]}
            value={e.grupoSuperset ?? ''}
            maxLength={2}
            autoCapitalize="characters"
            onChangeText={(t) => alterar({ grupoSuperset: t.trim() ? t.toUpperCase() : null })}
          />
        </View>
      </View>

      {/* RN-026 */}
      <Pressable accessibilityRole="button" style={s.chip} onPress={() => alterar({ limiteEsforco: proximo(LIMITES, e.limiteEsforco) })}>
        <Text style={s.chipTexto}>Limite: {ROTULO_LIMITE[e.limiteEsforco]} ⟳</Text>
      </Pressable>

      <TextInput
        accessibilityLabel="Observação técnica"
        style={[s.campo, s.obs]}
        placeholder="Observação (ex.: não trave o cotovelo, drop-set na última)"
        placeholderTextColor={cores.textoSuave}
        value={e.observacao ?? ''}
        onChangeText={(t) => alterar({ observacao: t })}
        maxLength={500}
        multiline
      />

      <Text style={s.rotulo}>Semana {semana}{semanaEditavel ? '' : ' · travada (já iniciada)'}</Text>
      {series.length === 0 && <Text style={s.rotulo}>Sem séries nesta semana.</Text>}
      {series.map((x) => (
        <View key={x.numero} style={s.serie}>
          <Text style={s.numero}>{x.numero}</Text>
          {!semCarga && (
            <CampoNumero
              rotulo="kg"
              decimal
              valor={x.cargaKg}
              editavel={semanaEditavel}
              aoMudar={(v) => despachar({ tipo: 'serie', sessao, exercicio: e.chave, semana, numero: x.numero, campos: { cargaKg: v } })}
            />
          )}
          <Pressable
            accessibilityRole="button"
            disabled={!semanaEditavel}
            style={[s.chip, !semanaEditavel && { opacity: 0.5 }]}
            onPress={() => despachar({ tipo: 'serie', sessao, exercicio: e.chave, semana, numero: x.numero, campos: { tipo: proximo(TIPOS_SERIE, x.tipo) } })}
          >
            <Text style={s.chipTexto}>{ROTULO_TIPO[x.tipo]}</Text>
          </Pressable>
        </View>
      ))}
      {semanaEditavel && (
        <View style={s.acoes}>
          <Botaozinho rotulo="+ série" dica="Adicionar série" onPress={() => despachar({ tipo: 'adicionarSerie', sessao, exercicio: e.chave, semana })} />
          {series.length > 0 && (
            <Botaozinho rotulo="− série" dica="Remover última série" onPress={() => despachar({ tipo: 'removerSerie', sessao, exercicio: e.chave, semana })} />
          )}
        </View>
      )}
    </View>
  );
});

function Botaozinho({ rotulo, dica, onPress }: { rotulo: string; dica: string; onPress: () => void }) {
  return (
    <Pressable accessibilityRole="button" accessibilityLabel={dica} style={s.botaozinho} onPress={onPress} hitSlop={4}>
      <Text style={s.chipTexto}>{rotulo}</Text>
    </Pressable>
  );
}

const s = StyleSheet.create({
  cartao: { backgroundColor: '#14171D', borderColor: cores.borda, borderWidth: 1, borderRadius: 14, padding: 12, gap: 10 },
  topo: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', gap: 8 },
  nome: { color: cores.texto, fontSize: 16, fontWeight: '700', flex: 1 },
  acoes: { flexDirection: 'row', gap: 6 },
  linha: { flexDirection: 'row', flexWrap: 'wrap', gap: 10 },
  rotulo: { color: cores.textoSuave, fontSize: 12 },
  campo: {
    backgroundColor: cores.superficie, borderColor: cores.borda, borderWidth: 1, borderRadius: 10,
    color: cores.texto, fontSize: 15, minHeight: 42, paddingHorizontal: 10, textAlign: 'center',
  },
  obs: { textAlign: 'left', paddingVertical: 8 },
  chip: { alignSelf: 'flex-start', borderColor: cores.primaria, borderWidth: 1, borderRadius: 999, paddingHorizontal: 12, paddingVertical: 8 },
  chipTexto: { color: cores.texto, fontSize: 13 },
  serie: { flexDirection: 'row', alignItems: 'flex-end', gap: 10 },
  numero: { color: cores.texto, fontWeight: '700', width: 16, paddingBottom: 12 },
  botaozinho: { backgroundColor: cores.superficie, borderRadius: 8, paddingHorizontal: 10, paddingVertical: 6, minWidth: 36, alignItems: 'center' },
});
