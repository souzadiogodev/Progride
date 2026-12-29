// Contratos da API (espelham os DTOs do módulo Treino/Academia).

export type SeriePrescrita = {
  id: string;
  semana: number;
  numero: number;
  tipo: 'aquecimento' | 'trabalho' | 'back_off';
  intensidadeTipo: string;
  cargaKg: number | null;
};

export type Substituto = { id: string; nome: string; tipoEquipamento: string; tipoMedida: string };

export type LimiteEsforco = 'pode_no_talo' | 'ultima_no_talo' | 'parar_no_apertado';

export type ExercicioPrescrito = {
  id: string;
  exercicioId: string;
  nome: string;
  tipoEquipamento: string;
  tipoMedida: 'carga_reps' | 'tempo' | string;
  ordem: number;
  grupoSuperset: string | null;
  repsMin: number | null;
  repsMax: number | null;
  tempoMinSeg: number | null;
  tempoMaxSeg: number | null;
  descansoSeg: number | null;
  limiteEsforco: LimiteEsforco;
  observacao: string | null;
  dicasTecnicas: string | null;
  substitutoId: string | null;
  /** Opções de "Trocar exercício" (T04), já sem os evitados. */
  substitutos: Substituto[];
  alertas: string[];
  series: SeriePrescrita[];
};

export type Sessao = {
  id: string;
  nome: string;
  ordem: number;
  diaSemanaSugerido: number | null;
  observacao: string | null;
  exercicios: ExercicioPrescrito[];
};

export type Semana = { numero: number; tipo: 'normal' | 'deload'; observacao: string | null };

export type Mesociclo = {
  id: string;
  numero: number;
  fase: string;
  semanasTotal: number;
  dataInicio: string;
  semanaAtual: number | null;
  /** RN-028A: semanas 1..N travadas para edição (0 = nenhuma). */
  ultimaSemanaTravada: number;
  metas: unknown;
  briefing: string | null;
  escalaEsforco: string;
  status: string;
  versao: number;
  semanas: Semana[];
  sessoes: Sessao[];
};

export type Incremento = {
  tipoEquipamento: string;
  incrementoKg: number;
  cargaMinKg: number;
  cargaMaxKg: number | null;
  valoresEspecificos: number[] | null;
};

export type PerfilAcademia = { id: string; nome: string; incrementos: Incremento[] };

// ---- Execução (ADR-004) ----

export type Sensacao = 'sobrou' | 'apertado' | 'no_talo';
/** 'descartada' = começado por engano, não conta (RN-042A). */
export type StatusSessaoExecutada = 'em_andamento' | 'concluida' | 'parcial' | 'descartada';

/** RN-042: treino que terminou e conta como feito. */
export const foiFeita = (s: { status: StatusSessaoExecutada }) => s.status === 'concluida' || s.status === 'parcial';
export type StatusSerieExecutada = 'realizada' | 'nao_realizada';

export type SessaoExecutada = {
  id: string;
  sessaoId: string;
  semanaNumero: number;
  iniciadaEm: string;
  concluidaEm: string | null;
  status: StatusSessaoExecutada;
  versaoMesociclo: number;
};

export type SerieExecutada = {
  id: string;
  sessaoExecutadaId: string;
  seriePrescritaId: string | null;
  exercicioId: string;
  numeroSerie: number;
  cargaKg: number | null;
  reps: number | null;
  tempoSeg: number | null;
  esforcoValor: Sensacao | null;
  status: StatusSerieExecutada;
  motivoNaoRealizada: string | null;
  corrigeSerieId: string | null;
  registradaEm: string;
};

/** RN-041: "Senti dor". */
export type OcorrenciaDor = {
  id: string;
  exercicioId: string;
  serieExecutadaId: string | null;
  descricao: string;
  registradaEm: string;
};

export type CodigoRejeicao = 'invalida' | 'conflito' | 'nao_encontrada' | 'prazo_expirado';
export type ResultadoLote = {
  confirmadas: string[];
  rejeitadas: { id: string; codigo: CodigoRejeicao; mensagem: string }[];
};

export type SessaoComSeries = { sessao: SessaoExecutada; series: SerieExecutada[] };

// ---- Mesociclo: listagem, catálogo e edição (T07/T08) ----

export type MesocicloResumo = {
  id: string;
  numero: number;
  fase: string;
  semanasTotal: number;
  dataInicio: string;
  status: 'rascunho' | 'publicado' | 'ativo' | 'encerrado';
  versao: number;
  /** 'ia' = proposto pelo personal com IA (RN-070). */
  origem: 'manual' | 'modelo' | 'ia';
};

export type ExercicioCatalogo = {
  id: string;
  nome: string;
  tipoEquipamento: string;
  tipoMedida: string;
  multiarticular: boolean;
};

export type NovaSerie = { semana: number; numero: number; tipo: SeriePrescrita['tipo'] | null; cargaKg: number | null };

export type NovoExercicioPrescrito = {
  id?: string | null;
  exercicioId: string;
  grupoSuperset: string | null;
  repsMin: number | null;
  repsMax: number | null;
  tempoMinSeg: number | null;
  tempoMaxSeg: number | null;
  descansoSeg: number | null;
  limiteEsforco: LimiteEsforco;
  observacao: string | null;
  substitutoId: string | null;
  series: NovaSerie[];
};

export type NovaSessao = {
  id?: string | null;
  nome: string;
  diaSemanaSugerido: number | null;
  observacao: string | null;
  exercicios: NovoExercicioPrescrito[];
};

export type EdicaoMesociclo = {
  fase: string;
  semanasTotal: number;
  dataInicio: string;
  briefing: string | null;
  metas: unknown;
  semanas: Semana[];
  sessoes: NovaSessao[];
  /** Versão aberta no editor: o servidor recusa se mudou depois. */
  versao?: number | null;
};

export type NovoMesociclo = EdicaoMesociclo & { numero: number; origem: 'manual' };

export type ResultadoMesociclo = { mesociclo: MesocicloResumo; avisos: string[] };
