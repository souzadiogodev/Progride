import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { degrausPorEquipamento } from '../dominio/degraus';
import { carregarDadosTreino, type DadosTreino } from './dadosTreino';
import { sincronizador } from './sincronizador';

type Contexto = {
  dados: DadosTreino | null;
  carregando: boolean;
  erro: string | null;
  degraus: ReturnType<typeof degrausPorEquipamento>;
  recarregar: () => Promise<void>;
};

const DadosTreinoCtx = createContext<Contexto | null>(null);

/** Mesociclo ativo + incrementos + histórico recente, compartilhados entre Hoje e Treino em execução. */
export function DadosTreinoProvider({ children }: { children: ReactNode }) {
  const [dados, setDados] = useState<DadosTreino | null>(null);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState<string | null>(null);

  const recarregar = useCallback(async () => {
    setCarregando(true);
    try {
      setDados(await carregarDadosTreino());
      setErro(null);
    } catch {
      setErro('Servidor indisponível no momento.');
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => {
    sincronizador.iniciar();
    void recarregar();
    return () => sincronizador.parar();
  }, [recarregar]);

  const degraus = useMemo(() => degrausPorEquipamento(dados?.incrementos ?? []), [dados?.incrementos]);
  const valor = useMemo(() => ({ dados, carregando, erro, degraus, recarregar }), [dados, carregando, erro, degraus, recarregar]);

  return <DadosTreinoCtx.Provider value={valor}>{children}</DadosTreinoCtx.Provider>;
}

export function useDadosTreino(): Contexto {
  const c = useContext(DadosTreinoCtx);
  if (!c) throw new Error('useDadosTreino fora do DadosTreinoProvider');
  return c;
}
