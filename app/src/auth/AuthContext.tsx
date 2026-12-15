import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { Platform } from 'react-native';
import * as cliente from '../api/cliente';
import type { Usuario } from '../api/cliente';

type Estado = { carregando: boolean; usuario: Usuario | null };

type ContextoAuth = Estado & {
  entrar: (email: string, senha: string) => Promise<void>;
  cadastrar: (nome: string, email: string, senha: string, aceitaTermos: boolean) => Promise<void>;
  sair: () => Promise<void>;
};

const Contexto = createContext<ContextoAuth | null>(null);
const dispositivo = `${Platform.OS} ${Platform.Version}`;

export function AuthProvider({ children }: { children: ReactNode }) {
  const [estado, setEstado] = useState<Estado>({ carregando: true, usuario: null });

  useEffect(() => {
    cliente.definirAoExpirarSessao(() => setEstado({ carregando: false, usuario: null }));
    // Restaura a sessão ao abrir o app
    (async () => {
      try {
        if (await cliente.renovarSessao()) {
          const usuario = await cliente.api<Usuario>('/eu');
          await cliente.lembrarUsuario(usuario);
          setEstado({ carregando: false, usuario });
          return;
        }
      } catch (e) {
        // ADR-004: sem conexão, entra com o último usuário para o treino funcionar offline;
        // o token é renovado na primeira chamada que voltar a ter rede.
        if (e instanceof cliente.ErroApi && e.status === 0) {
          const lembrado = await cliente.usuarioLembrado();
          if (lembrado) {
            setEstado({ carregando: false, usuario: lembrado });
            return;
          }
        }
      }
      setEstado({ carregando: false, usuario: null });
    })();
  }, []);

  const entrar = useCallback(async (email: string, senha: string) => {
    const r = await cliente.autenticar('login', { email, senha, dispositivo });
    setEstado({ carregando: false, usuario: r.usuario });
  }, []);

  const cadastrar = useCallback(async (nome: string, email: string, senha: string, aceitaTermos: boolean) => {
    const r = await cliente.autenticar('registrar', { nome, email, senha, aceitaTermos, dispositivo });
    setEstado({ carregando: false, usuario: r.usuario });
  }, []);

  const sair = useCallback(async () => {
    await cliente.sair();
    setEstado({ carregando: false, usuario: null });
  }, []);

  const valor = useMemo(() => ({ ...estado, entrar, cadastrar, sair }), [estado, entrar, cadastrar, sair]);
  return <Contexto.Provider value={valor}>{children}</Contexto.Provider>;
}

export function useAuth() {
  const c = useContext(Contexto);
  if (!c) throw new Error('useAuth fora do AuthProvider');
  return c;
}
