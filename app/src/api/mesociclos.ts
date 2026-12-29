import { api } from './cliente';
import type { EdicaoMesociclo, ExercicioCatalogo, Mesociclo, MesocicloResumo, NovoMesociclo, ResultadoMesociclo } from './tipos';

export const listarMesociclos = () => api<MesocicloResumo[]>('/mesociclos');

export const obterMesociclo = (id: string) => api<Mesociclo>(`/mesociclos/${encodeURIComponent(id)}`);

export const criarMesociclo = (n: NovoMesociclo) =>
  api<ResultadoMesociclo>('/mesociclos', { method: 'POST', body: JSON.stringify(n) });

/** RN-028A: o servidor preserva as semanas já iniciadas. */
export const editarMesociclo = (id: string, e: EdicaoMesociclo) =>
  api<ResultadoMesociclo>(`/mesociclos/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(e) });

export const ativarMesociclo = (id: string) =>
  api<MesocicloResumo>(`/mesociclos/${encodeURIComponent(id)}/ativar`, { method: 'POST' });

/** RN-070A: só rascunho sem treino registrado. */
export const descartarRascunho = (id: string) => api<void>(`/mesociclos/${encodeURIComponent(id)}`, { method: 'DELETE' });

/** Sem os evitados (RN-014), a não ser no Perfil, que precisa dos nomes deles. */
export const buscarExercicios = (busca: string, incluirEvitados = false) =>
  api<ExercicioCatalogo[]>(`/catalogo/exercicios?busca=${encodeURIComponent(busca.trim())}${incluirEvitados ? '&incluirEvitados=true' : ''}`);
