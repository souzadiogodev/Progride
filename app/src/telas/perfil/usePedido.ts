import { useCallback, useEffect, useState } from 'react';
import { ErroApi } from '../../api/cliente';

const mensagem = (e: unknown) =>
  e instanceof ErroApi && e.status !== 0 ? e.message : 'Esta função precisa de internet.';

/** Carrega um dado ao abrir a seção e executa ações sobre ele, com erro e "ocupado" na tela. */
export function usePedido<T>(buscar: () => Promise<T>) {
  const [valor, setValor] = useState<T | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  useEffect(() => {
    let ativo = true;
    setErro(null);
    buscar().then((v) => ativo && setValor(v), (e) => ativo && setErro(mensagem(e)));
    return () => {
      ativo = false;
    };
  }, [buscar]);

  /** true se deu certo. */
  const executar = useCallback(async (acao: () => Promise<unknown>) => {
    setOcupado(true);
    setErro(null);
    try {
      await acao();
      return true;
    } catch (e) {
      setErro(mensagem(e));
      return false;
    } finally {
      setOcupado(false);
    }
  }, []);

  return { valor, setValor, erro, ocupado, executar };
}
