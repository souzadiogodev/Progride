import { memo, useCallback, useEffect, useMemo, useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import type { ExercicioPrescrito, SeriePrescrita, SessaoComSeries, Substituto } from '../../api/tipos';
import type { Degraus } from '../../dominio/degraus';
import type { SerieLocal } from '../../execucao/armazem';
import { ultimaVez } from '../../execucao/dadosTreino';
import type { PuloSerie, RegistroSerie } from '../../execucao/useSessaoExecucao';
import { faixa, ROTULO_LIMITE } from '../../formato';
import { cores } from '../../tema';
import { AcoesExercicio } from './AcoesExercicio';
import { LinhaSerie } from './LinhaSerie';

type Props = {
  exercicio: ExercicioPrescrito;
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
  const aoRegistrar = useCallback((r: RegistroSerie) => p.aoRegistrar(exercicio, r), [p.aoRegistrar, exercicio]);

  // RN-041: a dor fica ligada ao exercício em uso e à última série feita dele, se houver
  const registrarDor = useCallback(async (descricao: string) => {
    const ultimaFeita = series.map((s) => registradas.get(s.id)).filter((s): s is SerieLocal => s?.exercicioId === feito.exercicioId).pop();
    await p.aoRegistrarDor(feito.exercicioId, descricao, ultimaFeita?.id ?? null);
  }, [feito.exercicioId, p.aoRegistrarDor, registradas, series]);

  if (series.length === 0) return null;

  return (
    <View style={e.cartao}>
      <Text style={e.posicao}>
        {p.posicao}
        {exercicio.grupoSuperset ? ` · superset ${exercicio.grupoSuperset}` : ''}
      </Text>
      <Text style={e.nome}>{feito.nome}</Text>
      {substituto && <Text style={e.troca}>no lugar de {exercicio.nome}</Text>}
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
          // Trocar o exercício recria a linha: carga inicial e degraus passam a ser do substituto.
          key={`${s.id}-${feito.exercicioId}`}
          exercicio={feito}
          prescrita={substituto ? { ...s, cargaKg: null } : s}
          cargaInicial={substituto ? null : undefined}
          degraus={p.degraus(feito.tipoEquipamento)}
          ultima={ultima.get(s.numero)}
          registrada={registradas.get(s.id)}
          aoRegistrar={aoRegistrar}
          aoPular={p.aoPular}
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
  cartao: { backgroundColor: '#14171D', borderColor: cores.borda, borderWidth: 1, borderRadius: 16, padding: 16, gap: 4 },
  posicao: { color: cores.textoSuave, fontSize: 12 },
  nome: { color: cores.texto, fontSize: 19, fontWeight: '700' },
  troca: { color: cores.primaria, fontSize: 13 },
  info: { color: cores.textoSuave, fontSize: 14, marginBottom: 4 },
  alerta: { color: '#FBBF24', fontSize: 13 },
  obs: { color: cores.textoSuave, fontSize: 13, fontStyle: 'italic' },
});
