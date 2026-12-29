import { useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { cores } from '../../tema';
import { Chip } from './Chip';

type Props = { rotulo: string; pergunta: string; confirmar: string; aoConfirmar: () => Promise<unknown>; desativado?: boolean };

/** Ação que não tem volta: pergunta na própria tela (caixa de alerta não funciona na web). */
export function AcaoConfirmada({ rotulo, pergunta, confirmar, aoConfirmar, desativado }: Props) {
  const [perguntando, setPerguntando] = useState(false);
  const [ocupado, setOcupado] = useState(false);
  const executar = async () => {
    setOcupado(true);
    await aoConfirmar();
    setOcupado(false);
    setPerguntando(false);
  };
  if (!perguntando) {
    return <View style={e.linha}><Chip rotulo={rotulo} desativado={desativado} onPress={() => setPerguntando(true)} /></View>;
  }
  return (
    <View style={e.pergunta}>
      <Text accessibilityLiveRegion="polite" style={e.texto}>{pergunta}</Text>
      <View style={e.linha}>
        <Chip rotulo={confirmar} ativo desativado={ocupado} onPress={() => void executar()} />
        <Chip rotulo="Cancelar" desativado={ocupado} onPress={() => setPerguntando(false)} />
      </View>
    </View>
  );
}

const e = StyleSheet.create({
  linha: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  pergunta: { gap: 8 },
  texto: { color: cores.texto, fontSize: 14 },
});
