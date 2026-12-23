import { randomUUID } from 'expo-crypto';
import type {
  EdicaoMesociclo, ExercicioCatalogo, LimiteEsforco, Mesociclo, NovaSerie, NovoMesociclo, Semana, SeriePrescrita,
} from '../api/tipos';

// Rascunho do editor de mesociclo (T08). Estado puro + reducer: a tela só despacha ações.

export type SerieRascunho = { semana: number; numero: number; tipo: SeriePrescrita['tipo']; cargaKg: number | null };

export type ExercicioRascunho = {
  /** Chave local estável para listas/edição; `id` só existe se veio do servidor (RN-028A). */
  chave: string;
  id: string | null;
  exercicioId: string;
  nome: string;
  tipoEquipamento: string;
  tipoMedida: string;
  grupoSuperset: string | null;
  repsMin: number | null;
  repsMax: number | null;
  tempoMinSeg: number | null;
  tempoMaxSeg: number | null;
  descansoSeg: number | null;
  limiteEsforco: LimiteEsforco;
  observacao: string | null;
  substitutoId: string | null;
  series: SerieRascunho[];
};

export type SessaoRascunho = {
  chave: string;
  id: string | null;
  nome: string;
  diaSemanaSugerido: number | null;
  observacao: string | null;
  exercicios: ExercicioRascunho[];
};

export type Rascunho = {
  /** Versão lida do servidor, para não sobrescrever uma mudança feita em outro aparelho. */
  versao: number | null;
  /** null = mesociclo novo. */
  mesocicloId: string | null;
  numero: number;
  fase: string;
  semanasTotal: number;
  dataInicio: string;
  briefing: string;
  metas: unknown;
  semanas: Semana[];
  sessoes: SessaoRascunho[];
  /** RN-028A: semanas 1..N somente leitura. */
  travada: number;
};

export const FASES = ['hipertrofia', 'secar', 'manutencao', 'forca'] as const;
export const ROTULO_FASE: Record<string, string> = { hipertrofia: 'Hipertrofia', secar: 'Secar', manutencao: 'Manutenção', forca: 'Força' };
export const SEMANAS_MIN = 1;
export const SEMANAS_MAX = 16; // RN-020
const SERIES_PADRAO = 3;
const DESCANSO_PADRAO = 90;

const novaChave = () => randomUUID();

export const hojeIso = () => {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
};

function semanasPadrao(total: number, existentes: Semana[] = []): Semana[] {
  return Array.from({ length: total }, (_, i) => existentes.find((s) => s.numero === i + 1) ?? { numero: i + 1, tipo: 'normal', observacao: null });
}

// ---- Criação do rascunho ----

/** T08 "vazio": Modelo Padrão de 4 semanas (RN-020). */
export function rascunhoVazio(numero: number, objetivo?: string | null): Rascunho {
  return {
    mesocicloId: null, versao: null, numero, fase: objetivo ?? 'hipertrofia', semanasTotal: 4, dataInicio: hojeIso(), briefing: '', metas: null,
    semanas: semanasPadrao(4), sessoes: [], travada: 0,
  };
}

/**
 * Lê um mesociclo do servidor. `comoCopia` = T08 "a partir do mesociclo anterior":
 * mesma estrutura e cargas, sem ids (vira um mesociclo novo).
 */
export function rascunhoDe(m: Mesociclo, comoCopia?: { numero: number }): Rascunho {
  const manterIds = !comoCopia;
  return {
    mesocicloId: manterIds ? m.id : null,
    versao: manterIds ? m.versao : null,
    numero: comoCopia?.numero ?? m.numero,
    fase: m.fase,
    semanasTotal: m.semanasTotal,
    dataInicio: manterIds ? m.dataInicio : hojeIso(),
    briefing: m.briefing ?? '',
    metas: m.metas ?? null,
    semanas: semanasPadrao(m.semanasTotal, m.semanas),
    travada: manterIds ? m.ultimaSemanaTravada : 0,
    sessoes: m.sessoes.map((s) => ({
      chave: novaChave(),
      id: manterIds ? s.id : null,
      nome: s.nome,
      diaSemanaSugerido: s.diaSemanaSugerido,
      observacao: s.observacao,
      exercicios: s.exercicios.map((e) => ({
        chave: novaChave(),
        id: manterIds ? e.id : null,
        exercicioId: e.exercicioId,
        nome: e.nome,
        tipoEquipamento: e.tipoEquipamento,
        tipoMedida: e.tipoMedida,
        grupoSuperset: e.grupoSuperset,
        repsMin: e.repsMin,
        repsMax: e.repsMax,
        tempoMinSeg: e.tempoMinSeg,
        tempoMaxSeg: e.tempoMaxSeg,
        descansoSeg: e.descansoSeg,
        limiteEsforco: e.limiteEsforco,
        observacao: e.observacao,
        substitutoId: e.substitutoId,
        series: e.series.map((x) => ({ semana: x.semana, numero: x.numero, tipo: x.tipo, cargaKg: x.cargaKg })),
      })),
    })),
  };
}

// ---- Conversão para a API ----

const paraSeries = (series: SerieRascunho[]): NovaSerie[] =>
  series.map((s) => ({ semana: s.semana, numero: s.numero, tipo: s.tipo, cargaKg: s.cargaKg }));

export function paraEdicao(r: Rascunho): EdicaoMesociclo {
  return {
    versao: r.versao,
    fase: r.fase,
    semanasTotal: r.semanasTotal,
    dataInicio: r.dataInicio,
    briefing: r.briefing.trim() || null,
    metas: r.metas,
    semanas: r.semanas,
    sessoes: r.sessoes.map((s) => ({
      id: s.id,
      nome: s.nome.trim(),
      diaSemanaSugerido: s.diaSemanaSugerido,
      observacao: s.observacao?.trim() || null,
      exercicios: s.exercicios.map((e) => ({
        id: e.id,
        exercicioId: e.exercicioId,
        grupoSuperset: e.grupoSuperset?.trim() || null,
        repsMin: e.repsMin,
        repsMax: e.repsMax,
        tempoMinSeg: e.tempoMinSeg,
        tempoMaxSeg: e.tempoMaxSeg,
        descansoSeg: e.descansoSeg,
        limiteEsforco: e.limiteEsforco,
        observacao: e.observacao?.trim() || null,
        substitutoId: e.substitutoId,
        series: paraSeries(e.series),
      })),
    })),
  };
}

export const paraNovo = (r: Rascunho): NovoMesociclo => ({ ...paraEdicao(r), numero: r.numero, origem: 'manual' });

// ---- Ações ----

export type CamposCabecalho = Partial<Pick<Rascunho, 'numero' | 'fase' | 'dataInicio' | 'briefing'>>;
export type CamposSessao = Partial<Pick<SessaoRascunho, 'nome' | 'diaSemanaSugerido' | 'observacao'>>;
export type CamposExercicio = Partial<Pick<ExercicioRascunho,
  'grupoSuperset' | 'repsMin' | 'repsMax' | 'tempoMinSeg' | 'tempoMaxSeg' | 'descansoSeg' | 'limiteEsforco' | 'observacao'>>;

export type Acao =
  | { tipo: 'cabecalho'; campos: CamposCabecalho }
  | { tipo: 'semanasTotal'; total: number }
  | { tipo: 'alternarDeload'; semana: number }
  | { tipo: 'adicionarSessao'; nome: string }
  | { tipo: 'sessao'; sessao: string; campos: CamposSessao }
  | { tipo: 'removerSessao'; sessao: string }
  | { tipo: 'moverSessao'; sessao: string; direcao: -1 | 1 }
  | { tipo: 'adicionarExercicio'; sessao: string; exercicio: ExercicioCatalogo }
  | { tipo: 'exercicio'; sessao: string; exercicio: string; campos: CamposExercicio }
  | { tipo: 'removerExercicio'; sessao: string; exercicio: string }
  | { tipo: 'moverExercicio'; sessao: string; exercicio: string; direcao: -1 | 1 }
  | { tipo: 'adicionarSerie'; sessao: string; exercicio: string; semana: number }
  | { tipo: 'removerSerie'; sessao: string; exercicio: string; semana: number }
  | { tipo: 'serie'; sessao: string; exercicio: string; semana: number; numero: number; campos: Partial<Pick<SerieRascunho, 'cargaKg' | 'tipo'>> }
  | { tipo: 'preencherSeguintes'; semana: number };

function mover<T>(lista: T[], indice: number, direcao: -1 | 1): T[] {
  const alvo = indice + direcao;
  if (indice < 0 || alvo < 0 || alvo >= lista.length) return lista;
  const copia = [...lista];
  [copia[indice], copia[alvo]] = [copia[alvo], copia[indice]];
  return copia;
}

const naSessao = (r: Rascunho, chave: string, f: (s: SessaoRascunho) => SessaoRascunho): Rascunho => ({
  ...r,
  sessoes: r.sessoes.map((s) => (s.chave === chave ? f(s) : s)),
});

const noExercicio = (r: Rascunho, sessao: string, chave: string, f: (e: ExercicioRascunho) => ExercicioRascunho) =>
  naSessao(r, sessao, (s) => ({ ...s, exercicios: s.exercicios.map((e) => (e.chave === chave ? f(e) : e)) }));

const editavel = (r: Rascunho, semana: number) => semana > r.travada;

function novoExercicio(r: Rascunho, c: ExercicioCatalogo): ExercicioRascunho {
  const porTempo = c.tipoMedida === 'tempo';
  const series: SerieRascunho[] = [];
  for (let semana = r.travada + 1; semana <= r.semanasTotal; semana++)
    for (let numero = 1; numero <= SERIES_PADRAO; numero++) series.push({ semana, numero, tipo: 'trabalho', cargaKg: null });
  return {
    chave: novaChave(), id: null, exercicioId: c.id, nome: c.nome, tipoEquipamento: c.tipoEquipamento, tipoMedida: c.tipoMedida,
    grupoSuperset: null,
    repsMin: porTempo ? null : 8, repsMax: porTempo ? null : 12,
    tempoMinSeg: porTempo ? 30 : null, tempoMaxSeg: porTempo ? 60 : null,
    descansoSeg: DESCANSO_PADRAO,
    // RN-026: multiarticular grande na fase Secar = parar no apertado
    limiteEsforco: c.multiarticular && r.fase === 'secar' ? 'parar_no_apertado' : 'pode_no_talo',
    observacao: null, substitutoId: null, series,
  };
}

/** RN-049A1: copia as séries da semana para as seguintes (só as editáveis), como rascunho. */
function preencherSeguintes(r: Rascunho, semana: number): Rascunho {
  const tipo = (w: number) => r.semanas.find((s) => s.numero === w)?.tipo;
  // RN-045: a cópia de uma semana normal para um deload leva 1 série a menos.
  const paraSemana = (series: SerieRascunho[], de?: string, para?: string) =>
    para === 'deload' && de !== 'deload' && series.length > 1 ? series.filter((x) => x.numero !== series.length) : series;
  return {
    ...r,
    sessoes: r.sessoes.map((s) => ({
      ...s,
      exercicios: s.exercicios.map((e) => {
        const origem = e.series.filter((x) => x.semana === semana);
        if (origem.length === 0) return e;
        const mantidas = e.series.filter((x) => x.semana <= semana || !editavel(r, x.semana));
        const copias = [];
        for (let w = semana + 1; w <= r.semanasTotal; w++)
          if (editavel(r, w)) copias.push(...paraSemana(origem, tipo(semana), tipo(w)).map((x) => ({ ...x, semana: w })));
        return { ...e, series: [...mantidas, ...copias] };
      }),
    })),
  };
}

/**
 * RN-022/RN-045: marcar deload tira a última série de cada exercício (as outras mantêm o número, que liga a série
 * à carga de referência); desmarcar devolve a série, copiada da semana normal mais próxima.
 */
function alternarDeload(r: Rascunho, semana: number): Rascunho {
  const viraDeload = r.semanas.find((s) => s.numero === semana)?.tipo !== 'deload';
  const normais = r.semanas.filter((s) => s.tipo === 'normal' && s.numero !== semana).map((s) => s.numero)
    .sort((a, b) => Math.abs(a - semana) - Math.abs(b - semana));
  const ajustar = (e: ExercicioRascunho): ExercicioRascunho => {
    const daSemana = e.series.filter((x) => x.semana === semana);
    if (daSemana.length === 0) return e;
    if (viraDeload) {
      if (daSemana.length === 1) return e;
      return { ...e, series: e.series.filter((x) => !(x.semana === semana && x.numero === daSemana.length)) };
    }
    const numero = daSemana.length + 1;
    const modelo = normais.map((n) => e.series.find((x) => x.semana === n && x.numero === numero)).find((x) => x != null);
    return modelo ? { ...e, series: [...e.series, { ...modelo, semana }] } : e;
  };
  return {
    ...r,
    semanas: r.semanas.map((s) => (s.numero === semana ? { ...s, tipo: viraDeload ? 'deload' : 'normal' } : s)),
    sessoes: r.sessoes.map((s) => ({ ...s, exercicios: s.exercicios.map(ajustar) })),
  };
}

export function reducer(r: Rascunho, a: Acao): Rascunho {
  switch (a.tipo) {
    case 'cabecalho':
      return { ...r, ...a.campos };
    case 'semanasTotal': {
      const total = Math.min(SEMANAS_MAX, Math.max(SEMANAS_MIN, r.travada, a.total));
      return {
        ...r,
        semanasTotal: total,
        semanas: semanasPadrao(total, r.semanas),
        sessoes: r.sessoes.map((s) => ({ ...s, exercicios: s.exercicios.map((e) => ({ ...e, series: e.series.filter((x) => x.semana <= total) })) })),
      };
    }
    case 'alternarDeload': // RN-022
      if (!editavel(r, a.semana)) return r;
      return alternarDeload(r, a.semana);
    case 'adicionarSessao':
      return { ...r, sessoes: [...r.sessoes, { chave: novaChave(), id: null, nome: a.nome, diaSemanaSugerido: null, observacao: null, exercicios: [] }] };
    case 'sessao':
      return naSessao(r, a.sessao, (s) => ({ ...s, ...a.campos }));
    case 'removerSessao':
      return { ...r, sessoes: r.sessoes.filter((s) => s.chave !== a.sessao) };
    case 'moverSessao':
      return { ...r, sessoes: mover(r.sessoes, r.sessoes.findIndex((s) => s.chave === a.sessao), a.direcao) };
    case 'adicionarExercicio':
      return naSessao(r, a.sessao, (s) => ({ ...s, exercicios: [...s.exercicios, novoExercicio(r, a.exercicio)] }));
    case 'exercicio':
      return noExercicio(r, a.sessao, a.exercicio, (e) => ({ ...e, ...a.campos }));
    case 'removerExercicio':
      return naSessao(r, a.sessao, (s) => ({ ...s, exercicios: s.exercicios.filter((e) => e.chave !== a.exercicio) }));
    case 'moverExercicio':
      return naSessao(r, a.sessao, (s) => ({ ...s, exercicios: mover(s.exercicios, s.exercicios.findIndex((e) => e.chave === a.exercicio), a.direcao) }));
    case 'adicionarSerie':
      if (!editavel(r, a.semana)) return r;
      return noExercicio(r, a.sessao, a.exercicio, (e) => {
        const daSemana = e.series.filter((x) => x.semana === a.semana);
        const ultima = daSemana[daSemana.length - 1];
        return { ...e, series: [...e.series, { semana: a.semana, numero: daSemana.length + 1, tipo: 'trabalho', cargaKg: ultima?.cargaKg ?? null }] };
      });
    case 'removerSerie':
      if (!editavel(r, a.semana)) return r;
      return noExercicio(r, a.sessao, a.exercicio, (e) => {
        const ultimo = Math.max(0, ...e.series.filter((x) => x.semana === a.semana).map((x) => x.numero));
        return { ...e, series: e.series.filter((x) => !(x.semana === a.semana && x.numero === ultimo)) };
      });
    case 'serie':
      if (!editavel(r, a.semana)) return r;
      return noExercicio(r, a.sessao, a.exercicio, (e) => ({
        ...e,
        series: e.series.map((x) => (x.semana === a.semana && x.numero === a.numero ? { ...x, ...a.campos } : x)),
      }));
    case 'preencherSeguintes':
      return preencherSeguintes(r, a.semana);
  }
}

/** Validação no app só para orientar; o servidor valida tudo de novo. */
export function problemas(r: Rascunho): string[] {
  const lista: string[] = [];
  if (r.sessoes.length === 0) lista.push('Adicione pelo menos uma sessão.');
  for (const s of r.sessoes) {
    if (!s.nome.trim()) lista.push('Toda sessão precisa de nome.');
    for (const e of s.exercicios) {
      if (e.tipoMedida === 'tempo' ? !e.tempoMinSeg : !e.repsMin) lista.push(`${s.nome}: informe a faixa de "${e.nome}".`);
    }
  }
  return lista;
}
