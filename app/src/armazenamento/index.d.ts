export function lerSeguro(chave: string): Promise<string | null>;
export function gravarSeguro(chave: string, valor: string): Promise<void>;
export function apagarSeguro(chave: string): Promise<void>;
