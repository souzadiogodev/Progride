import { api, salvarSessao, type RespostaAutenticacao } from './cliente';

// T13 (conta)

export type Sessao = { id: string; dispositivo: string | null; ultimoUso: string; atual: boolean };

export const listarSessoes = () => api<Sessao[]>('/eu/sessoes');

/** RN-008: as duas ações derrubam todas as sessões e devolvem uma nova só para este aparelho. */
export const trocarSenha = async (senhaAtual: string, novaSenha: string) =>
  salvarSessao(await api<RespostaAutenticacao>('/eu/senha', { method: 'PUT', body: JSON.stringify({ senhaAtual, novaSenha }) }));
export const sairDosOutros = async () =>
  salvarSessao(await api<RespostaAutenticacao>('/eu/sessoes/encerrar-outras', { method: 'POST' }));
