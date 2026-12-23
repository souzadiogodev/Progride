import { memo, useEffect, useState } from 'react';
import { StyleSheet, Text, TextInput, View } from 'react-native';
import { lerNumero, numeroParaCampo } from '../../formato';
import { cores } from '../../tema';

const paraTexto = (valor: number | null) => (valor == null ? '' : numeroParaCampo(valor));

type Props = {
  rotulo: string;
  valor: number | null;
  aoMudar: (v: number | null) => void;
  decimal?: boolean;
  editavel?: boolean;
  largura?: number;
};

/** Campo numérico com vírgula. Propaga a cada tecla: um botão tocado com o teclado aberto não tira o foco do campo. */
export const CampoNumero = memo(function CampoNumero({ rotulo, valor, aoMudar, decimal, editavel = true, largura = 72 }: Props) {
  const [texto, setTexto] = useState(paraTexto(valor));

  const ler = (t: string) => {
    const n = lerNumero(t);
    return n == null || n < 0 ? null : decimal ? Math.round(n * 100) / 100 : Math.round(n);
  };

  // Só reescreve quando o valor mudou por fora; senão apagaria a vírgula de quem está digitando "2,".
  useEffect(() => setTexto((t) => (ler(t) === valor ? t : paraTexto(valor))), [valor]);

  const mudar = (t: string) => {
    setTexto(t);
    const n = ler(t);
    if (n !== valor) aoMudar(n);
  };

  const arrumar = () => setTexto(paraTexto(valor));

  return (
    <View style={e.grupo}>
      <Text style={e.rotulo}>{rotulo}</Text>
      <TextInput
        accessibilityLabel={rotulo}
        style={[e.campo, { width: largura }, !editavel && e.travado]}
        value={texto}
        editable={editavel}
        onChangeText={mudar}
        onBlur={arrumar}
        keyboardType={decimal ? 'decimal-pad' : 'number-pad'}
        selectTextOnFocus
      />
    </View>
  );
});

const e = StyleSheet.create({
  grupo: { gap: 4 },
  rotulo: { color: cores.textoSuave, fontSize: 12 },
  campo: {
    backgroundColor: cores.superficie, borderColor: cores.borda, borderWidth: 1, borderRadius: 10,
    color: cores.texto, fontSize: 16, minHeight: 42, textAlign: 'center', paddingHorizontal: 6,
  },
  travado: { opacity: 0.5 },
});
