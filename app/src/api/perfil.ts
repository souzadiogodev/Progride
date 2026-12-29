import { api } from './cliente';
import type { Incremento, PerfilAcademia } from './tipos';

// T02 (onboarding) e T12 (perfil)

export type DadosPessoais = {
  sexo: string | null;
  dataNascimento: string | null;
  alturaCm: number | null;
  experiencia: string | null;
  diasPorSemana: number | null;
  objetivo: string | null;
};
export type GrupoMuscular = { id: string; nome: string; regiao: string };
export type Restricao = {
  id: string; grupoMuscularId: string | null; regiao: string | null; descricao: string; orientacao: string | null; status: 'ativa' | 'resolvida';
};
export type ExercicioEvitado = { exercicioId: string; motivo: string | null };
export type Medidas = {
  pesoKg: number | null; cinturaCm: number | null; barrigaCm: number | null; quadrilCm: number | null;
  peitoralCm: number | null; bracoCm: number | null; pernaCm: number | null;
};
export type Avaliacao = { id: string; data: string; medidas: Medidas };

const enviar = (method: string, corpo?: unknown): RequestInit => ({ method, body: corpo === undefined ? undefined : JSON.stringify(corpo) });

export const obterDados = () => api<DadosPessoais>('/eu/dados');
export const salvarDados = (d: DadosPessoais) => api<DadosPessoais>('/eu/dados', enviar('PUT', d));
export const concluirOnboarding = () => api<void>('/eu/onboarding', enviar('POST'));

/** RN-003 */
export const consentirSaude = () => api<void>('/eu/consentimento-saude', enviar('PUT'));
export const revogarSaude = () => api<void>('/eu/consentimento-saude', enviar('DELETE'));

export const salvarIncremento = (i: Incremento) => api<PerfilAcademia>('/academia/perfil/incrementos', enviar('PUT', i));

export const listarGrupos = () => api<GrupoMuscular[]>('/catalogo/grupos-musculares');
export const listarRestricoes = () => api<Restricao[]>('/restricoes');
export const criarRestricao = (r: { grupoMuscularId: string; descricao: string; orientacao: string | null }) =>
  api<Restricao>('/restricoes', enviar('POST', { ...r, regiao: null }));
export const resolverRestricao = (id: string) => api<Restricao>(`/restricoes/${encodeURIComponent(id)}/resolver`, enviar('POST'));

export const listarEvitados = () => api<ExercicioEvitado[]>('/academia/exercicios-evitados');
export const evitarExercicio = (id: string) => api<void>(`/academia/exercicios-evitados/${encodeURIComponent(id)}`, enviar('PUT', { motivo: null }));
export const deixarDeEvitar = (id: string) => api<void>(`/academia/exercicios-evitados/${encodeURIComponent(id)}`, enviar('DELETE'));

export const listarAvaliacoes = () => api<Avaliacao[]>('/avaliacoes');
export const registrarAvaliacao = (medidas: Partial<Medidas>) => api<Avaliacao>('/avaliacoes', enviar('POST', { data: null, medidas, observacao: null }));
export const registrarPeso = (pesoKg: number) => registrarAvaliacao({ pesoKg });
