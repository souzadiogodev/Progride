import type { SerieExecutada, SessaoExecutada } from '../../api/tipos';
import type { ArmazemExecucao, ContagemFila, SerieLocal, SessaoLocal, StatusSync } from './tipos';

export * from './tipos';

// Web/PWA (ADR-010): localStorage. O volume é pequeno (séries sincronizadas são podadas),
// então manter as tabelas em memória e persistir a cada gravação é suficiente.
const CHAVE_SESSOES = 'progride.execucao.sessoes';
const CHAVE_SERIES = 'progride.execucao.series';
const PREFIXO_CACHE = 'progride.cache.';
const MAX_SINCRONIZADAS = 300;

const armazenamento = globalThis.localStorage;

function ler<T>(chave: string): Map<string, T> {
  const bruto = armazenamento?.getItem(chave);
  return new Map(bruto ? (JSON.parse(bruto) as [string, T][]) : []);
}

const sessoes = ler<SessaoLocal>(CHAVE_SESSOES);
const series = ler<SerieLocal>(CHAVE_SERIES);

/** Remove as séries sincronizadas mais antigas para não crescer sem limite. */
function podar() {
  const sincronizadas = [...series.values()].filter((s) => s.syncStatus === 'sincronizada');
  if (sincronizadas.length <= MAX_SINCRONIZADAS) return;
  sincronizadas
    .sort((a, b) => a.registradaEm.localeCompare(b.registradaEm))
    .slice(0, sincronizadas.length - MAX_SINCRONIZADAS)
    .forEach((s) => series.delete(s.id));
}

function persistir() {
  podar();
  armazenamento?.setItem(CHAVE_SESSOES, JSON.stringify([...sessoes]));
  armazenamento?.setItem(CHAVE_SERIES, JSON.stringify([...series]));
}

const porData = <T extends { registradaEm?: string; iniciadaEm?: string }>(a: T, b: T) =>
  (a.registradaEm ?? a.iniciadaEm ?? '').localeCompare(b.registradaEm ?? b.iniciadaEm ?? '');

export const armazem: ArmazemExecucao = {
  async salvarSessao(s: SessaoExecutada) {
    sessoes.set(s.id, { ...s, syncStatus: 'pendente', tentativas: 0 });
    persistir();
  },

  // Append-only: nunca sobrescreve (RN-038).
  async salvarSerie(s: SerieExecutada) {
    if (series.has(s.id)) return;
    series.set(s.id, { ...s, syncStatus: 'pendente', tentativas: 0, erroMensagem: null });
    persistir();
  },

  async sessao(id) {
    return sessoes.get(id) ?? null;
  },

  async sessaoEmAndamento() {
    return [...sessoes.values()].filter((s) => s.status === 'em_andamento').sort(porData).pop() ?? null;
  },

  async seriesDaSessao(id) {
    return [...series.values()].filter((s) => s.sessaoExecutadaId === id).sort(porData);
  },

  async pendentes(limite) {
    const ss = [...sessoes.values()].filter((s) => s.syncStatus === 'pendente').sort(porData).slice(0, limite);
    const sr = [...series.values()].filter((s) => s.syncStatus === 'pendente').sort(porData).slice(0, Math.max(limite - ss.length, 0));
    return { sessoes: ss, series: sr };
  },

  async marcar(ids, status: StatusSync, erroMensagem = null) {
    const incremento = status === 'pendente' || status === 'erro' ? 1 : 0;
    for (const id of ids) {
      const s = sessoes.get(id);
      if (s) sessoes.set(id, { ...s, syncStatus: status, tentativas: s.tentativas + incremento });
      const r = series.get(id);
      if (r) series.set(id, { ...r, syncStatus: status, tentativas: r.tentativas + incremento, erroMensagem });
    }
    persistir();
  },

  async recuperarEnviando() {
    for (const [id, s] of sessoes) if (s.syncStatus === 'enviando') sessoes.set(id, { ...s, syncStatus: 'pendente' });
    for (const [id, s] of series) if (s.syncStatus === 'enviando') series.set(id, { ...s, syncStatus: 'pendente' });
    persistir();
  },

  async reenfileirarErros() {
    for (const [id, s] of sessoes) if (s.syncStatus === 'erro') sessoes.set(id, { ...s, syncStatus: 'pendente' });
    for (const [id, s] of series) if (s.syncStatus === 'erro') series.set(id, { ...s, syncStatus: 'pendente', erroMensagem: null });
    persistir();
  },

  async contagem(): Promise<ContagemFila> {
    let aguardando = 0;
    let erro = 0;
    for (const s of series.values()) {
      if (s.syncStatus === 'pendente' || s.syncStatus === 'enviando') aguardando++;
      else if (s.syncStatus === 'erro') erro++;
    }
    return { aguardando, erro };
  },

  async lerCache<T>(chave: string) {
    const bruto = armazenamento?.getItem(PREFIXO_CACHE + chave);
    return bruto ? (JSON.parse(bruto) as T) : null;
  },

  async gravarCache(chave, valor) {
    armazenamento?.setItem(PREFIXO_CACHE + chave, JSON.stringify(valor));
  },
};
