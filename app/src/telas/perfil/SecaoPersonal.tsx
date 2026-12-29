import { useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { apagarDiarios, apagarFichas, obterMemoria } from '../../api/personal';
import { cores } from '../../tema';
import { AcaoConfirmada } from '../comum/AcaoConfirmada';
import { Chip } from '../comum/Chip';
import { Secao } from './secoes';
import { usePedido } from './usePedido';

const dia = (iso: string) => new Date(iso).toLocaleDateString('pt-BR');

/** RN-077: o usuário vê e apaga a ficha e o diário do personal com IA. */
export function SecaoPersonal() {
  const { valor, setValor, erro, ocupado, executar } = usePedido(obterMemoria);
  const [aberto, setAberto] = useState<'fichas' | 'diario' | null>(null);
  const apagar = (acao: () => Promise<void>) => executar(async () => { await acao(); setValor(await obterMemoria()); });
  const alternar = (qual: 'fichas' | 'diario') => setAberto((atual) => (atual === qual ? null : qual));
  const [atual, ...anteriores] = valor?.fichas ?? [];

  return (
    <Secao titulo="Personal com IA" ajuda="O que ele anota sobre você para lembrar na próxima conversa." erro={erro}>
      {valor && !atual && valor.diarios.length === 0 && <Text style={e.texto}>Nada anotado ainda.</Text>}
      {atual && (
        <View style={e.bloco}>
          <Text style={e.titulo}>Sua ficha · {dia(atual.criadoEm)}</Text>
          <Text selectable style={e.texto}>{atual.conteudo}</Text>
          {anteriores.length > 0 && (
            <View style={e.linha}><Chip rotulo={`Fichas anteriores (${anteriores.length})`} ativo={aberto === 'fichas'} onPress={() => alternar('fichas')} /></View>
          )}
          {aberto === 'fichas' && anteriores.map((f) => (
            <View key={f.versao}>
              <Text style={e.nota}>{dia(f.criadoEm)}</Text>
              <Text style={e.texto}>{f.conteudo}</Text>
            </View>
          ))}
          <AcaoConfirmada rotulo="Apagar ficha" pergunta="Apagar a ficha e as anteriores? Não dá para desfazer." confirmar="Apagar" desativado={ocupado} aoConfirmar={() => apagar(apagarFichas)} />
        </View>
      )}
      {!!valor?.diarios.length && (
        <View style={e.bloco}>
          <View style={e.linha}><Chip rotulo={`Diário das conversas (${valor.diarios.length})`} ativo={aberto === 'diario'} onPress={() => alternar('diario')} /></View>
          {aberto === 'diario' && valor.diarios.map((d) => (
            <View key={d.id}>
              <Text style={e.nota}>{dia(d.encerradoEm)}</Text>
              <Text style={e.texto}>{d.texto}</Text>
            </View>
          ))}
          <AcaoConfirmada rotulo="Apagar diário" pergunta="Apagar todas as conversas anotadas? Não dá para desfazer." confirmar="Apagar" desativado={ocupado} aoConfirmar={() => apagar(apagarDiarios)} />
        </View>
      )}
    </Secao>
  );
}

const e = StyleSheet.create({
  bloco: { gap: 8 },
  linha: { flexDirection: 'row' },
  titulo: { color: cores.texto, fontSize: 15, fontWeight: '700' },
  texto: { color: cores.texto, fontSize: 14, lineHeight: 20 },
  nota: { color: cores.textoSuave, fontSize: 13 },
});
