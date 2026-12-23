import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import * as cliente from '../api/cliente';
import type { Usuario } from '../api/cliente';
import { armazem } from '../execucao/armazem';
import { dispositivo } from './dispositivo';

type Estado = { carregando: boolean; usuario: Usuario | null };

type ContextoAuth = Estado & {
  entrar: (email: string, senha: string) => Promise<void>;
  cadastrar: (nome: string, email: string, senha: string, aceitaTermos: boolean) => Promise<void>;
  sair: () => Promise<void>;
  /** Reflete na hora o que mudou no perfil (onboarding, consentimento, objetivo). */
  atualizarUsuario: (campos: Partial<Usuario>) => void;
};

const Contexto = createContext<ContextoAuth | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [estado, setEstado] = useState<Estado>({ carregando: true, usuario: null });

  useEffect(() => {
    cliente.definirAoExpirarSessao(() => setEstado({ carregando: false, usuario: null }));
    // Restaura a sessão ao abrir o app
    (async () => {
      try {
        if (await cliente.renovarSessao()) {
          const usuario = await cliente.api<Usuario>('/eu');
          await armazem.abrirPara(usuario.id);
          setEstado({ carregando: false, usuario });
          return;
        }
      } catch {
        // ADR-004: sem conexão ou com o servidor fora do ar, entra com o último usuário para o treino funcionar;
        // o token é renovado na primeira chamada que der certo. Sessão inválida já apagou o lembrado.
        const lembrado = await cliente.usuarioLembrado();
        if (lembrado) {
          await armazem.abrirPara(lembrado.id);
          setEstado({ carregando: false, usuario: lembrado });
          return;
        }
      }
      setEstado({ carregando: false, usuario: null });
    })();
  }, []);

  const entrar = useCallback(async (email: string, senha: string) => {
    const r = await cliente.autenticar('login', { email, senha, dispositivo });
    await armazem.abrirPara(r.usuario.id);
    setEstado({ carregando: false, usuario: r.usuario });
  }, []);

  const cadastrar = useCallback(async (nome: string, email: string, senha: string, aceitaTermos: boolean) => {
    const r = await cliente.autenticar('registrar', { nome, email, senha, aceitaTermos, dispositivo });
    await armazem.abrirPara(r.usuario.id);
    setEstado({ carregando: false, usuario: r.usuario });
  }, []);

  const sair = useCallback(async () => {
    await cliente.sair();
    setEstado({ carregando: false, usuario: null });
  }, []);

  const atualizarUsuario = useCallback((campos: Partial<Usuario>) => {
    setEstado((atual) => (atual.usuario ? { ...atual, usuario: { ...atual.usuario, ...campos } } : atual));
  }, []);

  useEffect(() => {
    if (estado.usuario) void cliente.lembrarUsuario(estado.usuario);
  }, [estado.usuario]);

  const valor = useMemo(
    () => ({ ...estado, entrar, cadastrar, sair, atualizarUsuario }),
    [estado, entrar, cadastrar, sair, atualizarUsuario],
  );
  return <Contexto.Provider value={valor}>{children}</Contexto.Provider>;
}

export function useAuth() {
  const c = useContext(Contexto);
  if (!c) throw new Error('useAuth fora do AuthProvider');
  return c;
}
