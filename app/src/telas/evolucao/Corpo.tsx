import { useMemo, useState } from 'react';
import { ActivityIndicator, StyleSheet, Text, View } from 'react-native';
import { listarAvaliacoes, registrarAvaliacao, type Avaliacao, type Medidas } from '../../api/perfil';
import { useAuth } from '../../auth/AuthContext';
import type { Ponto } from '../../dominio/evolucao';
import { formatarNumero } from '../../formato';
import { cores, estilos } from '../../tema';
import { Botao } from '../Botao';
import { CampoNumero } from '../comum/CampoNumero';
import { Chip } from '../comum/Chip';
import { usePedido } from '../perfil/usePedido';
import { GraficoLinha } from './GraficoLinha';

type Nome = keyof Medidas;
const MEDIDAS: { id: Nome; rotulo: string; unidade: string }[] = [
  { id: 'pesoKg', rotulo: 'Peso', unidade: 'kg' }, { id: 'cinturaCm', rotulo: 'Cintura', unidade: 'cm' },
  { id: 'barrigaCm', rotulo: 'Barriga', unidade: 'cm' }, { id: 'quadrilCm', rotulo: 'Quadril', unidade: 'cm' },
  { id: 'peitoralCm', rotulo: 'Peitoral', unidade: 'cm' }, { id: 'bracoCm', rotulo: 'Braço', unidade: 'cm' },
  { id: 'pernaCm', rotulo: 'Perna', unidade: 'cm' },
];
const VAZIAS: Medidas = { pesoKg: null, cinturaCm: null, barrigaCm: null, quadrilCm: null, peitoralCm: null, bracoCm: null, pernaCm: null };

/** Data sem hora, no fuso do aparelho: "2026-12-29" não pode virar dia 28. */
function lerDia(iso: string) {
  const [ano, mes, dia] = iso.split('-').map(Number);
  return new Date(ano, mes - 1, dia);
}
const dia = (d: Date) => d.toLocaleDateString('pt-BR');
const diferenca = (n: number) => (Math.abs(n) < 0.005 ? 'igual' : `${n > 0 ? '+' : '−'}${formatarNumero(Math.abs(n))}`);

/** A API devolve da mais nova para a mais antiga; o gráfico vai da mais antiga para a mais nova. */
const pontosDa = (avaliacoes: Avaliacao[], medida: Nome): Ponto[] =>
  [...avaliacoes].reverse().flatMap((a) => {
    const valor = a.medidas[medida];
    return valor == null ? [] : [{ chave: a.id, data: lerDia(a.data), valor }];
  });

/** Peso e medidas, comparados com a primeira avaliação e com a anterior (RN-052 a RN-054). */
export function Corpo() {
  const { usuario } = useAuth();
  const { valor, setValor, erro, ocupado, executar } = usePedido(listarAvaliacoes);
  const [escolhida, setEscolhida] = useState<Nome>('pesoKg');
  const [nova, setNova] = useState<Medidas | null>(null);

  const comDados = MEDIDAS.filter((m) => valor?.some((a) => a.medidas[m.id] != null));
  const medida = comDados.find((m) => m.id === escolhida) ?? comDados[0];
  const pontos = useMemo(() => (valor && medida ? pontosDa(valor, medida.id) : []), [valor, medida]);
  const ultimo = pontos[pontos.length - 1];

  const salvar = async () => {
    if (!nova) return;
    if (await executar(async () => { await registrarAvaliacao(nova); setValor(await listarAvaliacoes()); })) setNova(null);
  };

  return (
    <>
      {erro && <Text style={estilos.erro}>{erro}</Text>}
      {!valor && !erro && <ActivityIndicator color={cores.primaria} />}
      {valor && !medida && <Text style={estilos.subtitulo}>Nenhuma medida registrada ainda.</Text>}

      {medida && ultimo && (
        <>
          <View style={e.linha}>
            {comDados.map((m) => <Chip key={m.id} rotulo={m.rotulo} ativo={m.id === medida.id} onPress={() => setEscolhida(m.id)} />)}
          </View>
          <GraficoLinha pontos={pontos} unidade={medida.unidade} />
          {pontos.length > 1 && (
            <Text style={e.texto}>
              {diferenca(ultimo.valor - pontos[0].valor)} desde a primeira ({dia(pontos[0].data)}){'\n'}
              {diferenca(ultimo.valor - pontos[pontos.length - 2].valor)} desde a anterior ({dia(pontos[pontos.length - 2].data)})
            </Text>
          )}
          <View style={e.cartao}>
            {[...pontos].reverse().map((p) => (
              <View key={p.chave} style={e.registro}>
                <Text style={e.data}>{dia(p.data)}</Text>
                <Text style={e.valor}>{formatarNumero(p.valor)} {medida.unidade}</Text>
              </View>
            ))}
          </View>
        </>
      )}

      {valor && !nova && usuario?.consentiuSaude === true && <Botao titulo="Nova avaliação" onPress={() => setNova(VAZIAS)} />}
      {valor && usuario?.consentiuSaude !== true && <Text style={e.nota}>Para registrar peso e medidas, autorize o uso dos dados de saúde no Perfil.</Text>}
      {nova && (
        <View style={[e.cartao, e.formulario]}>
          {/* RN-053 */}
          <Text style={e.nota}>Meça de manhã, em jejum, sempre no mesmo ponto do corpo. Preencha só o que quiser.</Text>
          <View style={e.linha}>
            {MEDIDAS.map((m) => (
              <CampoNumero key={m.id} rotulo={`${m.rotulo} (${m.unidade})`} decimal largura={92} valor={nova[m.id]} aoMudar={(v) => setNova((n) => n && { ...n, [m.id]: v })} />
            ))}
          </View>
          <Botao titulo="Salvar avaliação" onPress={() => void salvar()} carregando={ocupado} />
          <View style={e.linha}>
            <Chip rotulo="Cancelar" desativado={ocupado} onPress={() => setNova(null)} />
          </View>
        </View>
      )}
    </>
  );
}

const e = StyleSheet.create({
  linha: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  texto: { color: cores.texto, fontSize: 15, lineHeight: 22 },
  nota: { color: cores.textoSuave, fontSize: 13 },
  cartao: { backgroundColor: cores.superficie, borderRadius: 16, paddingHorizontal: 14, paddingVertical: 6 },
  formulario: { paddingVertical: 14, gap: 12 },
  registro: { flexDirection: 'row', justifyContent: 'space-between', paddingVertical: 8 },
  data: { color: cores.textoSuave, fontSize: 15 },
  valor: { color: cores.texto, fontSize: 15, fontWeight: '700' },
});
