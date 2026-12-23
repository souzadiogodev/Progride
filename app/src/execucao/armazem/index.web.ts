import type { OcorrenciaDor, SerieExecutada, SessaoExecutada } from '../../api/tipos';
import type { ArmazemExecucao, ContagemFila, DorLocal, SerieLocal, SessaoLocal, StatusSync } from './tipos';

export * from './tipos';

// Web/PWA (ADR-010): localStorage. O volume é pequeno (o que já foi enviado é podado).
// Cada operação relê e regrava as tabelas de forma síncrona: com duas abas abertas, uma não apaga a fila da outra.
const CHAVE_DONO = 'progride.execucao.dono';
const MAX_SERIES_ENVIADAS = 300;
const MAX_SESSOES_ENVIADAS = 100;

const armazenamento = globalThis.localStorage;

type Tabelas = { sessoes: Map<string, SessaoLocal>; series: Map<string, SerieLocal>; dores: Map<string, DorLocal> };

/** Vazio para a primeira conta do navegador (chaves originais); as outras contas têm prefixo próprio. */
let prefixoConta = '';

const chave = (nome: string) => `${prefixoConta}progride.${nome}`;

function lerTabela<T>(nome: string): Map<string, T> {
  const bruto = armazenamento?.getItem(chave(nome));
  return new Map(bruto ? (JSON.parse(bruto) as [string, T][]) : []);
}

const lerTabelas = (): Tabelas => ({
  sessoes: lerTabela<SessaoLocal>('execucao.sessoes'),
  series: lerTabela<SerieLocal>('execucao.series'),
  dores: lerTabela<DorLocal>('execucao.dores'),
});

/** Remove o que já está no servidor e é mais antigo, para não crescer sem limite. */
function podar({ sessoes, series, dores }: Tabelas) {
  const enviadas = [...series.values()].filter((s) => s.syncStatus === 'sincronizada').sort(porData);
  enviadas.slice(0, Math.max(0, enviadas.length - MAX_SERIES_ENVIADAS)).forEach((s) => series.delete(s.id));
  const encerradas = [...sessoes.values()].filter((s) => s.syncStatus === 'sincronizada' && s.status !== 'em_andamento').sort(porData);
  encerradas.slice(0, Math.max(0, encerradas.length - MAX_SESSOES_ENVIADAS)).forEach((s) => sessoes.delete(s.id));
  for (const [id, d] of dores) if (d.syncStatus === 'sincronizada') dores.delete(id);
}

function alterar(mudanca: (t: Tabelas) => void) {
  const t = lerTabelas();
  mudanca(t);
  podar(t);
  armazenamento?.setItem(chave('execucao.sessoes'), JSON.stringify([...t.sessoes]));
  armazenamento?.setItem(chave('execucao.series'), JSON.stringify([...t.series]));
  armazenamento?.setItem(chave('execucao.dores'), JSON.stringify([...t.dores]));
}

const porData = <T extends { registradaEm?: string; iniciadaEm?: string }>(a: T, b: T) =>
  (a.registradaEm ?? a.iniciadaEm ?? '').localeCompare(b.registradaEm ?? b.iniciadaEm ?? '');

/** Troca o status dos registros que passam no filtro, nas três tabelas da fila. */
function trocarStatus(t: Tabelas, de: StatusSync, para: StatusSync, ids?: Set<string>, erroMensagem: string | null = null, tentativa = 0) {
  const vale = (x: { id: string; syncStatus: StatusSync }) => x.syncStatus === de && (!ids || ids.has(x.id));
  for (const s of t.sessoes.values()) if (vale(s)) t.sessoes.set(s.id, { ...s, syncStatus: para, tentativas: s.tentativas + tentativa });
  for (const s of t.series.values()) if (vale(s)) t.series.set(s.id, { ...s, syncStatus: para, tentativas: s.tentativas + tentativa, erroMensagem });
  for (const d of t.dores.values()) if (vale(d)) t.dores.set(d.id, { ...d, syncStatus: para, tentativas: d.tentativas + tentativa });
}

export const armazem: ArmazemExecucao = {
  async abrirPara(usuarioId) {
    const dono = armazenamento?.getItem(CHAVE_DONO);
    if (!dono) armazenamento?.setItem(CHAVE_DONO, usuarioId);
    prefixoConta = !dono || dono === usuarioId ? '' : `${usuarioId}.`;
  },

  async salvarSessao(s: SessaoExecutada) {
    alterar((t) => t.sessoes.set(s.id, { ...s, syncStatus: 'pendente', tentativas: 0 }));
  },

  // Append-only: nunca sobrescreve (RN-038).
  async salvarSerie(s: SerieExecutada) {
    alterar((t) => {
      if (!t.series.has(s.id)) t.series.set(s.id, { ...s, syncStatus: 'pendente', tentativas: 0, erroMensagem: null });
    });
  },

  async salvarDor(d: OcorrenciaDor) {
    alterar((t) => {
      if (!t.dores.has(d.id)) t.dores.set(d.id, { ...d, syncStatus: 'pendente', tentativas: 0 });
    });
  },

  async sessao(id) {
    return lerTabelas().sessoes.get(id) ?? null;
  },

  async sessaoEmAndamento(filtro) {
    const { sessoes, series } = lerTabelas();
    const comSerie = new Set([...series.values()].map((s) => s.sessaoExecutadaId));
    return [...sessoes.values()]
      .filter((s) => s.status === 'em_andamento' && comSerie.has(s.id))
      .filter((s) => !filtro || (s.sessaoId === filtro.sessaoId && s.semanaNumero === filtro.semana))
      .sort(porData).pop() ?? null;
  },

  async sessoesEncerradas() {
    return [...lerTabelas().sessoes.values()].filter((s) => s.status !== 'em_andamento');
  },

  async seriesDaSessao(id) {
    return [...lerTabelas().series.values()].filter((s) => s.sessaoExecutadaId === id).sort(porData);
  },

  async pendentes(limite) {
    const { sessoes, series, dores } = lerTabelas();
    const ss = [...sessoes.values()].filter((s) => s.syncStatus === 'pendente').sort(porData).slice(0, limite);
    const sr = [...series.values()].filter((s) => s.syncStatus === 'pendente').sort(porData).slice(0, Math.max(limite - ss.length, 0));
    const dr = [...dores.values()].filter((d) => d.syncStatus === 'pendente').sort(porData).slice(0, Math.max(limite - ss.length - sr.length, 0));
    return { sessoes: ss, series: sr, dores: dr };
  },

  async marcarEnviando(ids) {
    alterar((t) => trocarStatus(t, 'pendente', 'enviando', new Set(ids)));
  },

  async concluirEnvio(ids, status, erroMensagem = null) {
    alterar((t) => trocarStatus(t, 'enviando', status, new Set(ids), erroMensagem, status === 'sincronizada' ? 0 : 1));
  },

  async recuperarEnviando() {
    alterar((t) => trocarStatus(t, 'enviando', 'pendente'));
  },

  async reenfileirarErros() {
    alterar((t) => trocarStatus(t, 'erro', 'pendente'));
  },

  async contagem(): Promise<ContagemFila> {
    const { sessoes, series, dores } = lerTabelas();
    const status = [...sessoes.values(), ...series.values(), ...dores.values()].map((x) => x.syncStatus);
    return {
      aguardando: status.filter((s) => s === 'pendente' || s === 'enviando').length,
      erro: status.filter((s) => s === 'erro').length,
    };
  },

  async lerCache<T>(nome: string) {
    const bruto = armazenamento?.getItem(chave(`cache.${nome}`));
    return bruto ? (JSON.parse(bruto) as T) : null;
  },

  async gravarCache(nome, valor) {
    armazenamento?.setItem(chave(`cache.${nome}`), JSON.stringify(valor));
  },
};
