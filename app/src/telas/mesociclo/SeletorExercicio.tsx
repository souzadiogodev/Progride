import { useEffect, useState } from 'react';
import { ActivityIndicator, FlatList, Modal, Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { buscarExercicios } from '../../api/mesociclos';
import type { ExercicioCatalogo } from '../../api/tipos';
import { cores, estilos } from '../../tema';

const ESPERA_BUSCA_MS = 300;

type Props = { visivel: boolean; aoEscolher: (e: ExercicioCatalogo) => void; aoFechar: () => void };

/** Busca no catálogo (T08). Exercícios evitados não aparecem para o usuário (RN-014). */
export function SeletorExercicio({ visivel, aoEscolher, aoFechar }: Props) {
  const [busca, setBusca] = useState('');
  const [itens, setItens] = useState<ExercicioCatalogo[]>([]);
  const [carregando, setCarregando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    if (!visivel) return;
    let ativo = true;
    setCarregando(true);
    const id = setTimeout(async () => {
      try {
        const r = await buscarExercicios(busca);
        if (ativo) {
          setItens(r);
          setErro(null);
        }
      } catch {
        if (ativo) setErro('Esta função precisa de internet.');
      } finally {
        if (ativo) setCarregando(false);
      }
    }, ESPERA_BUSCA_MS);
    return () => {
      ativo = false;
      clearTimeout(id);
    };
  }, [busca, visivel]);

  return (
    <Modal visible={visivel} animationType="slide" onRequestClose={aoFechar}>
      <View style={[estilos.tela, e.conteudo]}>
        <View style={e.topo}>
          <Text style={e.titulo}>Adicionar exercício</Text>
          <Pressable accessibilityRole="button" onPress={aoFechar} hitSlop={8}>
            <Text style={estilos.link}>Fechar</Text>
          </Pressable>
        </View>
        <TextInput
          accessibilityLabel="Buscar exercício"
          style={estilos.campo}
          placeholder="Buscar (ex.: supino, remada)"
          placeholderTextColor={cores.textoSuave}
          value={busca}
          onChangeText={setBusca}
          autoFocus
        />
        {erro && <Text style={estilos.erro}>{erro}</Text>}
        {carregando && <ActivityIndicator color={cores.primaria} />}
        <FlatList
          data={itens}
          keyExtractor={(i) => i.id}
          keyboardShouldPersistTaps="handled"
          renderItem={({ item }) => (
            <Pressable accessibilityRole="button" style={e.item} onPress={() => aoEscolher(item)}>
              <Text style={e.nome}>{item.nome}</Text>
              <Text style={estilos.rotulo}>{item.tipoEquipamento.replace('_', ' ')}{item.tipoMedida === 'tempo' ? ' · tempo' : ''}</Text>
            </Pressable>
          )}
          ListEmptyComponent={!carregando && !erro ? <Text style={estilos.rotulo}>Nenhum exercício encontrado.</Text> : undefined}
        />
      </View>
    </Modal>
  );
}

const e = StyleSheet.create({
  conteudo: { padding: 16, gap: 12, paddingTop: 48 },
  topo: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  titulo: { color: cores.texto, fontSize: 20, fontWeight: '700' },
  item: { paddingVertical: 12, borderBottomColor: cores.borda, borderBottomWidth: 1, gap: 2 },
  nome: { color: cores.texto, fontSize: 16 },
});
