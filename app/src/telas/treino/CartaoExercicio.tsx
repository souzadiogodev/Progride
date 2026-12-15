import { memo, useMemo } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import type { ExercicioPrescrito, SessaoComSeries } from '../../api/tipos';
import type { Degraus } from '../../dominio/degraus';
import type { SerieLocal } from '../../execucao/armazem';
import { ultimaVez } from '../../execucao/dadosTreino';
import { chaveSerie, type PuloSerie, type RegistroSerie } from '../../execucao/useSessaoExecucao';
import { faixa, ROTULO_LIMITE } from '../../formato';
import { cores } from '../../tema';
import { LinhaSerie } from './LinhaSerie';

type Props = {
  exercicio: ExercicioPrescrito;
  posicao: string;
  semana: number;
  degraus: Degraus;
  recentes: SessaoComSeries[];
  sessaoExecutadaId: string | undefined;
  registradas: Map<string, SerieLocal>;
  aoRegistrar: (e: ExercicioPrescrito, r: RegistroSerie) => void;
  aoPular: (p: PuloSerie) => void;
};

export const CartaoExercicio = memo(function CartaoExercicio(p: Props) {
  const { exercicio, semana, recentes, sessaoExecutadaId } = p;
  const series = useMemo(() => exercicio.series.filter((s) => s.semana === semana), [exercicio.series, semana]);
  const ultima = useMemo(() => ultimaVez(recentes, exercicio.exercicioId, sessaoExecutadaId), [recentes, exercicio.exercicioId, sessaoExecutadaId]);
  const aoRegistrar = useMemo(() => (r: RegistroSerie) => p.aoRegistrar(exercicio, r), [p.aoRegistrar, exercicio]);

  if (series.length === 0) return null;

  return (
    <View style={e.cartao}>
      <Text style={e.posicao}>
        {p.posicao}
        {exercicio.grupoSuperset ? ` · superset ${exercicio.grupoSuperset}` : ''}
      </Text>
      <Text style={e.nome}>{exercicio.nome}</Text>
      <Text style={e.info}>
        {faixa(exercicio)} · {ROTULO_LIMITE[exercicio.limiteEsforco]}
      </Text>
      {/* RN-030: restrição ativa no grupo muscular */}
      {exercicio.alertas.map((a) => (
        <Text key={a} style={e.alerta}>⚠ {a}</Text>
      ))}
      {exercicio.observacao ? <Text style={e.obs}>“{exercicio.observacao}”</Text> : null}
      {series.map((s) => (
        <LinhaSerie
          key={s.id}
          exercicio={exercicio}
          prescrita={s}
          degraus={p.degraus}
          ultima={ultima.get(s.numero)}
          registrada={p.registradas.get(chaveSerie(exercicio.exercicioId, s.numero))}
          aoRegistrar={aoRegistrar}
          aoPular={p.aoPular}
        />
      ))}
    </View>
  );
});

const e = StyleSheet.create({
  cartao: { backgroundColor: '#14171D', borderColor: cores.borda, borderWidth: 1, borderRadius: 16, padding: 16, gap: 4 },
  posicao: { color: cores.textoSuave, fontSize: 12 },
  nome: { color: cores.texto, fontSize: 19, fontWeight: '700' },
  info: { color: cores.textoSuave, fontSize: 14, marginBottom: 4 },
  alerta: { color: '#FBBF24', fontSize: 13 },
  obs: { color: cores.textoSuave, fontSize: 13, fontStyle: 'italic' },
});
