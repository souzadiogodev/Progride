import { useCallback, useEffect, useMemo, useState } from 'react';
import { randomUUID } from 'expo-crypto';
import type { Mesociclo, SerieExecutada, Sensacao, Sessao, SessaoExecutada } from '../api/tipos';
import { armazem, type SerieLocal } from './armazem';
import { sincronizador } from './sincronizador';

export type RegistroSerie = {
  exercicioId: string;
  seriePrescritaId: string | null;
  numeroSerie: number;
  cargaKg: number | null;
  reps: number | null;
  tempoSeg: number | null;
  sensacao: Sensacao;
  /** Id da série sendo corrigida (RN-038). */
  corrigeSerieId?: string | null;
};

export type PuloSerie = Pick<RegistroSerie, 'exercicioId' | 'seriePrescritaId' | 'numeroSerie'> & { motivo: string | null };

/**
 * Chave de uma série na tela: a série prescrita. Não usa o exercício, porque o feito pode ser
 * um substituto (T04 "Trocar exercício"). Série extra (sem prescrita) usa exercício + número.
 */
export const chaveSerie = (s: Pick<SerieExecutada, 'seriePrescritaId' | 'exercicioId' | 'numeroSerie'>) =>
  s.seriePrescritaId ?? `${s.exercicioId}#${s.numeroSerie}`;

/** Séries efetivas: a correção mais recente substitui a anterior (RN-038). */
function efetivas(series: SerieLocal[]): Map<string, SerieLocal> {
  const corrigidas = new Set(series.map((s) => s.corrigeSerieId).filter(Boolean));
  const mapa = new Map<string, SerieLocal>();
  for (const s of series) if (!corrigidas.has(s.id)) mapa.set(chaveSerie(s), s);
  return mapa;
}

/**
 * Sessão em execução (T04). Toda série é gravada primeiro no aparelho e responde na hora (RN-039A);
 * o envio fica com o sincronizador (outbox).
 */
export function useSessaoExecucao(mesociclo: Mesociclo, sessao: Sessao, semana: number) {
  const [sessaoExecutada, setSessaoExecutada] = useState<SessaoExecutada | null>(null);
  const [series, setSeries] = useState<SerieLocal[]>([]);

  // Retoma a sessão em andamento desta mesma sessão/semana ou começa uma nova.
  useEffect(() => {
    let ativo = true;
    (async () => {
      const aberta = await armazem.sessaoEmAndamento();
      const retomar = aberta && aberta.sessaoId === sessao.id && aberta.semanaNumero === semana ? aberta : null;
      const atual: SessaoExecutada = retomar ?? {
        id: randomUUID(),
        sessaoId: sessao.id,
        semanaNumero: semana,
        iniciadaEm: new Date().toISOString(),
        concluidaEm: null,
        status: 'em_andamento',
        versaoMesociclo: mesociclo.versao, // RN-039E: a versão usada fica registrada
      };
      if (!retomar) {
        await armazem.salvarSessao(atual);
        void sincronizador.sincronizar();
      }
      const gravadas = await armazem.seriesDaSessao(atual.id);
      if (!ativo) return;
      setSessaoExecutada(atual);
      setSeries(gravadas);
    })();
    return () => {
      ativo = false;
    };
  }, [mesociclo.versao, sessao.id, semana]);

  const gravar = useCallback(
    async (s: Omit<SerieExecutada, 'id' | 'sessaoExecutadaId' | 'registradaEm'>) => {
      if (!sessaoExecutada) return;
      const nova: SerieExecutada = {
        ...s,
        id: randomUUID(), // ADR-004: id gerado no aparelho
        sessaoExecutadaId: sessaoExecutada.id,
        registradaEm: new Date().toISOString(),
      };
      await armazem.salvarSerie(nova);
      setSeries((atuais) => [...atuais, { ...nova, syncStatus: 'pendente', tentativas: 0, erroMensagem: null }]);
      void sincronizador.sincronizar();
    },
    [sessaoExecutada],
  );

  const registrar = useCallback(
    (r: RegistroSerie) =>
      gravar({
        exercicioId: r.exercicioId,
        seriePrescritaId: r.seriePrescritaId,
        numeroSerie: r.numeroSerie,
        cargaKg: r.cargaKg,
        reps: r.reps,
        tempoSeg: r.tempoSeg,
        esforcoValor: r.sensacao,
        status: 'realizada',
        motivoNaoRealizada: null,
        corrigeSerieId: r.corrigeSerieId ?? null,
      }),
    [gravar],
  );

  // RN-040: série pulada fica registrada como não realizada
  const pular = useCallback(
    (p: PuloSerie) =>
      gravar({
        exercicioId: p.exercicioId,
        seriePrescritaId: p.seriePrescritaId,
        numeroSerie: p.numeroSerie,
        cargaKg: null,
        reps: null,
        tempoSeg: null,
        esforcoValor: null,
        status: 'nao_realizada',
        motivoNaoRealizada: p.motivo,
        corrigeSerieId: null,
      }),
    [gravar],
  );

  // RN-041: "Senti dor" grava na mesma fila offline das séries
  const registrarDor = useCallback(async (exercicioId: string, descricao: string, serieExecutadaId: string | null) => {
    await armazem.salvarDor({
      id: randomUUID(),
      exercicioId,
      serieExecutadaId,
      descricao: descricao.trim(),
      registradaEm: new Date().toISOString(),
    });
    void sincronizador.sincronizar();
  }, []);

  const registradas = useMemo(() => efetivas(series), [series]);

  const totalPrescritas = useMemo(
    () => sessao.exercicios.reduce((n, e) => n + e.series.filter((s) => s.semana === semana).length, 0),
    [sessao, semana],
  );

  /** RN-042: concluída se todas as séries foram registradas ou puladas; senão, parcial. */
  const encerrar = useCallback(async () => {
    if (!sessaoExecutada) return null;
    const status = registradas.size >= totalPrescritas ? 'concluida' : 'parcial';
    const encerrada: SessaoExecutada = { ...sessaoExecutada, status, concluidaEm: new Date().toISOString() };
    await armazem.salvarSessao(encerrada);
    setSessaoExecutada(encerrada);
    void sincronizador.sincronizar();
    return encerrada;
  }, [registradas.size, sessaoExecutada, totalPrescritas]);

  return { sessaoExecutada, registradas, totalPrescritas, registrar, pular, registrarDor, encerrar };
}
