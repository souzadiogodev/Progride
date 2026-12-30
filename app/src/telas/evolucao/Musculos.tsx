import { useCallback, useMemo, useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, View } from 'react-native';
import { obterMapaMuscular, type GrupoTrabalhado } from '../../api/evolucao';
import { obterDados } from '../../api/perfil';
import { formatarNumero } from '../../formato';
import { cores, estilos } from '../../tema';
import { Chip } from '../comum/Chip';
import { usePedido } from '../perfil/usePedido';
import { DesenhoCorpo } from './DesenhoCorpo';
import { corpoDe } from './musculosDoCorpo';

/** Um tom só, do mais apagado ao mais forte. Informativo: não diz se é pouco ou muito (RN-057). */
const FAIXAS = [
  { ate: 0, cor: '#3D4350', rotulo: 'sem treino' },
  { ate: 4.5, cor: '#1C6B3C', rotulo: 'menos de 5' },
  { ate: 9.5, cor: '#2FA45D', rotulo: '5 a 9,5' },
  { ate: Infinity, cor: '#7CF5A8', rotulo: '10 ou mais' },
];
const corDe = (series: number) => FAIXAS.find((f) => series <= f.ate)!.cor;
const emSeries = (n: number) => `${formatarNumero(n)} ${n === 1 ? 'série' : 'séries'}`;

/** Mapa muscular da semana do mesociclo ativo (RN-057). */
export function Musculos() {
  const [semana, setSemana] = useState<number | null>(null);
  const [escolhido, setEscolhido] = useState<string | null>(null);
  // Embrulhado para separar "ainda carregando" de "não há mesociclo ativo".
  const { valor, erro } = usePedido(useCallback(async () => ({ mapa: await obterMapaMuscular(semana) }), [semana]));
  const mapa = valor?.mapa;
  const perfil = usePedido(obterDados);
  const corpo = corpoDe(perfil.valor?.sexo);

  const corPorGrupo = useMemo(() => new Map(mapa?.grupos.map((g) => [g.grupoMuscularId, corDe(g.series)])), [mapa]);
  const cor = useCallback((id: string) => corPorGrupo.get(id) ?? cores.borda, [corPorGrupo]);
  const alternar = useCallback((id: string) => setEscolhido((atual) => (atual === id ? null : id)), []);

  // Espera o perfil para o desenho não trocar na frente da pessoa; se ele falhar, o mapa aparece assim mesmo.
  if (!erro && !perfil.valor && !perfil.erro) return <ActivityIndicator color={cores.primaria} />;
  if (!valor) return erro ? <Text style={estilos.erro}>{erro}</Text> : <ActivityIndicator color={cores.primaria} />;
  if (!mapa) return <Text style={estilos.subtitulo}>O mapa mostra a semana do mesociclo ativo, e você não tem nenhum agora.</Text>;

  const pedida = semana ?? mapa.semana;
  const carregando = pedida !== mapa.semana && !erro;
  const treinados = mapa.grupos.filter((g) => g.series > 0);
  const parados = mapa.grupos.filter((g) => g.series === 0);
  const detalhe = mapa.grupos.find((g) => g.grupoMuscularId === escolhido);

  return (
    <>
      <View style={e.linha}>
        {Array.from({ length: mapa.semanasTotal }, (_, i) => i + 1).map((n) => (
          <Chip key={n} rotulo={`Semana ${n}`} ativo={n === pedida} onPress={() => setSemana(n)} />
        ))}
      </View>
      {erro && <Text style={estilos.erro}>{erro}</Text>}

      <View style={carregando && e.carregando}>
        <View style={e.cartao}>
          <View style={e.corpos}>
            <View style={e.corpo}>
              <DesenhoCorpo lado={corpo.frente} descricao="Corpo de frente. Os números estão na lista abaixo." cor={cor} escolhido={escolhido} aoTocar={alternar} />
            </View>
            <View style={e.corpo}>
              <DesenhoCorpo lado={corpo.costas} descricao="Corpo de costas. Os números estão na lista abaixo." cor={cor} escolhido={escolhido} aoTocar={alternar} />
            </View>
          </View>
          <View style={[e.linha, e.legenda]}>
            {FAIXAS.map((f) => (
              <View key={f.rotulo} style={e.itemLegenda}>
                <View style={[e.amostra, { backgroundColor: f.cor }]} />
                <Text style={e.nota}>{f.rotulo}</Text>
              </View>
            ))}
          </View>
          {detalhe ? <Detalhe grupo={detalhe} /> : <Text style={e.nota}>Toque num músculo para ver o que contou.</Text>}
        </View>

        <Text accessibilityRole="header" style={e.secao}>Séries da semana {mapa.semana}</Text>
        <Text style={e.nota}>Cada série vale 1 para o músculo principal e 0,5 para o que ajuda.</Text>
        {treinados.length === 0 && <Text style={e.vazio}>Nenhuma série registrada nesta semana.</Text>}
        {treinados.length > 0 && (
          <View style={[e.cartao, e.lista]}>
            {treinados.map((g) => (
              <Pressable
                key={g.grupoMuscularId}
                accessibilityRole="button"
                accessibilityState={{ expanded: g.grupoMuscularId === escolhido }}
                style={e.grupo}
                onPress={() => alternar(g.grupoMuscularId)}
              >
                <View style={e.itemGrupo}>
                  <View style={[e.amostra, { backgroundColor: corDe(g.series) }]} />
                  <Text style={e.nome}>{g.nome}</Text>
                  <Text style={e.valor}>{formatarNumero(g.series)}</Text>
                </View>
                {g.grupoMuscularId === escolhido && <Exercicios grupo={g} />}
              </Pressable>
            ))}
          </View>
        )}

        {treinados.length > 0 && parados.length > 0 && (
          <>
            <Text accessibilityRole="header" style={e.secao}>Sem treino nesta semana</Text>
            <Text style={e.parados}>{parados.map((g) => g.nome).join(', ')}</Text>
          </>
        )}
      </View>
    </>
  );
}

function Detalhe({ grupo }: { grupo: GrupoTrabalhado }) {
  return (
    <View accessibilityLiveRegion="polite" style={e.detalhe}>
      <Text style={e.valor}>{grupo.nome}: {grupo.series === 0 ? 'sem treino' : emSeries(grupo.series)}</Text>
      <Exercicios grupo={grupo} />
    </View>
  );
}

function Exercicios({ grupo }: { grupo: GrupoTrabalhado }) {
  return grupo.exercicios.map((x) => (
    <Text key={x.exercicioId} style={e.nota}>{x.nome}: {formatarNumero(x.series)}{x.principal ? '' : ' (ajudando)'}</Text>
  ));
}

const e = StyleSheet.create({
  linha: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  carregando: { opacity: 0.5 },
  cartao: { backgroundColor: cores.superficie, borderRadius: 16, padding: 14, gap: 12 },
  corpos: { flexDirection: 'row', justifyContent: 'center', gap: 4 },
  corpo: { flex: 1, maxWidth: 220, aspectRatio: 0.5 },
  legenda: { justifyContent: 'center', columnGap: 14, rowGap: 6 },
  itemLegenda: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  amostra: { width: 12, height: 12, borderRadius: 3 },
  nota: { color: cores.textoSuave, fontSize: 13 },
  detalhe: { gap: 4 },
  secao: { color: cores.texto, fontSize: 18, fontWeight: '700', marginTop: 20, marginBottom: 4 },
  vazio: { color: cores.texto, fontSize: 15, marginTop: 8 },
  lista: { paddingVertical: 4, gap: 0, marginTop: 10 },
  grupo: { paddingVertical: 10, gap: 4 },
  itemGrupo: { flexDirection: 'row', alignItems: 'center', gap: 10 },
  nome: { flex: 1, color: cores.texto, fontSize: 15 },
  valor: { color: cores.texto, fontSize: 15, fontWeight: '700' },
  parados: { color: cores.textoSuave, fontSize: 15, lineHeight: 22 },
});
