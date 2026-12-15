import { useEffect, useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import type { RotasPrivadas } from '../../../App';
import { armazem, type SerieLocal, type SessaoLocal } from '../../execucao/armazem';
import { useDadosTreino } from '../../execucao/DadosTreinoContext';
import { formatarNumero } from '../../formato';
import { cores, estilos } from '../../tema';
import { Botao } from '../Botao';
import { IndicadorSync } from './IndicadorSync';

type Props = NativeStackScreenProps<RotasPrivadas, 'Resumo'>;

type Resumo = { sessao: SessaoLocal; feitas: number; puladas: number; volumeKg: number; minutos: number };

function resumir(sessao: SessaoLocal, series: SerieLocal[]): Resumo {
  const corrigidas = new Set(series.map((s) => s.corrigeSerieId).filter(Boolean));
  const efetivas = series.filter((s) => !corrigidas.has(s.id));
  const feitas = efetivas.filter((s) => s.status === 'realizada');
  const inicio = Date.parse(sessao.iniciadaEm);
  const fim = sessao.concluidaEm ? Date.parse(sessao.concluidaEm) : Date.now();
  return {
    sessao,
    feitas: feitas.length,
    puladas: efetivas.length - feitas.length,
    volumeKg: feitas.reduce((t, s) => t + (s.cargaKg ?? 0) * (s.reps ?? 0), 0), // T06: kg × reps
    minutos: Math.max(1, Math.round((fim - inicio) / 60_000)),
  };
}

/** T06 · Resumo da sessão */
export function ResumoTela({ route, navigation }: Props) {
  const { dados, recarregar } = useDadosTreino();
  const [resumo, setResumo] = useState<Resumo | null>(null);
  const nome = dados?.mesociclo?.sessoes.find((s) => s.id === route.params.sessaoId)?.nome ?? 'Treino';

  useEffect(() => {
    let ativo = true;
    (async () => {
      const sessao = await armazem.sessao(route.params.sessaoExecutadaId);
      if (!sessao) return;
      const series = await armazem.seriesDaSessao(sessao.id);
      if (ativo) setResumo(resumir(sessao, series));
    })();
    return () => {
      ativo = false;
    };
  }, [route.params.sessaoExecutadaId]);

  const voltar = () => {
    void recarregar();
    navigation.popToTop();
  };

  return (
    <View style={[estilos.tela, estilos.conteudo]}>
      <Text style={estilos.titulo}>{nome} concluído</Text>
      <IndicadorSync />
      {resumo && (
        <View style={e.grade}>
          <Item rotulo="Duração" valor={`${resumo.minutos} min`} />
          <Item rotulo="Séries feitas" valor={String(resumo.feitas)} />
          <Item rotulo="Séries puladas" valor={String(resumo.puladas)} />
          <Item rotulo="Volume" valor={`${formatarNumero(resumo.volumeKg)} kg`} />
        </View>
      )}
      {resumo?.sessao.status === 'parcial' && <Text style={estilos.rotulo}>Sessão encerrada parcialmente.</Text>}
      <Botao titulo="Voltar ao início" onPress={voltar} />
    </View>
  );
}

function Item({ rotulo, valor }: { rotulo: string; valor: string }) {
  return (
    <View style={e.item}>
      <Text style={e.valor}>{valor}</Text>
      <Text style={estilos.rotulo}>{rotulo}</Text>
    </View>
  );
}

const e = StyleSheet.create({
  grade: { flexDirection: 'row', flexWrap: 'wrap', gap: 12, marginVertical: 12 },
  item: { backgroundColor: cores.superficie, borderRadius: 12, padding: 16, flexBasis: '47%', flexGrow: 1 },
  valor: { color: cores.texto, fontSize: 24, fontWeight: '700' },
});
