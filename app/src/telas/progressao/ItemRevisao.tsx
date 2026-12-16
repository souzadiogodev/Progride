import { memo, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import type { AcaoDecisao, ItemRevisao as Item } from '../../api/progressao';
import { formatarNumero } from '../../formato';
import { cores } from '../../tema';
import { CampoNumero } from '../comum/CampoNumero';

type Props = {
  item: Item;
  ocupado: boolean;
  aoDecidir: (item: Item, acao: AcaoDecisao, cargas?: (number | null)[]) => void;
};

/** Visual da regra aplicada pelo motor (RN-043 a RN-049B). */
const REGRA: Record<string, { rotulo: string; cor: string; fundo: string }> = {
  'RN-043': { rotulo: '↑ Sobe', cor: '#4ADE80', fundo: '#163322' },
  'RN-044': { rotulo: '= Mantém', cor: '#CBD5E1', fundo: '#252A33' },
  'RN-046': { rotulo: '↓ Reduz', cor: '#F87171', fundo: '#3A1A1A' },
  'RN-045': { rotulo: 'Deload', cor: '#93C5FD', fundo: '#172338' },
  'RN-047': { rotulo: '🔒 Restrição', cor: '#FBBF24', fundo: '#3A2A0E' },
  'RN-049B': { rotulo: '= Sem registro', cor: '#9AA3B2', fundo: '#252A33' },
};

const STATUS: Record<string, string> = { aprovada: '✓ Aceita', alterada: '✎ Alterada', rejeitada: '= Mantida' };

const kg = (v: number | null) => (v == null ? '—' : formatarNumero(v));

export const ItemRevisao = memo(function ItemRevisao({ item, ocupado, aoDecidir }: Props) {
  const [alterando, setAlterando] = useState(false);
  const [cargas, setCargas] = useState<(number | null)[]>(() => item.series.map((s) => s.depois));
  const regra = REGRA[item.regra] ?? REGRA['RN-044'];
  const pendente = item.status === 'sugerida';
  const mudou = item.series.some((s) => s.antes !== s.depois);

  return (
    <View style={[e.cartao, !pendente && e.decidido]}>
      <View style={e.topo}>
        <View style={{ flex: 1 }}>
          <Text style={e.sessao}>{item.sessao.toUpperCase()}</Text>
          <Text style={e.nome}>{item.exercicio}</Text>
        </View>
        <Text style={[e.regra, { color: regra.cor, backgroundColor: regra.fundo }]}>{regra.rotulo}</Text>
      </View>

      <Text style={e.motivo}>{item.motivo}</Text>

      {/* Carga por série: atual → sugerida */}
      <View style={e.series}>
        {item.series.map((s, i) => (
          <View key={s.seriePrescritaId} style={e.serie}>
            <Text style={e.serieNumero}>{s.tipo === 'back_off' ? 'B' : s.tipo === 'aquecimento' ? 'A' : s.numero}</Text>
            {alterando ? (
              <CampoNumero
                rotulo="kg"
                valor={cargas[i]}
                decimal
                largura={64}
                aoMudar={(v) => setCargas((c) => c.map((x, j) => (j === i ? v : x)))}
              />
            ) : (
              <Text style={e.serieCarga}>
                {s.antes !== s.depois ? <Text style={e.antes}>{kg(s.antes)} → </Text> : null}
                <Text style={[e.depois, s.antes !== s.depois && { color: regra.cor }]}>{kg(s.depois)}</Text>
                <Text style={e.unidade}> kg</Text>
              </Text>
            )}
          </View>
        ))}
      </View>

      {pendente ? (
        alterando ? (
          <View style={e.acoes}>
            <Botaozinho titulo="Cancelar" onPress={() => setAlterando(false)} />
            <Botaozinho titulo="Salvar cargas" destaque disabled={ocupado} onPress={() => aoDecidir(item, 'alterar', cargas)} />
          </View>
        ) : (
          <View style={e.acoes}>
            <Botaozinho titulo="Alterar" onPress={() => setAlterando(true)} />
            {mudou && <Botaozinho titulo="Manter carga" disabled={ocupado} onPress={() => aoDecidir(item, 'manter')} />}
            <Botaozinho titulo={mudou ? 'Aceitar' : 'OK'} destaque disabled={ocupado} onPress={() => aoDecidir(item, 'aceitar')} />
          </View>
        )
      ) : (
        <Text style={e.status}>{STATUS[item.status]}</Text>
      )}
    </View>
  );
});

function Botaozinho({ titulo, onPress, destaque, disabled }: { titulo: string; onPress: () => void; destaque?: boolean; disabled?: boolean }) {
  return (
    <Pressable
      accessibilityRole="button"
      disabled={disabled}
      onPress={onPress}
      style={({ pressed }) => [e.botao, destaque && e.botaoDestaque, (pressed || disabled) && { opacity: 0.6 }]}
    >
      <Text style={[e.botaoTexto, destaque && e.botaoTextoDestaque]}>{titulo}</Text>
    </Pressable>
  );
}

const e = StyleSheet.create({
  cartao: { backgroundColor: '#14171D', borderColor: cores.borda, borderWidth: 1, borderRadius: 16, padding: 14, gap: 10 },
  decidido: { opacity: 0.75 },
  topo: { flexDirection: 'row', alignItems: 'flex-start', gap: 8 },
  sessao: { color: cores.textoSuave, fontSize: 11, fontWeight: '700', letterSpacing: 0.5 },
  nome: { color: cores.texto, fontSize: 17, fontWeight: '800' },
  regra: { fontSize: 13, fontWeight: '800', paddingHorizontal: 10, paddingVertical: 4, borderRadius: 999, overflow: 'hidden' },
  motivo: { color: cores.textoSuave, fontSize: 13 },
  series: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  serie: { flexDirection: 'row', alignItems: 'center', gap: 6, backgroundColor: cores.superficie, borderRadius: 10, paddingHorizontal: 10, paddingVertical: 6 },
  serieNumero: { color: cores.textoSuave, fontWeight: '700', fontSize: 12 },
  serieCarga: { color: cores.texto, fontSize: 15 },
  antes: { color: cores.textoSuave, textDecorationLine: 'line-through' },
  depois: { color: cores.texto, fontWeight: '800' },
  unidade: { color: cores.textoSuave, fontSize: 12 },
  acoes: { flexDirection: 'row', gap: 8, justifyContent: 'flex-end' },
  botao: { borderColor: cores.borda, borderWidth: 1, borderRadius: 10, paddingHorizontal: 14, minHeight: 40, alignItems: 'center', justifyContent: 'center' },
  botaoDestaque: { backgroundColor: cores.primaria, borderColor: cores.primaria },
  botaoTexto: { color: cores.texto, fontWeight: '700' },
  botaoTextoDestaque: { color: cores.textoPrimaria },
  status: { color: cores.primaria, fontWeight: '700', textAlign: 'right' },
});
