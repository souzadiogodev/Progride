import { useState } from 'react';
import { KeyboardAvoidingView, Platform, ScrollView, Text, TextInput } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useAuth } from '../auth/AuthContext';
import { cores, estilos } from '../tema';
import { Botao } from './Botao';
import type { RotasPublicas } from '../../App';

// T01 · Login
export function LoginTela({ navigation }: NativeStackScreenProps<RotasPublicas, 'Login'>) {
  const { entrar } = useAuth();
  const [email, setEmail] = useState('');
  const [senha, setSenha] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [carregando, setCarregando] = useState(false);

  async function enviar() {
    if (!email.trim() || !senha) return setErro('Preencha e-mail e senha.');
    setErro(null);
    setCarregando(true);
    try {
      await entrar(email, senha);
    } catch (e) {
      setErro((e as Error).message);
    } finally {
      setCarregando(false);
    }
  }

  return (
    <KeyboardAvoidingView style={estilos.tela} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
      <ScrollView contentContainerStyle={estilos.conteudo} keyboardShouldPersistTaps="handled">
        <Text style={estilos.titulo}>Progride</Text>
        <Text style={estilos.subtitulo}>Seu treino, semana a semana.</Text>

        <Text style={estilos.rotulo}>E-mail</Text>
        <TextInput
          style={estilos.campo}
          value={email}
          onChangeText={setEmail}
          autoCapitalize="none"
          autoComplete="email"
          keyboardType="email-address"
          placeholder="voce@email.com"
          placeholderTextColor={cores.textoSuave}
        />
        <Text style={estilos.rotulo}>Senha</Text>
        <TextInput
          style={estilos.campo}
          value={senha}
          onChangeText={setSenha}
          secureTextEntry
          autoComplete="password"
          placeholder="Sua senha"
          placeholderTextColor={cores.textoSuave}
          onSubmitEditing={enviar}
        />

        {erro && <Text style={estilos.erro}>{erro}</Text>}
        <Botao titulo="Entrar" onPress={enviar} carregando={carregando} />
        <Text style={estilos.link} onPress={() => navigation.navigate('Cadastro')}>
          Não tem conta? Cadastre-se
        </Text>
      </ScrollView>
    </KeyboardAvoidingView>
  );
}
