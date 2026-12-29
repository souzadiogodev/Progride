import { Directory, File, Paths } from 'expo-file-system';
import { API_URL } from '../../api/cliente';

// Celular: arquivos do site do Progride, guardados na pasta de cache do app.
const ORIGEM = `${(process.env.EXPO_PUBLIC_MIDIA_URL ?? API_URL.replace(/\/api$/, '')).replace(/\/$/, '')}/animacoes/`;
const INDICE = 'indice.json';

function pasta() {
  const p = new Directory(Paths.cache, 'animacoes');
  p.create({ intermediates: true, idempotent: true });
  return p;
}

/** Baixa com outro nome e só depois troca: queda no meio não deixa arquivo pela metade. */
async function baixar(nome: string): Promise<File> {
  const parcial = new File(pasta(), `${nome}.parcial`);
  await File.downloadFileAsync(ORIGEM + nome, parcial, { idempotent: true });
  const pronto = new File(pasta(), nome);
  if (pronto.exists) pronto.delete();
  await parcial.move(pronto);
  return new File(pasta(), nome);
}

async function obter(nome: string): Promise<File> {
  const guardado = new File(pasta(), nome);
  return guardado.exists ? guardado : baixar(nome);
}

export async function lerIndice(): Promise<unknown> {
  try {
    return JSON.parse(await (await baixar(INDICE)).text());
  } catch (erro) {
    const guardado = new File(pasta(), INDICE);
    if (!guardado.exists) throw erro;
    return JSON.parse(await guardado.text());
  }
}

export const lerBytes = async (nome: string): Promise<ArrayBuffer> => (await obter(nome)).arrayBuffer();

export const abrirArquivo = async (nome: string) => ({ uri: (await obter(nome)).uri, liberar: () => undefined });

export async function limparAntigos(validos: ReadonlySet<string>) {
  for (const item of pasta().list()) if (item.name !== INDICE && !validos.has(item.name)) item.delete();
}
