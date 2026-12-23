import { useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../../App';
import { listarSessoes, sairDosOutros, trocarSenha } from '../../api/conta';
import { useAuth } from '../../auth/AuthContext';
import { cores, estilos } from '../../tema';
import { Botao } from '../Botao';
import { Secao } from './secoes';
import { usePedido } from './usePedido';

const SENHA_MIN = 8;
const SENHA_MAX = 128;

const quando = (iso: string) =>
  new Date(iso).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });

/** T13 · Conta */
export function ContaTela({ navigation }: NativeStackScreenProps<RotasPrivadas, 'Conta'>) {
  const insets = useSafeAreaInsets();
  const { usuario } = useAuth();
  const { valor: sessoes, setValor: setSessoes, erro, ocupado, executar } = usePedido(listarSessoes);
  const senha = usePedido(SEM_DADO);
  const [atual, setAtual] = useState('');
  const [nova, setNova] = useState('');
  const [repetida, setRepetida] = useState('');
  const [aviso, setAviso] = useState<{ texto: string; erro?: boolean } | null>(null);

  const alterar = async () => {
    setAviso(null);
    if (!atual) return setAviso({ texto: 'Informe a senha atual.', erro: true });
    if (nova.length < SENHA_MIN) return setAviso({ texto: `A nova senha deve ter pelo menos ${SENHA_MIN} caracteres.`, erro: true });
    if (nova !== repetida) return setAviso({ texto: 'As senhas novas não são iguais.', erro: true });
    if (!(await senha.executar(() => trocarSenha(atual, nova)))) return;
    setAtual('');
    setNova('');
    setRepetida('');
    setAviso({ texto: '✓ Senha alterada. Os outros aparelhos vão precisar entrar de novo.' });
    void executar(async () => setSessoes(await listarSessoes()));
  };

  const campo = (rotulo: string, valor: string, aoMudar: (v: string) => void, novo: boolean) => (
    <View style={{ gap: 4 }}>
      <Text style={estilos.rotulo}>{rotulo}</Text>
      <TextInput accessibilityLabel={rotulo} style={estilos.campo} value={valor} onChangeText={aoMudar} maxLength={SENHA_MAX}
        secureTextEntry autoCapitalize="none" autoComplete={novo ? 'new-password' : 'current-password'} />
    </View>
  );

  return (
    <ScrollView
      style={estilos.tela}
      contentContainerStyle={[e.conteudo, { paddingTop: insets.top + 12, paddingBottom: insets.bottom + 24 }]}
      keyboardShouldPersistTaps="handled"
    >
      <Pressable accessibilityRole="button" onPress={() => navigation.goBack()} hitSlop={8} style={e.voltar}>
        <Text style={estilos.link}>‹ Voltar</Text>
      </Pressable>
      <Text style={estilos.titulo}>Conta</Text>
      <Secao titulo={usuario?.nome ?? ''} ajuda={usuario?.email}>{null}</Secao>

      <Secao titulo="Trocar senha" ajuda="Ao trocar, os outros aparelhos saem da conta." erro={senha.erro}>
        {campo('Senha atual', atual, setAtual, false)}
        {campo('Nova senha', nova, setNova, true)}
        {campo('Repita a nova senha', repetida, setRepetida, true)}
        {aviso && <Text style={aviso.erro ? estilos.erro : e.texto}>{aviso.texto}</Text>}
        <Botao titulo="Trocar senha" onPress={alterar} carregando={senha.ocupado} />
      </Secao>

      <Secao titulo="Onde sua conta está aberta" ajuda="Não reconhece algum? Troque a senha." erro={erro}>
        {sessoes?.map((s) => (
          <View key={s.id}>
            <Text style={e.texto}>{s.dispositivo ?? 'Aparelho não identificado'}{s.atual ? ' (este aparelho)' : ''}</Text>
            <Text style={estilos.rotulo}>Último acesso: {quando(s.ultimoUso)}</Text>
          </View>
        ))}
        {sessoes?.some((s) => !s.atual) && (
          <>
            <Botao titulo="Sair dos outros aparelhos" carregando={ocupado}
              onPress={() => void executar(async () => { await sairDosOutros(); setSessoes(await listarSessoes()); })} />
            <Text style={estilos.rotulo}>Pode levar até 15 minutos para valer em todos.</Text>
          </>
        )}
      </Secao>
    </ScrollView>
  );
}

const SEM_DADO = async () => null;

const e = StyleSheet.create({
  conteudo: { padding: 16, gap: 12 },
  voltar: { alignSelf: 'flex-start' },
  texto: { color: cores.texto, fontSize: 15 },
});
