import { memo } from 'react';
import { Pressable, Text } from 'react-native';
import { cores } from '../../tema';
import { useEstadoSync } from '../../execucao/useEstadoSync';
import { sincronizador } from '../../execucao/sincronizador';

const plural = (n: number) => (n === 1 ? '1 registro' : `${n} registros`);

/** RN-039D: ✓ tudo salvo / ⏳ N aguardando / ⚠ erro (textos de docs/05, estados padrão). */
export const IndicadorSync = memo(function IndicadorSync() {
  const { aguardando, erro, semConexao } = useEstadoSync();

  if (erro > 0) {
    return (
      <Pressable accessibilityRole="button" onPress={() => void sincronizador.tentarNovamente()}>
        <Text style={{ color: cores.erro, fontSize: 13 }}>⚠ Não foi possível enviar {plural(erro)}. Tentar novamente</Text>
      </Pressable>
    );
  }
  if (aguardando > 0) {
    return (
      <Text style={{ color: cores.textoSuave, fontSize: 13 }}>
        ⏳ {plural(aguardando)} aguardando envio{semConexao ? ' · sem conexão' : ''}
      </Text>
    );
  }
  return <Text style={{ color: cores.primaria, fontSize: 13 }}>✓ tudo salvo</Text>;
});
