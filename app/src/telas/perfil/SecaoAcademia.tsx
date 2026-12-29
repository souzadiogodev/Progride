import { useState } from 'react';
import { StyleSheet, Text, TextInput, View } from 'react-native';
import { salvarIncremento } from '../../api/perfil';
import type { Incremento } from '../../api/tipos';
import { buscarPerfilAcademia } from '../../api/treino';
import { escreverPesos, lerPesos } from '../../dominio/listaDePesos';
import { cores } from '../../tema';
import { Botao } from '../Botao';
import { CampoNumero } from '../comum/CampoNumero';
import { Chip } from '../comum/Chip';
import { Secao, type PropsSalvar } from './secoes';
import { usePedido } from './usePedido';

const ROTULO_EQUIPAMENTO: Record<string, string> = {
  halter: 'Halteres', polia: 'Polia', maquina: 'Máquina', barra: 'Barra (total)', anilha: 'Anilha livre', outro: 'Outro',
};
const rotuloDe = (tipo: string) => ROTULO_EQUIPAMENTO[tipo] ?? tipo;

/** Texto da lista sendo editada por equipamento; null = pesos regulares ("de … em …"). */
type Listas = Record<string, string | null>;

/** RN-010: pesos que existem em cada equipamento, regulares ou um a um. */
export function SecaoAcademia({ aoSalvar }: PropsSalvar) {
  const { valor: perfil, setValor, erro, ocupado, executar } = usePedido(buscarPerfilAcademia);
  const [listas, setListas] = useState<Listas>({});
  const [salvo, setSalvo] = useState(false);
  const [aviso, setAviso] = useState<string | null>(null);

  const listaDe = (i: Incremento) =>
    i.tipoEquipamento in listas ? listas[i.tipoEquipamento] : i.valoresEspecificos?.length ? escreverPesos(i.valoresEspecificos) : null;
  const editou = () => { setSalvo(false); setAviso(null); };
  const mudar = (tipo: string, campos: Partial<Incremento>) => {
    editou();
    if (perfil) setValor({ ...perfil, incrementos: perfil.incrementos.map((i) => (i.tipoEquipamento === tipo ? { ...i, ...campos } : i)) });
  };
  const mudarLista = (tipo: string, texto: string | null) => { editou(); setListas((l) => ({ ...l, [tipo]: texto })); };

  const salvar = async () => {
    if (!perfil) return;
    // Confere tudo antes de enviar: um erro no meio deixaria a academia salva pela metade.
    const prontos: Incremento[] = [];
    for (const i of perfil.incrementos) {
      const texto = listaDe(i);
      const lida = texto == null ? null : lerPesos(texto);
      const problema = lida ? lida.erro : i.incrementoKg > 0 ? null : 'Informe de quanto em quanto o peso sobe.';
      if (problema) return setAviso(`${rotuloDe(i.tipoEquipamento)}: ${problema}`);
      prontos.push({ ...i, valoresEspecificos: lida?.pesos ?? null });
    }
    const ok = await executar(async () => {
      for (const i of prontos) await salvarIncremento(i);
    });
    setSalvo(ok);
    if (!ok) return;
    setValor({ ...perfil, incrementos: prontos });
    setListas({});
    aoSalvar?.();
  };

  return (
    <Secao titulo="Academia" ajuda="Os pesos que existem na sua academia, em kg. O app só sugere pesos que existem. Na barra, conte a barra junto." erro={aviso ?? erro}>
      {perfil?.incrementos.map((i) => (
        <Equipamento
          key={i.tipoEquipamento}
          incremento={i}
          lista={listaDe(i)}
          aoMudar={(campos) => mudar(i.tipoEquipamento, campos)}
          aoMudarLista={(texto) => mudarLista(i.tipoEquipamento, texto)}
        />
      ))}
      {salvo && <Text style={e.texto}>✓ Academia salva</Text>}
      {perfil && <Botao titulo={aoSalvar ? 'Salvar e continuar' : 'Salvar academia'} onPress={() => void salvar()} carregando={ocupado} />}
    </Secao>
  );
}

type PropsEquipamento = {
  incremento: Incremento;
  lista: string | null;
  aoMudar: (campos: Partial<Incremento>) => void;
  aoMudarLista: (texto: string | null) => void;
};

function Equipamento({ incremento: i, lista, aoMudar, aoMudarLista }: PropsEquipamento) {
  const nome = rotuloDe(i.tipoEquipamento);
  const lida = lista ? lerPesos(lista) : null;
  return (
    <View style={e.equipamento}>
      <View style={e.linha}>
        <Text style={[e.texto, { flex: 1 }]}>{nome}</Text>
        <Chip rotulo="Um a um" ativo={lista != null} onPress={() => aoMudarLista(lista == null ? escreverPesos(i.valoresEspecificos ?? []) : null)} />
      </View>
      {lista == null ? (
        <View style={e.linha}>
          <CampoNumero rotulo="de … em …" decimal valor={i.incrementoKg || null} aoMudar={(v) => aoMudar({ incrementoKg: v ?? 0 })} />
          {/* 0 = não informado (RN-015A) */}
          <CampoNumero rotulo="menor peso" decimal valor={i.cargaMinKg || null} aoMudar={(v) => aoMudar({ cargaMinKg: v ?? 0 })} />
        </View>
      ) : (
        <>
          <TextInput
            accessibilityLabel={`Pesos de ${nome}`}
            style={e.lista}
            value={lista}
            onChangeText={aoMudarLista}
            placeholder="Ex.: 5 10 12,5 15 20"
            placeholderTextColor={cores.textoSuave}
            multiline
            autoCorrect={false}
          />
          {lida && (
            <Text style={lida.erro ? e.erro : e.nota}>
              {lida.erro ?? `${lida.pesos.length} ${lida.pesos.length === 1 ? 'peso' : 'pesos'}: ${escreverPesos(lida.pesos).split(' ').join(' · ')}`}
            </Text>
          )}
          {i.tipoEquipamento === 'maquina' && <Text style={e.nota}>A lista vale para todas as máquinas.</Text>}
        </>
      )}
    </View>
  );
}

const e = StyleSheet.create({
  equipamento: { gap: 8, paddingBottom: 12, borderBottomWidth: StyleSheet.hairlineWidth, borderBottomColor: cores.borda },
  linha: { flexDirection: 'row', alignItems: 'center', gap: 12 },
  texto: { color: cores.texto, fontSize: 15 },
  nota: { color: cores.textoSuave, fontSize: 13 },
  erro: { color: cores.erro, fontSize: 13 },
  lista: {
    backgroundColor: cores.fundo, borderColor: cores.borda, borderWidth: 1, borderRadius: 10,
    color: cores.texto, fontSize: 16, minHeight: 64, padding: 10, textAlignVertical: 'top',
  },
});
