import { memo, useState } from 'react';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import type { Substituto } from '../../api/tipos';
import { consentirSaude } from '../../api/perfil';
import { useAuth } from '../../auth/AuthContext';
import { cores } from '../../tema';

type Painel = 'fechado' | 'troca' | 'dor' | 'dorRegistrada';

type Props = {
  nomeOriginal: string;
  substitutos: Substituto[];
  /** null = fazendo o exercício prescrito. */
  substitutoAtual: Substituto | null;
  aoTrocar: (s: Substituto | null) => void;
  aoRegistrarDor: (descricao: string) => Promise<void>;
};

const DESCRICAO_MAX = 500;

/** T04: botões "Trocar exercício" e "Senti dor" (RN-041) de um exercício. */
export const AcoesExercicio = memo(function AcoesExercicio(p: Props) {
  const [painel, setPainel] = useState<Painel>('fechado');
  const [descricao, setDescricao] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [erroConsentimento, setErroConsentimento] = useState<string | null>(null);
  const { usuario, atualizarUsuario } = useAuth();

  /** RN-003: dor é dado de saúde; a autorização é pedida na primeira vez. */
  const autorizar = async () => {
    setErroConsentimento(null);
    try {
      await consentirSaude();
      atualizarUsuario({ consentiuSaude: true });
    } catch {
      setErroConsentimento('Não foi possível registrar a autorização. Verifique a internet e tente de novo.');
    }
  };

  const alternar = (alvo: Painel) => setPainel((atual) => (atual === alvo ? 'fechado' : alvo));
  const trocar = (s: Substituto | null) => {
    p.aoTrocar(s);
    setPainel('fechado');
  };

  const registrarDor = async () => {
    if (!descricao.trim() || salvando) return;
    setSalvando(true);
    try {
      await p.aoRegistrarDor(descricao);
      setDescricao('');
      setPainel('dorRegistrada');
    } finally {
      setSalvando(false);
    }
  };

  // RN-041: depois da dor, sugere o substituto (se houver e ainda não trocou)
  const sugestao = p.substitutoAtual == null ? p.substitutos[0] : undefined;

  return (
    <View style={e.caixa}>
      <View style={e.botoes}>
        {p.substitutos.length > 0 && (
          <Pressable accessibilityRole="button" style={e.botao} onPress={() => alternar('troca')}>
            <Text style={e.botaoTexto}>Trocar exercício</Text>
          </Pressable>
        )}
        <Pressable accessibilityRole="button" style={[e.botao, e.botaoDor]} onPress={() => alternar('dor')}>
          <Text style={e.botaoTexto}>Senti dor</Text>
        </Pressable>
      </View>

      {painel === 'troca' && (
        <View style={e.painel}>
          {p.substitutoAtual && (
            <Opcao rotulo={`Voltar para ${p.nomeOriginal}`} onPress={() => trocar(null)} />
          )}
          {p.substitutos
            .filter((s) => s.id !== p.substitutoAtual?.id)
            .map((s) => (
              <Opcao key={s.id} rotulo={s.nome} onPress={() => trocar(s)} />
            ))}
        </View>
      )}

      {painel === 'dor' && usuario?.consentiuSaude !== true && (
        <View style={e.painel}>
          <Text style={e.botaoTexto}>
            Dor é um dado de saúde. Você autoriza o app a guardar esse registro? Dá para retirar a autorização no Perfil.
          </Text>
          <Pressable accessibilityRole="button" style={[e.botao, { alignSelf: 'flex-start' }]} onPress={() => void autorizar()}>
            <Text style={e.botaoTexto}>Autorizar</Text>
          </Pressable>
          {erroConsentimento && <Text style={e.botaoTexto}>{erroConsentimento}</Text>}
        </View>
      )}

      {painel === 'dor' && usuario?.consentiuSaude === true && (
        <View style={e.painel}>
          <TextInput
            accessibilityLabel="Descreva a dor"
            style={e.campo}
            placeholder="Onde e como dói? (ex.: pontada no ombro direito na descida)"
            placeholderTextColor={cores.textoSuave}
            value={descricao}
            onChangeText={setDescricao}
            maxLength={DESCRICAO_MAX}
            multiline
            autoFocus
          />
          <Pressable
            accessibilityRole="button"
            disabled={!descricao.trim() || salvando}
            style={[e.botao, e.botaoDor, { alignSelf: 'flex-start', opacity: descricao.trim() ? 1 : 0.5 }]}
            onPress={registrarDor}
          >
            <Text style={e.botaoTexto}>Registrar dor</Text>
          </Pressable>
        </View>
      )}

      {painel === 'dorRegistrada' && (
        <View style={e.painel}>
          <Text style={e.registrada}>Dor registrada. Se piorar, pare o exercício.</Text>
          {sugestao && <Opcao rotulo={`Sugestão: trocar para ${sugestao.nome}`} onPress={() => trocar(sugestao)} />}
        </View>
      )}
    </View>
  );
});

function Opcao({ rotulo, onPress }: { rotulo: string; onPress: () => void }) {
  return (
    <Pressable accessibilityRole="button" style={e.opcao} onPress={onPress}>
      <Text style={e.opcaoTexto}>{rotulo}</Text>
    </Pressable>
  );
}

const e = StyleSheet.create({
  caixa: { gap: 8, marginTop: 4 },
  botoes: { flexDirection: 'row', gap: 8, flexWrap: 'wrap' },
  botao: { borderColor: cores.borda, borderWidth: 1, borderRadius: 10, paddingHorizontal: 12, paddingVertical: 8 },
  botaoDor: { borderColor: cores.erro },
  botaoTexto: { color: cores.texto, fontSize: 13 },
  painel: { backgroundColor: cores.superficie, borderRadius: 12, padding: 10, gap: 8 },
  campo: {
    backgroundColor: cores.fundo, borderColor: cores.borda, borderWidth: 1, borderRadius: 10,
    color: cores.texto, fontSize: 15, minHeight: 64, padding: 10, textAlignVertical: 'top',
  },
  opcao: { paddingVertical: 10, borderBottomColor: cores.borda, borderBottomWidth: 1 },
  opcaoTexto: { color: cores.primaria, fontSize: 15 },
  registrada: { color: cores.texto, fontSize: 14 },
});
