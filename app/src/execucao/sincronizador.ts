import { AppState, Platform } from 'react-native';
import { ErroApi } from '../api/cliente';
import { enviarLoteExecucao } from '../api/treino';
import type { OcorrenciaDor, SerieExecutada, SessaoExecutada } from '../api/tipos';
import { armazem, type ContagemFila, type DorLocal, type SerieLocal, type SessaoLocal } from './armazem';

// Outbox do treino em execução (ADR-004, RN-039B/C/D).
// pendente → enviando → sincronizada | erro; falha de rede = volta a pendente com espera crescente.

export type EstadoSync = ContagemFila & { enviando: boolean; semConexao: boolean };

const TAMANHO_LOTE = 100;
const ESPERA_INICIAL_MS = 2_000;
const ESPERA_MAXIMA_MS = 60_000;

type Ouvinte = (e: EstadoSync) => void;

// Campos de controle da fila ficam só no aparelho; o servidor recebe o contrato puro.
const sessaoParaEnvio = ({ syncStatus: _s, tentativas: _t, ...s }: SessaoLocal): SessaoExecutada => s;
const serieParaEnvio = ({ syncStatus: _s, tentativas: _t, erroMensagem: _e, ...s }: SerieLocal): SerieExecutada => s;
const dorParaEnvio = ({ syncStatus: _s, tentativas: _t, ...d }: DorLocal): OcorrenciaDor => d;

/** Erro que vale tentar de novo: sem rede, servidor fora (5xx), limite de requisições ou sessão expirada. */
const ehTransitorio = (e: unknown) =>
  !(e instanceof ErroApi) || e.status === 0 || e.status === 401 || e.status === 429 || e.status >= 500;

class SincronizadorExecucao {
  private estado: EstadoSync = { aguardando: 0, erro: 0, enviando: false, semConexao: false };
  private readonly ouvintes = new Set<Ouvinte>();
  private emExecucao: Promise<void> | null = null;
  private repetir = false;
  private espera = ESPERA_INICIAL_MS;
  private temporizador: ReturnType<typeof setTimeout> | null = null;
  private iniciado = false;

  /** Liga os gatilhos: voltar ao primeiro plano e (na web) voltar a conexão. Idempotente. */
  iniciar() {
    if (this.iniciado) return;
    this.iniciado = true;
    AppState.addEventListener('change', (s) => s === 'active' && this.sincronizar());
    if (Platform.OS === 'web') globalThis.addEventListener?.('online', () => this.sincronizar());
    void armazem.recuperarEnviando().then(() => this.sincronizar());
  }

  assinar(ouvinte: Ouvinte): () => void {
    this.ouvintes.add(ouvinte);
    ouvinte(this.estado);
    void this.atualizarContagem();
    return () => this.ouvintes.delete(ouvinte);
  }

  async tentarNovamente() {
    await armazem.reenfileirarErros();
    this.espera = ESPERA_INICIAL_MS;
    await this.sincronizar();
  }

  /** Envia tudo que estiver pendente. Chamadas durante um envio só agendam mais uma rodada. */
  sincronizar(): Promise<void> {
    if (this.emExecucao) {
      this.repetir = true;
      return this.emExecucao;
    }
    this.cancelarRetentativa();
    this.emExecucao = this.executar().finally(() => {
      this.emExecucao = null;
      if (this.repetir) {
        this.repetir = false;
        void this.sincronizar();
      }
    });
    return this.emExecucao;
  }

  private async executar() {
    this.publicar({ enviando: true });
    try {
      for (;;) {
        const { sessoes, series, dores } = await armazem.pendentes(TAMANHO_LOTE);
        if (sessoes.length + series.length + dores.length === 0) break;

        const ids = [...sessoes, ...series, ...dores].map((x) => x.id);
        await armazem.marcar(ids, 'enviando');
        try {
          const r = await enviarLoteExecucao(sessoes.map(sessaoParaEnvio), series.map(serieParaEnvio), dores.map(dorParaEnvio));
          await armazem.marcar(r.confirmadas, 'sincronizada');
          for (const rej of r.rejeitadas) await armazem.marcar([rej.id], 'erro', rej.mensagem); // definitivo: não reenvia sozinho
          this.espera = ESPERA_INICIAL_MS;
          this.publicar({ semConexao: false });
        } catch (e) {
          if (!ehTransitorio(e)) {
            await armazem.marcar(ids, 'erro', e instanceof Error ? e.message : 'Erro ao enviar.');
            continue;
          }
          await armazem.marcar(ids, 'pendente');
          this.publicar({ semConexao: e instanceof ErroApi && e.status === 0 });
          this.agendarRetentativa();
          break;
        }
      }
    } finally {
      this.publicar({ enviando: false });
      await this.atualizarContagem();
    }
  }

  private agendarRetentativa() {
    this.cancelarRetentativa();
    this.temporizador = setTimeout(() => void this.sincronizar(), this.espera);
    this.espera = Math.min(this.espera * 2, ESPERA_MAXIMA_MS); // 2s, 4s, 8s… (docs/02)
  }

  private cancelarRetentativa() {
    if (this.temporizador) clearTimeout(this.temporizador);
    this.temporizador = null;
  }

  private async atualizarContagem() {
    this.publicar(await armazem.contagem());
  }

  private publicar(parcial: Partial<EstadoSync>) {
    this.estado = { ...this.estado, ...parcial };
    this.ouvintes.forEach((o) => o(this.estado));
  }
}

export const sincronizador = new SincronizadorExecucao();
