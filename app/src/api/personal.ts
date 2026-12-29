import { api } from './cliente';

// RN-077: o que o personal com IA guarda sobre o usuário.
export type FichaAtleta = { versao: number; conteudo: string; criadoEm: string };
export type DiarioPersonal = { id: string; iniciadoEm: string; encerradoEm: string; texto: string };
/** Os dois do mais novo ao mais antigo. */
export type MemoriaPersonal = { fichas: FichaAtleta[]; diarios: DiarioPersonal[] };

export const obterMemoria = () => api<MemoriaPersonal>('/ia/memoria');
export const apagarFichas = () => api<void>('/ia/memoria/ficha', { method: 'DELETE' });
export const apagarDiarios = () => api<void>('/ia/memoria/diario', { method: 'DELETE' });
