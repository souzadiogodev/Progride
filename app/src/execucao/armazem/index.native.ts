import * as SQLite from 'expo-sqlite';
import type { OcorrenciaDor, SerieExecutada, SessaoExecutada } from '../../api/tipos';
import type { ArmazemExecucao, ContagemFila, DorLocal, Pendentes, SerieLocal, SessaoLocal, StatusSync } from './tipos';

export * from './tipos';

// Celular: SQLite (docs/04-modelo-dados.md, "banco local do app").
const VERSAO_ESQUEMA = 2;

const BANCO_PRINCIPAL = 'progride.db';
const CHAVE_DONO = 'dono';

let conexao: Promise<SQLite.SQLiteDatabase> | null = null;

function abrir(arquivo: string): Promise<SQLite.SQLiteDatabase> {
  return (async () => {
    const db = await SQLite.openDatabaseAsync(arquivo);
    await db.execAsync(`
      PRAGMA journal_mode = WAL;
      CREATE TABLE IF NOT EXISTS sessao_executada (
        id TEXT PRIMARY KEY NOT NULL, sessao_id TEXT NOT NULL, semana_numero INTEGER NOT NULL,
        iniciada_em TEXT NOT NULL, concluida_em TEXT, status TEXT NOT NULL, versao_mesociclo INTEGER NOT NULL,
        sync_status TEXT NOT NULL DEFAULT 'pendente', tentativas INTEGER NOT NULL DEFAULT 0);
      CREATE TABLE IF NOT EXISTS serie_executada (
        id TEXT PRIMARY KEY NOT NULL, sessao_executada_id TEXT NOT NULL, serie_prescrita_id TEXT, exercicio_id TEXT NOT NULL,
        numero_serie INTEGER NOT NULL, carga_kg REAL, reps INTEGER, tempo_seg INTEGER, esforco_valor TEXT,
        status TEXT NOT NULL, motivo_nao_realizada TEXT, corrige_serie_id TEXT, registrada_em TEXT NOT NULL,
        sync_status TEXT NOT NULL DEFAULT 'pendente', tentativas INTEGER NOT NULL DEFAULT 0, erro_mensagem TEXT);
      CREATE INDEX IF NOT EXISTS ix_serie_sessao ON serie_executada (sessao_executada_id);
      CREATE INDEX IF NOT EXISTS ix_serie_sync ON serie_executada (sync_status);
      CREATE TABLE IF NOT EXISTS ocorrencia_dor (
        id TEXT PRIMARY KEY NOT NULL, exercicio_id TEXT NOT NULL, serie_executada_id TEXT, descricao TEXT NOT NULL,
        registrada_em TEXT NOT NULL, sync_status TEXT NOT NULL DEFAULT 'pendente', tentativas INTEGER NOT NULL DEFAULT 0);
      CREATE TABLE IF NOT EXISTS cache (chave TEXT PRIMARY KEY NOT NULL, valor TEXT NOT NULL);
      PRAGMA user_version = ${VERSAO_ESQUEMA};
    `);
    return db;
  })();
}

function banco(): Promise<SQLite.SQLiteDatabase> {
  if (!conexao) throw new Error('Armazém local usado antes de abrir a conta.');
  return conexao;
}

/** O banco original fica com a primeira conta que o usar; as outras contas do aparelho têm arquivo próprio. */
async function abrirDaConta(usuarioId: string): Promise<SQLite.SQLiteDatabase> {
  const principal = await abrir(BANCO_PRINCIPAL);
  await principal.runAsync('INSERT OR IGNORE INTO cache (chave, valor) VALUES (?, ?)', CHAVE_DONO, JSON.stringify(usuarioId));
  const l = await principal.getFirstAsync<{ valor: string }>('SELECT valor FROM cache WHERE chave = ?', CHAVE_DONO);
  return l && JSON.parse(l.valor) === usuarioId ? principal : abrir(`progride-${usuarioId}.db`);
}

type LinhaSessao = {
  id: string; sessao_id: string; semana_numero: number; iniciada_em: string; concluida_em: string | null;
  status: SessaoLocal['status']; versao_mesociclo: number; sync_status: StatusSync; tentativas: number;
};
type LinhaSerie = {
  id: string; sessao_executada_id: string; serie_prescrita_id: string | null; exercicio_id: string; numero_serie: number;
  carga_kg: number | null; reps: number | null; tempo_seg: number | null; esforco_valor: SerieLocal['esforcoValor'];
  status: SerieLocal['status']; motivo_nao_realizada: string | null; corrige_serie_id: string | null; registrada_em: string;
  sync_status: StatusSync; tentativas: number; erro_mensagem: string | null;
};

const sessaoDe = (l: LinhaSessao): SessaoLocal => ({
  id: l.id, sessaoId: l.sessao_id, semanaNumero: l.semana_numero, iniciadaEm: l.iniciada_em, concluidaEm: l.concluida_em,
  status: l.status, versaoMesociclo: l.versao_mesociclo, syncStatus: l.sync_status, tentativas: l.tentativas,
});
const serieDe = (l: LinhaSerie): SerieLocal => ({
  id: l.id, sessaoExecutadaId: l.sessao_executada_id, seriePrescritaId: l.serie_prescrita_id, exercicioId: l.exercicio_id,
  numeroSerie: l.numero_serie, cargaKg: l.carga_kg, reps: l.reps, tempoSeg: l.tempo_seg, esforcoValor: l.esforco_valor,
  status: l.status, motivoNaoRealizada: l.motivo_nao_realizada, corrigeSerieId: l.corrige_serie_id, registradaEm: l.registrada_em,
  syncStatus: l.sync_status, tentativas: l.tentativas, erroMensagem: l.erro_mensagem,
});

type LinhaDor = {
  id: string; exercicio_id: string; serie_executada_id: string | null; descricao: string; registrada_em: string;
  sync_status: StatusSync; tentativas: number;
};
const dorDe = (l: LinhaDor): DorLocal => ({
  id: l.id, exercicioId: l.exercicio_id, serieExecutadaId: l.serie_executada_id, descricao: l.descricao,
  registradaEm: l.registrada_em, syncStatus: l.sync_status, tentativas: l.tentativas,
});

const TABELAS_FILA = ['sessao_executada', 'serie_executada', 'ocorrencia_dor'] as const;

const marcadores = (n: number) => Array(n).fill('?').join(',');

export const armazem: ArmazemExecucao = {
  async abrirPara(usuarioId) {
    conexao = abrirDaConta(usuarioId);
    await conexao;
  },

  async salvarSessao(s: SessaoExecutada) {
    const db = await banco();
    await db.runAsync(
      `INSERT INTO sessao_executada (id, sessao_id, semana_numero, iniciada_em, concluida_em, status, versao_mesociclo, sync_status, tentativas)
       VALUES (?, ?, ?, ?, ?, ?, ?, 'pendente', 0)
       ON CONFLICT (id) DO UPDATE SET concluida_em = excluded.concluida_em, status = excluded.status, sync_status = 'pendente', tentativas = 0`,
      s.id, s.sessaoId, s.semanaNumero, s.iniciadaEm, s.concluidaEm, s.status, s.versaoMesociclo,
    );
  },

  // Append-only: uma série já gravada nunca é alterada (correção = novo id, RN-038).
  async salvarSerie(s: SerieExecutada) {
    const db = await banco();
    await db.runAsync(
      `INSERT OR IGNORE INTO serie_executada (id, sessao_executada_id, serie_prescrita_id, exercicio_id, numero_serie, carga_kg, reps,
         tempo_seg, esforco_valor, status, motivo_nao_realizada, corrige_serie_id, registrada_em)
       VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`,
      s.id, s.sessaoExecutadaId, s.seriePrescritaId, s.exercicioId, s.numeroSerie, s.cargaKg, s.reps, s.tempoSeg,
      s.esforcoValor, s.status, s.motivoNaoRealizada, s.corrigeSerieId, s.registradaEm,
    );
  },

  async salvarDor(d: OcorrenciaDor) {
    await (await banco()).runAsync(
      `INSERT OR IGNORE INTO ocorrencia_dor (id, exercicio_id, serie_executada_id, descricao, registrada_em) VALUES (?, ?, ?, ?, ?)`,
      d.id, d.exercicioId, d.serieExecutadaId, d.descricao, d.registradaEm,
    );
  },

  async sessao(id) {
    const l = await (await banco()).getFirstAsync<LinhaSessao>('SELECT * FROM sessao_executada WHERE id = ?', id);
    return l ? sessaoDe(l) : null;
  },

  async sessaoEmAndamento(filtro) {
    const l = await (await banco()).getFirstAsync<LinhaSessao>(
      `SELECT * FROM sessao_executada s WHERE status = 'em_andamento'
         AND EXISTS (SELECT 1 FROM serie_executada x WHERE x.sessao_executada_id = s.id)
         AND (? IS NULL OR (sessao_id = ? AND semana_numero = ?))
       ORDER BY iniciada_em DESC LIMIT 1`,
      filtro?.sessaoId ?? null, filtro?.sessaoId ?? null, filtro?.semana ?? null);
    return l ? sessaoDe(l) : null;
  },

  async sessoesEncerradas() {
    const linhas = await (await banco()).getAllAsync<LinhaSessao>(`SELECT * FROM sessao_executada WHERE status IN ('concluida', 'parcial')`);
    return linhas.map(sessaoDe);
  },

  async seriesDaSessao(sessaoExecutadaId) {
    const linhas = await (await banco()).getAllAsync<LinhaSerie>(
      'SELECT * FROM serie_executada WHERE sessao_executada_id = ? ORDER BY registrada_em', sessaoExecutadaId);
    return linhas.map(serieDe);
  },

  async pendentes(limite): Promise<Pendentes> {
    const db = await banco();
    const sessoes = await db.getAllAsync<LinhaSessao>(
      `SELECT * FROM sessao_executada WHERE sync_status = 'pendente' ORDER BY iniciada_em LIMIT ?`, limite);
    const series = await db.getAllAsync<LinhaSerie>(
      `SELECT * FROM serie_executada WHERE sync_status = 'pendente' ORDER BY registrada_em LIMIT ?`, Math.max(limite - sessoes.length, 0));
    const dores = await db.getAllAsync<LinhaDor>(
      `SELECT * FROM ocorrencia_dor WHERE sync_status = 'pendente' ORDER BY registrada_em LIMIT ?`,
      Math.max(limite - sessoes.length - series.length, 0));
    return { sessoes: sessoes.map(sessaoDe), series: series.map(serieDe), dores: dores.map(dorDe) };
  },

  async marcarEnviando(ids) {
    if (ids.length === 0) return;
    const db = await banco();
    await db.withTransactionAsync(async () => {
      for (const t of TABELAS_FILA)
        await db.runAsync(`UPDATE ${t} SET sync_status = 'enviando' WHERE id IN (${marcadores(ids.length)})`, ...ids);
    });
  },

  async concluirEnvio(ids, status, erroMensagem = null) {
    if (ids.length === 0) return;
    const db = await banco();
    const incremento = status === 'pendente' || status === 'erro' ? 1 : 0;
    await db.withTransactionAsync(async () => {
      await db.runAsync(
        `UPDATE sessao_executada SET sync_status = ?, tentativas = tentativas + ? WHERE sync_status = 'enviando' AND id IN (${marcadores(ids.length)})`,
        status, incremento, ...ids);
      await db.runAsync(
        `UPDATE serie_executada SET sync_status = ?, tentativas = tentativas + ?, erro_mensagem = ? WHERE sync_status = 'enviando' AND id IN (${marcadores(ids.length)})`,
        status, incremento, erroMensagem, ...ids);
      await db.runAsync(
        `UPDATE ocorrencia_dor SET sync_status = ?, tentativas = tentativas + ? WHERE sync_status = 'enviando' AND id IN (${marcadores(ids.length)})`,
        status, incremento, ...ids);
    });
  },

  async recuperarEnviando() {
    const db = await banco();
    await db.execAsync(TABELAS_FILA.map((t) => `UPDATE ${t} SET sync_status = 'pendente' WHERE sync_status = 'enviando';`).join('\n'));
  },

  async reenfileirarErros() {
    const db = await banco();
    await db.execAsync(`
      UPDATE sessao_executada SET sync_status = 'pendente' WHERE sync_status = 'erro';
      UPDATE serie_executada SET sync_status = 'pendente', erro_mensagem = NULL WHERE sync_status = 'erro';
      UPDATE ocorrencia_dor SET sync_status = 'pendente' WHERE sync_status = 'erro';`);
  },

  async contagem(): Promise<ContagemFila> {
    const l = await (await banco()).getFirstAsync<{ aguardando: number; erro: number }>(`
      SELECT COALESCE(SUM(sync_status IN ('pendente','enviando')), 0) AS aguardando, COALESCE(SUM(sync_status = 'erro'), 0) AS erro
      FROM (${TABELAS_FILA.map((t) => `SELECT sync_status FROM ${t}`).join(' UNION ALL ')})`);
    return { aguardando: l?.aguardando ?? 0, erro: l?.erro ?? 0 };
  },

  async lerCache<T>(chave: string) {
    const l = await (await banco()).getFirstAsync<{ valor: string }>('SELECT valor FROM cache WHERE chave = ?', chave);
    return l ? (JSON.parse(l.valor) as T) : null;
  },

  async gravarCache(chave, valor) {
    await (await banco()).runAsync(
      'INSERT INTO cache (chave, valor) VALUES (?, ?) ON CONFLICT (chave) DO UPDATE SET valor = excluded.valor',
      chave, JSON.stringify(valor));
  },
};
