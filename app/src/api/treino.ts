import { api } from './cliente';
import type { Mesociclo, OcorrenciaDor, PerfilAcademia, ResultadoLote, SerieExecutada, SessaoComSeries, SessaoExecutada } from './tipos';

/** null quando não há mesociclo ativo (204). */
export const buscarMesocicloAtivo = () => api<Mesociclo | undefined>('/mesociclos/ativo').then((m) => m ?? null);

export const buscarPerfilAcademia = () => api<PerfilAcademia>('/academia/perfil');

export const buscarExecucoesRecentes = (dias = 30) => api<SessaoComSeries[]>(`/treino/execucoes/recentes?dias=${dias}`);

/** RN-039C: o servidor grava por id; reenviar o mesmo lote é seguro. */
export const enviarLoteExecucao = (sessoes: SessaoExecutada[], series: SerieExecutada[], dores: OcorrenciaDor[]) =>
  api<ResultadoLote>('/treino/execucoes/lote', { method: 'POST', body: JSON.stringify({ sessoes, series, dores }) });
