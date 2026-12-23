import { apagarSeguro, gravarSeguro, lerSeguro } from '../armazenamento';
import { dispositivo } from '../auth/dispositivo';

export const API_URL = (process.env.EXPO_PUBLIC_API_URL ?? 'http://localhost:8080').replace(/\/$/, '');

const CHAVE_REFRESH = 'progride.refresh';
const CHAVE_USUARIO = 'progride.usuario';

export type Usuario = { id: string; nome: string; email: string; papeis: string[];
  onboardingConcluido?: boolean; consentiuSaude?: boolean; objetivo?: string | null };
export type RespostaAutenticacao = {
  accessToken: string;
  expiraEm: string;
  refreshToken: string;
  usuario: Usuario;
};

export class ErroApi extends Error {
  constructor(public status: number, mensagem: string) {
    super(mensagem);
  }
}

// O access token fica só em memória; o refresh token no armazenamento seguro da plataforma (T01, ADR-010).
let accessToken: string | null = null;
let aoExpirarSessao: (() => void) | null = null;
let renovando: Promise<boolean> | null = null;

export function definirAoExpirarSessao(fn: () => void) {
  aoExpirarSessao = fn;
}

export async function salvarSessao(r: RespostaAutenticacao) {
  accessToken = r.accessToken;
  await gravarSeguro(CHAVE_REFRESH, r.refreshToken);
  await lembrarUsuario(r.usuario);
}

/** Dados públicos do usuário, para abrir o app sem internet (ADR-004). Só existe junto com o refresh token. */
export const lembrarUsuario = (u: Usuario) => gravarSeguro(CHAVE_USUARIO, JSON.stringify(u));

export async function usuarioLembrado(): Promise<Usuario | null> {
  if (!(await lerSeguro(CHAVE_REFRESH))) return null;
  const bruto = await lerSeguro(CHAVE_USUARIO);
  return bruto ? (JSON.parse(bruto) as Usuario) : null;
}

export async function limparSessao() {
  accessToken = null;
  await apagarSeguro(CHAVE_REFRESH);
  await apagarSeguro(CHAVE_USUARIO);
}

async function lerErro(res: Response): Promise<ErroApi> {
  if (res.status === 429) return new ErroApi(429, 'Muitas tentativas. Aguarde um minuto.');
  try {
    const corpo = await res.json();
    return new ErroApi(res.status, corpo.detail ?? corpo.title ?? 'Erro inesperado.');
  } catch {
    return new ErroApi(res.status, `Erro ${res.status}.`);
  }
}

async function enviar(caminho: string, init: RequestInit = {}, autenticado = true): Promise<Response> {
  const headers: Record<string, string> = { 'Content-Type': 'application/json' };
  if (autenticado && accessToken) headers.Authorization = `Bearer ${accessToken}`;
  try {
    return await fetch(`${API_URL}${caminho}`, { ...init, headers: { ...headers, ...(init.headers as object) } });
  } catch {
    throw new ErroApi(0, 'Sem conexão com o servidor.');
  }
}

/**
 * Tenta renovar a sessão com o refresh token salvo. false = sessão inválida (só com 401);
 * rede ou servidor fora do ar lançam ErroApi, para não derrubar o login de quem está treinando.
 * Chamadas simultâneas compartilham a mesma renovação.
 */
export function renovarSessao(): Promise<boolean> {
  renovando ??= (async () => {
    try {
      const refreshToken = await lerSeguro(CHAVE_REFRESH);
      if (!refreshToken) return false;
      const res = await enviar('/auth/renovar', { method: 'POST', body: JSON.stringify({ refreshToken, dispositivo }) }, false);
      if (!res.ok) {
        if (res.status !== 401) throw await lerErro(res);
        await limparSessao();
        return false;
      }
      await salvarSessao(await res.json());
      return true;
    } finally {
      renovando = null;
    }
  })();
  return renovando;
}

export async function api<T>(caminho: string, init: RequestInit = {}): Promise<T> {
  let res = await enviar(caminho, init);
  if (res.status === 401 && (await renovarSessao())) res = await enviar(caminho, init);
  if (res.status === 401) {
    await limparSessao();
    aoExpirarSessao?.();
  }
  if (!res.ok) throw await lerErro(res);
  return res.status === 204 ? (undefined as T) : res.json();
}

export async function autenticar(
  rota: 'login' | 'registrar',
  corpo: Record<string, unknown>,
): Promise<RespostaAutenticacao> {
  const res = await enviar(`/auth/${rota}`, { method: 'POST', body: JSON.stringify(corpo) }, false);
  if (!res.ok) throw await lerErro(res);
  const r: RespostaAutenticacao = await res.json();
  await salvarSessao(r);
  return r;
}

export async function sair() {
  const refreshToken = await lerSeguro(CHAVE_REFRESH);
  if (refreshToken) {
    await enviar('/auth/sair', { method: 'POST', body: JSON.stringify({ refreshToken }) }, false).catch(() => {});
  }
  await limparSessao();
}
