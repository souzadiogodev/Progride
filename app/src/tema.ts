import { StyleSheet } from 'react-native';

export const cores = {
  fundo: '#0F1115',
  superficie: '#1A1D24',
  borda: '#2A2E37',
  texto: '#F2F4F7',
  textoSuave: '#9AA3B2',
  primaria: '#4ADE80',
  textoPrimaria: '#0F1115',
  erro: '#F87171',
  aviso: '#FBBF24',
};

export const estilos = StyleSheet.create({
  tela: { flex: 1, backgroundColor: cores.fundo },
  conteudo: { flexGrow: 1, justifyContent: 'center', padding: 24, gap: 12 },
  titulo: { color: cores.texto, fontSize: 32, fontWeight: '700' },
  subtitulo: { color: cores.textoSuave, fontSize: 16, marginBottom: 16 },
  rotulo: { color: cores.textoSuave, fontSize: 14 },
  campo: {
    backgroundColor: cores.superficie,
    borderColor: cores.borda,
    borderWidth: 1,
    borderRadius: 12,
    color: cores.texto,
    fontSize: 16,
    paddingHorizontal: 16,
    minHeight: 52,
  },
  botao: {
    backgroundColor: cores.primaria,
    borderRadius: 12,
    minHeight: 52,
    alignItems: 'center',
    justifyContent: 'center',
    marginTop: 8,
  },
  botaoTexto: { color: cores.textoPrimaria, fontSize: 16, fontWeight: '700' },
  link: { color: cores.primaria, fontSize: 15, textAlign: 'center', padding: 12 },
  erro: { color: cores.erro, fontSize: 14 },
});
