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
  /** Cada conta tem a própria fila e o próprio cache; o que ficou de outra conta não é apagado nem enviado. */
  abrirPara(usuarioId: string): Promise<void>;
  salvarSessao(s: SessaoExecutada): Promise<void>;
  salvarSerie(s: SerieExecutada): Promise<void>;
  /** RN-041: append-only, como as séries. */
  salvarDor(d: OcorrenciaDor): Promise<void>;
  sessao(id: string): Promise<SessaoLocal | null>;
  /** A mais recente com alguma série; com filtro, só a daquela sessão e semana. */
  sessaoEmAndamento(filtro?: { sessaoId: string; semana: number }): Promise<SessaoLocal | null>;
  /** Concluídas ou parciais, enviadas ou não (a tela Hoje usa as que o servidor ainda não tem). */
  sessoesEncerradas(): Promise<SessaoLocal[]>;
  seriesDaSessao(sessaoExecutadaId: string): Promise<SerieLocal[]>;
  /** Pendentes e com erro transitório, para o próximo lote. */
  pendentes(limite: number): Promise<Pendentes>;
  marcarEnviando(ids: string[]): Promise<void>;
  /** Resultado do envio. Só muda o que ainda está "enviando": se foi alterado no meio, continua pendente. */
  concluirEnvio(ids: string[], status: Exclude<StatusSync, 'enviando'>, erroMensagem?: string | null): Promise<void>;
  /** Recoloca na fila o que ficou "enviando" (app fechado no meio do envio). */
  recuperarEnviando(): Promise<void>;
  /** "Tentar novamente": devolve à fila o que falhou (docs/05, estados padrão). */
  reenfileirarErros(): Promise<void>;
  contagem(): Promise<ContagemFila>;
  lerCache<T>(chave: string): Promise<T | null>;
  gravarCache(chave: string, valor: unknown): Promise<void>;
}
