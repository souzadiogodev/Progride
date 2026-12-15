// Web/PWA (ADR-010): não há SecureStore no navegador; na F1 o refresh token fica no localStorage.
// Melhoria futura: cookie HttpOnly emitido pela API.
export async function lerSeguro(chave: string): Promise<string | null> {
  return globalThis.localStorage?.getItem(chave) ?? null;
}
export async function gravarSeguro(chave: string, valor: string): Promise<void> {
  globalThis.localStorage?.setItem(chave, valor);
}
export async function apagarSeguro(chave: string): Promise<void> {
  globalThis.localStorage?.removeItem(chave);
}
