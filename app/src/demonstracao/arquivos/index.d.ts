/** Lista das animações: busca a versão nova e, sem internet, usa a última guardada. */
export function lerIndice(): Promise<unknown>;
/** Conteúdo de um arquivo, baixado na primeira vez e guardado no aparelho (RN-039F). */
export function lerBytes(nome: string): Promise<ArrayBuffer>;
/** Endereço local de um arquivo guardado, para texturas. Chame `liberar` depois de usar. */
export function abrirArquivo(nome: string): Promise<{ uri: string; liberar: () => void }>;
/** Apaga do aparelho as versões que não estão mais na lista. */
export function limparAntigos(validos: ReadonlySet<string>): Promise<void>;
