import { api } from './cliente';

// M2 · T09 Revisão de progressão (RN-043 a RN-049G)

export type StatusDecisao = 'sugerida' | 'aprovada' | 'alterada' | 'rejeitada';
export type AcaoDecisao = 'aceitar' | 'manter' | 'alterar';

export type SerieRevisao = { seriePrescritaId: string; numero: number; tipo: string; antes: number | null; depois: number | null };

export type ItemRevisao = {
  id: string;
  exercicioPrescritoId: string;
  exercicio: string;
  sessao: string;
  regra: string;
  motivo: string;
  status: StatusDecisao;
  series: SerieRevisao[];
};

export type Revisao = {
  mesocicloId: string;
  numero: number;
  semanaOrigem: number;
  semanaDestino: number;
  fimDoMesociclo: boolean;
  pendentes: number;
  itens: ItemRevisao[];
};

export type Pendencia = { mesocicloId: string; numero: number; semanaDestino: number | null; pendentes: number; gerarProximoMes: boolean };

export type ProximoMes = { mesocicloId: string; numero: number; avisos: string[] };

/** undefined = nada a revisar (204). */
export const pendenciaProgressao = () => api<Pendencia | undefined>('/progressao/pendente');

export const obterRevisao = (mesocicloId?: string, semana?: number) => {
  const q = [
    mesocicloId ? `mesocicloId=${encodeURIComponent(mesocicloId)}` : null,
    semana != null ? `semana=${semana}` : null,
  ].filter(Boolean);
  return api<Revisao>(`/progressao/revisao${q.length ? `?${q.join('&')}` : ''}`);
};

export const decidir = (id: string, acao: AcaoDecisao, cargas?: (number | null)[]) =>
  api<ItemRevisao>(`/progressao/decisoes/${encodeURIComponent(id)}`, {
    method: 'POST',
    body: JSON.stringify({ acao, cargas: cargas ?? null }),
  });

export const aceitarTodas = (mesocicloId: string, semana: number) =>
  api<{ aceitas: number }>(`/progressao/mesociclos/${encodeURIComponent(mesocicloId)}/semanas/${semana}/aceitar-todas`, { method: 'POST' });

export const gerarProximoMes = (mesocicloId: string, comecarComDeload: boolean) =>
  api<ProximoMes>(`/progressao/mesociclos/${encodeURIComponent(mesocicloId)}/proximo-mes?deload=${comecarComDeload}`, { method: 'POST' });
