import { useCallback, useState, type ReactNode } from 'react';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { buscarExercicios } from '../../api/mesociclos';
import {
  consentirSaude, criarRestricao, deixarDeEvitar, evitarExercicio, listarAvaliacoes, listarEvitados, listarGrupos, listarRestricoes,
  obterDados, registrarPeso, resolverRestricao, revogarSaude, salvarDados, salvarIncremento, type DadosPessoais,
} from '../../api/perfil';
import type { ExercicioCatalogo, Incremento } from '../../api/tipos';
import { buscarPerfilAcademia } from '../../api/treino';
import { useAuth } from '../../auth/AuthContext';
import { FASES, ROTULO_FASE } from '../../editor/rascunho';
import { formatarKg } from '../../formato';
import { cores, estilos } from '../../tema';
import { Botao } from '../Botao';
import { CampoNumero } from '../comum/CampoNumero';
import { Chip } from '../comum/Chip';
import { SeletorExercicio } from '../mesociclo/SeletorExercicio';
import { usePedido } from './usePedido';

// Seções usadas no onboarding (T02) e no perfil (T12).

const ROTULO_EQUIPAMENTO: Record<string, string> = {
  halter: 'Halteres', polia: 'Polia', maquina: 'Máquina', barra: 'Barra (total)', anilha: 'Anilha livre', outro: 'Outro',
};
const SEXOS = [['feminino', 'Feminino'], ['masculino', 'Masculino'], ['outro', 'Outro']] as const;
const EXPERIENCIAS = [['iniciante', 'Iniciante'], ['intermediario', 'Intermediário'], ['avancado', 'Avançado']] as const;
const DIAS = [1, 2, 3, 4, 5, 6, 7];

export function Secao({ titulo, ajuda, erro, children }: { titulo: string; ajuda?: string; erro?: string | null; children: ReactNode }) {
  return (
    <View style={e.secao}>
      <Text style={e.titulo}>{titulo}</Text>
      {ajuda ? <Text style={estilos.rotulo}>{ajuda}</Text> : null}
      {children}
      {erro ? <Text style={estilos.erro}>{erro}</Text> : null}
    </View>
  );
}

const SEM_DADO = async () => null;

/** RN-003: consentimento específico, separado dos termos, e revogável. */
export function SecaoConsentimento() {
  const { usuario, atualizarUsuario } = useAuth();
  const { erro, ocupado, executar } = usePedido(SEM_DADO);
  const consentiu = usuario?.consentiuSaude === true;
  const alternar = async () => {
    if (await executar(consentiu ? revogarSaude : consentirSaude)) atualizarUsuario({ consentiuSaude: !consentiu });
  };
  return (
    <Secao
      titulo="Dados de saúde"
      ajuda="Peso, restrições e dores são dados de saúde. Com a sua autorização, o app guarda esses dados para mostrar alertas e não subir a carga onde você tem restrição. Você pode retirar a autorização quando quiser."
      erro={erro}
    >
      <Text style={e.texto}>{consentiu ? '✓ Uso autorizado' : 'Uso não autorizado'}</Text>
      <Botao titulo={consentiu ? 'Retirar autorização' : 'Autorizar'} onPress={alternar} carregando={ocupado} />
      {consentiu && <Text style={estilos.rotulo}>Retirar a autorização impede novos registros; os que já existem continuam guardados.</Text>}
    </Secao>
  );
}

/** Data em DD/MM/AAAA na tela e AAAA-MM-DD na API. */
const paraTela = (iso: string | null) => (iso ? iso.split('-').reverse().join('/') : '');
const paraIso = (texto: string) => {
  const m = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(texto.trim());
  return m ? `${m[3]}-${m[2]}-${m[1]}` : null;
};
const comBarras = (texto: string) => {
  const d = texto.replace(/\D/g, '').slice(0, 8);
  return [d.slice(0, 2), d.slice(2, 4), d.slice(4)].filter(Boolean).join('/');
};

/** No onboarding, salvar já avança: assim ninguém passa de passo perdendo o que preencheu. */
type PropsSalvar = { aoSalvar?: () => void };

export function SecaoDadosPessoais({ aoSalvar }: PropsSalvar) {
  const { atualizarUsuario } = useAuth();
  const { valor: d, setValor, erro, ocupado, executar } = usePedido<DadosPessoais>(obterDados);
  const [nascimento, setNascimento] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const mudar = (campos: Partial<DadosPessoais>) => {
    setAviso(null);
    if (d) setValor({ ...d, ...campos });
  };

  const salvar = async () => {
    if (!d) return;
    const texto = nascimento ?? paraTela(d.dataNascimento);
    const dataNascimento = texto ? paraIso(texto) : null;
    if (texto && !dataNascimento) return setAviso('Data de nascimento no formato DD/MM/AAAA.');
    const dados = { ...d, dataNascimento };
    if (await executar(() => salvarDados(dados))) {
      atualizarUsuario({ objetivo: dados.objetivo });
      setAviso('✓ Dados salvos');
      aoSalvar?.();
    }
  };

  const opcoes = <V extends string | number>(lista: readonly (readonly [V, string])[], atual: V | null, aoEscolher: (v: V | null) => void) => (
    <View style={e.linha}>
      {lista.map(([v, rotulo]) => (
        <Chip key={v} rotulo={rotulo} ativo={atual === v} onPress={() => aoEscolher(atual === v ? null : v)} />
      ))}
    </View>
  );

  return (
    <Secao titulo="Sobre você" ajuda="Tudo opcional. Toque de novo para desmarcar." erro={erro}>
      {d && (
        <>
          <Text style={estilos.rotulo}>Objetivo atual</Text>
          {opcoes(FASES.map((f) => [f, ROTULO_FASE[f]] as const), d.objetivo as (typeof FASES)[number] | null, (v) => mudar({ objetivo: v }))}
          <Text style={estilos.rotulo}>Experiência com musculação</Text>
          {opcoes(EXPERIENCIAS, d.experiencia as (typeof EXPERIENCIAS)[number][0] | null, (v) => mudar({ experiencia: v }))}
          <Text style={estilos.rotulo}>Dias de treino por semana</Text>
          {opcoes(DIAS.map((n) => [n, String(n)] as const), d.diasPorSemana, (v) => mudar({ diasPorSemana: v }))}
          <Text style={estilos.rotulo}>Sexo</Text>
          {opcoes(SEXOS, d.sexo as (typeof SEXOS)[number][0] | null, (v) => mudar({ sexo: v }))}
          <View style={e.linha}>
            <View style={{ gap: 4 }}>
              <Text style={e.rotuloCampo}>Nascimento</Text>
              <TextInput
                accessibilityLabel="Data de nascimento"
                style={[e.campo, { width: 130 }]}
                value={nascimento ?? paraTela(d.dataNascimento)}
                onChangeText={(t) => { setAviso(null); setNascimento(comBarras(t)); }}
                placeholder="DD/MM/AAAA"
                placeholderTextColor={cores.textoSuave}
                keyboardType="number-pad"
              />
            </View>
            <CampoNumero rotulo="Altura (cm)" valor={d.alturaCm} aoMudar={(v) => mudar({ alturaCm: v })} largura={100} />
          </View>
          {aviso && <Text style={e.texto}>{aviso}</Text>}
          <Botao titulo={aoSalvar ? 'Salvar e continuar' : 'Salvar dados'} onPress={salvar} carregando={ocupado} />
        </>
      )}
    </Secao>
  );
}

/** RN-010: incremento de carga por equipamento. */
export function SecaoAcademia({ aoSalvar }: PropsSalvar) {
  const { valor: perfil, setValor, erro, ocupado, executar } = usePedido(buscarPerfilAcademia);
  const [salvo, setSalvo] = useState(false);
  const mudar = (tipo: string, campos: Partial<Incremento>) => {
    setSalvo(false);
    if (perfil) setValor({ ...perfil, incrementos: perfil.incrementos.map((i) => (i.tipoEquipamento === tipo ? { ...i, ...campos } : i)) });
  };
  const salvar = async () => {
    const lista = perfil?.incrementos ?? [];
    const ok = await executar(async () => {
      for (const i of lista) await salvarIncremento(i);
    });
    setSalvo(ok);
    if (ok) aoSalvar?.();
  };
  return (
    <Secao titulo="Academia" ajuda="De quanto em quanto a carga sobe em cada equipamento, em kg. O app só sugere pesos que existem." erro={erro}>
      {perfil?.incrementos.map((i) => (
        <View key={i.tipoEquipamento} style={e.item}>
          <Text style={[e.texto, { flex: 1 }]}>{ROTULO_EQUIPAMENTO[i.tipoEquipamento] ?? i.tipoEquipamento}</Text>
          {i.valoresEspecificos?.length ? (
            <Text style={estilos.rotulo}>pesos definidos um a um</Text>
          ) : (
            <CampoNumero rotulo="de … em …" decimal valor={i.incrementoKg || null} aoMudar={(v) => mudar(i.tipoEquipamento, { incrementoKg: v ?? 0 })} />
          )}
        </View>
      ))}
      {salvo && <Text style={e.texto}>✓ Academia salva</Text>}
      {perfil && <Botao titulo={aoSalvar ? 'Salvar e continuar' : 'Salvar academia'} onPress={salvar} carregando={ocupado} />}
    </Secao>
  );
}

const buscarRestricoes = async () => {
  const [restricoes, grupos] = await Promise.all([listarRestricoes(), listarGrupos()]);
  return { restricoes, grupos };
};

/** RN-050/051: a restrição ativa gera alerta (RN-030) e trava a carga do grupo (RN-047). */
export function SecaoRestricoes() {
  const { usuario } = useAuth();
  const { valor, setValor, erro, ocupado, executar } = usePedido(buscarRestricoes);
  const [grupo, setGrupo] = useState<string | null>(null);
  const [descricao, setDescricao] = useState('');
  const [orientacao, setOrientacao] = useState('');
  const ativas = valor?.restricoes.filter((r) => r.status === 'ativa') ?? [];
  const recarregar = async () => setValor(await buscarRestricoes());

  const adicionar = async () => {
    if (!grupo || !descricao.trim()) return;
    const ok = await executar(async () => {
      await criarRestricao({ grupoMuscularId: grupo, descricao: descricao.trim(), orientacao: orientacao.trim() || null });
      await recarregar();
    });
    if (!ok) return;
    setGrupo(null);
    setDescricao('');
    setOrientacao('');
  };

  return (
    <Secao titulo="Restrições e lesões" ajuda="Enquanto estiver ativa, o app avisa nos exercícios do músculo e não sobe a carga deles." erro={erro}>
      {ativas.map((r) => (
        <View key={r.id} style={e.item}>
          <View style={{ flex: 1 }}>
            <Text style={e.texto}>{r.descricao}</Text>
            <Text style={estilos.rotulo}>
              {valor?.grupos.find((g) => g.id === r.grupoMuscularId)?.nome ?? r.regiao}{r.orientacao ? ` · ${r.orientacao}` : ''}
            </Text>
          </View>
          <Chip rotulo="Resolvida" desativado={ocupado} onPress={() => void executar(async () => { await resolverRestricao(r.id); await recarregar(); })} />
        </View>
      ))}
      {valor && ativas.length === 0 && <Text style={estilos.rotulo}>Nenhuma restrição ativa.</Text>}
      {usuario?.consentiuSaude !== true ? (
        <Text style={e.texto}>Para registrar uma restrição, autorize o uso dos dados de saúde.</Text>
      ) : valor && (
        <>
          <Text style={estilos.rotulo}>Nova restrição: músculo afetado</Text>
          <View style={e.linha}>
            {valor.grupos.map((g) => <Chip key={g.id} rotulo={g.nome} ativo={grupo === g.id} onPress={() => setGrupo(grupo === g.id ? null : g.id)} />)}
          </View>
          {grupo && (
            <>
              <TextInput accessibilityLabel="Descrição da restrição" style={estilos.campo} value={descricao} onChangeText={setDescricao} maxLength={200}
                placeholder="O que acontece (ex.: pontada ao descer)" placeholderTextColor={cores.textoSuave} />
              <TextInput accessibilityLabel="Orientação" style={estilos.campo} value={orientacao} onChangeText={setOrientacao} maxLength={200}
                placeholder="Orientação (opcional)" placeholderTextColor={cores.textoSuave} />
              <Botao titulo="Adicionar restrição" onPress={adicionar} carregando={ocupado} />
            </>
          )}
        </>
      )}
    </Secao>
  );
}

const buscarEvitados = async () => {
  const [evitados, catalogo] = await Promise.all([listarEvitados(), buscarExercicios('', true)]);
  const ids = new Set(evitados.map((x) => x.exercicioId));
  return catalogo.filter((x) => ids.has(x.id));
};

/** RN-014 */
export function SecaoEvitados() {
  const { valor, setValor, erro, ocupado, executar } = usePedido(buscarEvitados);
  const [seletor, setSeletor] = useState(false);
  const adicionar = useCallback((x: ExercicioCatalogo) => {
    setSeletor(false);
    void executar(async () => { await evitarExercicio(x.id); setValor(await buscarEvitados()); });
  }, [executar, setValor]);
  return (
    <Secao titulo="Exercícios que você não faz" ajuda="Não aparecem na busca, nas trocas nem no próximo mês gerado." erro={erro}>
      {valor?.map((x) => (
        <View key={x.id} style={e.item}>
          <Text style={[e.texto, { flex: 1 }]}>{x.nome}</Text>
          <Chip rotulo="Voltar a fazer" desativado={ocupado}
            onPress={() => void executar(async () => { await deixarDeEvitar(x.id); setValor(await buscarEvitados()); })} />
        </View>
      ))}
      {valor?.length === 0 && <Text style={estilos.rotulo}>Nenhum.</Text>}
      <Pressable accessibilityRole="button" disabled={ocupado} onPress={() => setSeletor(true)}>
        <Text style={estilos.link}>+ Adicionar exercício</Text>
      </Pressable>
      <SeletorExercicio visivel={seletor} aoEscolher={adicionar} aoFechar={() => setSeletor(false)} />
    </Secao>
  );
}

/** RN-052 (só o peso; medidas e gráficos ficam na Evolução, T10). */
export function SecaoPeso() {
  const { usuario } = useAuth();
  const { valor, setValor, erro, ocupado, executar } = usePedido(listarAvaliacoes);
  const [peso, setPeso] = useState<number | null>(null);
  const ultimo = valor?.find((a) => a.medidas.pesoKg != null);
  const salvar = async () => {
    if (peso == null) return;
    if (await executar(async () => { await registrarPeso(peso); setValor(await listarAvaliacoes()); })) setPeso(null);
  };
  return (
    <Secao titulo="Peso" ajuda="De preferência de manhã, em jejum." erro={erro}>
      {ultimo && <Text style={e.texto}>Último: {formatarKg(ultimo.medidas.pesoKg)} em {paraTela(ultimo.data)}</Text>}
      {usuario?.consentiuSaude !== true ? (
        <Text style={e.texto}>Para registrar o peso, autorize o uso dos dados de saúde.</Text>
      ) : (
        <>
          <CampoNumero rotulo="Peso (kg)" decimal valor={peso} aoMudar={setPeso} largura={100} />
          <Botao titulo="Registrar peso" onPress={salvar} carregando={ocupado} />
        </>
      )}
    </Secao>
  );
}

const e = StyleSheet.create({
  secao: { backgroundColor: cores.superficie, borderRadius: 16, padding: 16, gap: 10 },
  titulo: { color: cores.texto, fontSize: 18, fontWeight: '700' },
  texto: { color: cores.texto, fontSize: 15 },
  linha: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  item: { flexDirection: 'row', alignItems: 'center', gap: 8 },
  rotuloCampo: { color: cores.textoSuave, fontSize: 12 },
  campo: {
    backgroundColor: cores.superficie, borderColor: cores.borda, borderWidth: 1, borderRadius: 10,
    color: cores.texto, fontSize: 16, minHeight: 42, textAlign: 'center', paddingHorizontal: 6,
  },
});
