import { useState } from 'react';
import { KeyboardAvoidingView, Platform, Pressable, ScrollView, Switch, Text, TextInput } from 'react-native';
import { useAuth } from '../auth/AuthContext';
import { cores, estilos } from '../tema';
import { Botao } from './Botao';

// T01 · Cadastro (RN-002: aceite de Termos e Privacidade)
export function CadastroTela() {
  const { cadastrar } = useAuth();
  const [nome, setNome] = useState('');
  const [email, setEmail] = useState('');
  const [senha, setSenha] = useState('');
  const [aceita, setAceita] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [carregando, setCarregando] = useState(false);

  async function enviar() {
    if (!nome.trim() || !email.trim() || !senha) return setErro('Preencha todos os campos.');
    if (senha.length < 8) return setErro('A senha deve ter pelo menos 8 caracteres.');
    if (!aceita) return setErro('É preciso aceitar os Termos de Uso e a Política de Privacidade.');
    setErro(null);
    setCarregando(true);
    try {
      await cadastrar(nome, email, senha, aceita);
    } catch (e) {
      setErro((e as Error).message);
    } finally {
      setCarregando(false);
    }
  }

  return (
    <KeyboardAvoidingView style={estilos.tela} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
      <ScrollView contentContainerStyle={estilos.conteudo} keyboardShouldPersistTaps="handled">
        <Text style={estilos.rotulo}>Nome</Text>
        <TextInput style={estilos.campo} value={nome} onChangeText={setNome} autoComplete="name" />
        <Text style={estilos.rotulo}>E-mail</Text>
        <TextInput
          style={estilos.campo}
          value={email}
          onChangeText={setEmail}
          autoCapitalize="none"
          autoComplete="email"
          keyboardType="email-address"
        />
        <Text style={estilos.rotulo}>Senha (mínimo 8 caracteres)</Text>
        <TextInput style={estilos.campo} value={senha} onChangeText={setSenha} secureTextEntry autoComplete="new-password" />

        <Pressable
          accessibilityRole="switch"
          accessibilityState={{ checked: aceita }}
          onPress={() => setAceita(!aceita)}
          style={{ flexDirection: 'row', alignItems: 'center', gap: 12, paddingVertical: 8 }}
        >
          <Switch value={aceita} onValueChange={setAceita} trackColor={{ true: cores.primaria }} />
          <Text style={[estilos.rotulo, { flex: 1 }]}>Li e aceito os Termos de Uso e a Política de Privacidade</Text>
        </Pressable>

        {erro && <Text style={estilos.erro}>{erro}</Text>}
        <Botao titulo="Criar conta" onPress={enviar} carregando={carregando} />
      </ScrollView>
    </KeyboardAvoidingView>
  );
}
