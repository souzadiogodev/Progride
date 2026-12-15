import { useEffect, useState } from 'react';
import { sincronizador, type EstadoSync } from './sincronizador';

/** Estado da fila de envio para o indicador da tela (RN-039D). */
export function useEstadoSync(): EstadoSync {
  const [estado, setEstado] = useState<EstadoSync>({ aguardando: 0, erro: 0, enviando: false, semConexao: false });
  useEffect(() => sincronizador.assinar(setEstado), []);
  return estado;
}
