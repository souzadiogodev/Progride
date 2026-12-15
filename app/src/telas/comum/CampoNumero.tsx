import { memo, useEffect, useState } from 'react';
import { StyleSheet, Text, TextInput, View } from 'react-native';
import { formatarNumero, lerNumero } from '../../formato';
import { cores } from '../../tema';

type Props = {
  rotulo: string;
  valor: number | null;
  aoMudar: (v: number | null) => void;
  decimal?: boolean;
  editavel?: boolean;
  largura?: number;
};

/** Campo numérico com vírgula; só propaga ao sair do campo, para não re-renderizar o editor a cada tecla. */
export const CampoNumero = memo(function CampoNumero({ rotulo, valor, aoMudar, decimal, editavel = true, largura = 72 }: Props) {
  const [texto, setTexto] = useState(valor == null ? '' : formatarNumero(valor));
  useEffect(() => setTexto(valor == null ? '' : formatarNumero(valor)), [valor]);

  const confirmar = () => {
    const n = lerNumero(texto);
    const ajustado = n == null || n < 0 ? null : decimal ? Math.round(n * 100) / 100 : Math.round(n);
    if (ajustado !== valor) aoMudar(ajustado);
    else setTexto(valor == null ? '' : formatarNumero(valor));
  };

  return (
    <View style={e.grupo}>
      <Text style={e.rotulo}>{rotulo}</Text>
      <TextInput
        accessibilityLabel={rotulo}
        style={[e.campo, { width: largura }, !editavel && e.travado]}
        value={texto}
        editable={editavel}
        onChangeText={setTexto}
        onBlur={confirmar}
        onSubmitEditing={confirmar}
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
