// Web/PWA: arquivos do próprio site, guardados no Cache do navegador.
const PASTA = '/animacoes/';
const INDICE = 'indice.json';
const CACHE = 'progride-animacoes';

/** Fora de https o navegador não oferece cache: segue sem guardar. */
const abrirCache = () => ('caches' in globalThis ? caches.open(CACHE).catch(() => null) : Promise.resolve(null));

async function baixar(nome: string): Promise<Response> {
  const resposta = await fetch(PASTA + nome);
  // Arquivo que não existe pode voltar como a página do app (SPA), com status 200.
  if (!resposta.ok || resposta.headers.get('content-type')?.includes('text/html')) throw new Error(`Arquivo ausente: ${nome}`);
  return resposta;
}

async function guardar(cache: Cache | null, nome: string, resposta: Response) {
  await cache?.put(PASTA + nome, resposta).catch(() => undefined); // sem espaço: só não guarda
}

async function obter(nome: string): Promise<Response> {
  const cache = await abrirCache();
  const guardada = await cache?.match(PASTA + nome);
  if (guardada) return guardada;
  const resposta = await baixar(nome);
  await guardar(cache, nome, resposta.clone());
  return resposta;
}

export async function lerIndice(): Promise<unknown> {
  const cache = await abrirCache();
  try {
    const resposta = await baixar(INDICE);
    await guardar(cache, INDICE, resposta.clone());
    return await resposta.json();
  } catch (erro) {
    const guardada = await cache?.match(PASTA + INDICE);
    if (!guardada) throw erro;
    return guardada.json();
  }
}

export const lerBytes = async (nome: string) => (await obter(nome)).arrayBuffer();

export async function abrirArquivo(nome: string) {
  const uri = URL.createObjectURL(await (await obter(nome)).blob());
  return { uri, liberar: () => URL.revokeObjectURL(uri) };
}

export async function limparAntigos(validos: ReadonlySet<string>) {
  const cache = await abrirCache();
  for (const pedido of (await cache?.keys()) ?? []) {
    const nome = new URL(pedido.url).pathname.slice(PASTA.length);
    if (nome !== INDICE && !validos.has(nome)) await cache?.delete(pedido);
  }
}
