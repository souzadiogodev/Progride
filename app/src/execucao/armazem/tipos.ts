import type { OcorrenciaDor, SerieExecutada, SessaoExecutada } from '../../api/tipos';

// RN-039B: fila de envio de cada registro.
export type StatusSync = 'pendente' | 'enviando' | 'sincronizada' | 'erro';

export type SessaoLocal = SessaoExecutada & { syncStatus: StatusSync; tentativas: number };
export type SerieLocal = SerieExecutada & { syncStatus: StatusSync; tentativas: number; erroMensagem: string | null };

export type DorLocal = OcorrenciaDor & { syncStatus: StatusSync; tentativas: number };

export type Pendentes = { sessoes: SessaoLocal[]; series: SerieLocal[]; dores: DorLocal[] };
export type ContagemFila = { aguardando: number; erro: number };

/**
 * Armazenamento local do treino em execução (ADR-004, ADR-010).
 * Celular: SQLite. Web/PWA: localStorage. Toda gravação volta a status "pendente".
 */
export interface ArmazemExecucao {
  salvarSessao(s: SessaoExecutada): Promise<void>;
  salvarSerie(s: SerieExecutada): Promise<void>;
  /** RN-041: append-only, como as séries. */
  salvarDor(d: OcorrenciaDor): Promise<void>;
  sessao(id: string): Promise<SessaoLocal | null>;
  sessaoEmAndamento(): Promise<SessaoLocal | null>;
  seriesDaSessao(sessaoExecutadaId: string): Promise<SerieLocal[]>;
  /** Pendentes e com erro transitório, para o próximo lote. */
  pendentes(limite: number): Promise<Pendentes>;
  marcar(ids: string[], status: StatusSync, erroMensagem?: string | null): Promise<void>;
  /** Recoloca na fila o que ficou "enviando" (app fechado no meio do envio). */
  recuperarEnviando(): Promise<void>;
  /** "Tentar novamente": devolve à fila o que falhou (docs/05, estados padrão). */
  reenfileirarErros(): Promise<void>;
  contagem(): Promise<ContagemFila>;
  lerCache<T>(chave: string): Promise<T | null>;
  gravarCache(chave: string, valor: unknown): Promise<void>;
}
