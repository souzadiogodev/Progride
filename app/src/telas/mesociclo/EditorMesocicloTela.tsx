import { useCallback, useEffect, useReducer, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { RotasPrivadas } from '../../../App';
import { ErroApi } from '../../api/cliente';
import { ativarMesociclo, criarMesociclo, editarMesociclo, obterMesociclo } from '../../api/mesociclos';
import type { ExercicioCatalogo, ResultadoMesociclo } from '../../api/tipos';
import {
  FASES, paraEdicao, paraNovo, problemas, rascunhoDe, rascunhoVazio, reducer, ROTULO_FASE, SEMANAS_MAX, SEMANAS_MIN,
  type Acao, type Rascunho, type SessaoRascunho,
} from '../../editor/rascunho';
import { useDadosTreino } from '../../execucao/DadosTreinoContext';
import { cores, estilos } from '../../tema';
import { Botao } from '../Botao';
import { CampoNumero } from '../comum/CampoNumero';
import { EditorExercicio } from './EditorExercicio';
import { SeletorExercicio } from './SeletorExercicio';

type Props = NativeStackScreenProps<RotasPrivadas, 'EditorMesociclo'>;

const DIAS = ['Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb', 'Dom'];
const DATA_ISO = /^\d{4}-\d{2}-\d{2}$/;

/** T08 · Editor de mesociclo. Carrega o rascunho e entrega ao formulário. */
export function EditorMesocicloTela({ route, navigation }: Props) {
  const { mesocicloId, copiarDe, numero } = route.params;
  const [inicial, setInicial] = useState<Rascunho | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    let ativo = true;
    (async () => {
      try {
        const base = mesocicloId ?? copiarDe;
        const r = base
          ? rascunhoDe(await obterMesociclo(base), mesocicloId ? undefined : { numero: numero ?? 1 })
          : rascunhoVazio(numero ?? 1);
        if (ativo) setInicial(r);
      } catch {
        if (ativo) setErro('Esta função precisa de internet.');
      }
    })();
    return () => {
      ativo = false;
    };
  }, [copiarDe, mesocicloId, numero]);

  if (erro) return <Mensagem texto={erro} aoVoltar={() => navigation.goBack()} />;
  if (!inicial) return <View style={[estilos.tela, estilos.conteudo]}><ActivityIndicator color={cores.primaria} /></View>;
  return <Formulario inicial={inicial} aoConcluir={(id) => navigation.replace('Mesociclo', { id })} aoCancelar={() => navigation.goBack()} />;
}

function Mensagem({ texto, aoVoltar }: { texto: string; aoVoltar: () => void }) {
  return (
    <View style={[estilos.tela, estilos.conteudo]}>
      <Text style={estilos.subtitulo}>{texto}</Text>
      <Botao titulo="Voltar" onPress={aoVoltar} />
    </View>
  );
}

type PropsFormulario = { inicial: Rascunho; aoConcluir: (id: string) => void; aoCancelar: () => void };

function Formulario({ inicial, aoConcluir, aoCancelar }: PropsFormulario) {
  const insets = useSafeAreaInsets();
  const { recarregar } = useDadosTreino();
  const [r, despachar] = useReducer(reducer, inicial);
  const [semana, setSemana] = useState(Math.min(inicial.travada + 1, inicial.semanasTotal));
  const [seletorPara, setSeletorPara] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [resultado, setResultado] = useState<ResultadoMesociclo | null>(null);
  const novo = r.mesocicloId == null;
  const semanaAtual = Math.min(semana, r.semanasTotal);

  const escolherExercicio = useCallback(
    (ex: ExercicioCatalogo) => {
      if (seletorPara) despachar({ tipo: 'adicionarExercicio', sessao: seletorPara, exercicio: ex });
      setSeletorPara(null);
    },
    [seletorPara],
  );

  const salvar = async () => {
    const lista = problemas(r);
    if (!DATA_ISO.test(r.dataInicio)) lista.push('Data de início no formato AAAA-MM-DD.');
    if (lista.length) return setErro(lista.join('\n'));
    setSalvando(true);
    setErro(null);
    try {
      const res = novo ? await criarMesociclo(paraNovo(r)) : await editarMesociclo(r.mesocicloId!, paraEdicao(r));
      void recarregar(); // RN-039E: nova versão vai para o cache do treino
      setResultado(res);
    } catch (e) {
      setErro(e instanceof ErroApi ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  };

  if (resultado) return <Concluido resultado={resultado} novo={novo} aoConcluir={aoConcluir} />;

  return (
    <View style={[estilos.tela, { paddingTop: insets.top }]}>
      <View style={s.topo}>
        <Text style={s.titulo}>{novo ? 'Novo mesociclo' : `Editar mês ${r.numero}`}</Text>
        <Pressable accessibilityRole="button" onPress={aoCancelar} hitSlop={8}>
          <Text style={estilos.link}>Cancelar</Text>
        </Pressable>
      </View>

      <ScrollView contentContainerStyle={[s.conteudo, { paddingBottom: insets.bottom + 32 }]} keyboardShouldPersistTaps="handled">
        <Secao titulo="Configuração">
          <View style={s.linha}>
            {novo && <CampoNumero rotulo="Número" valor={r.numero} aoMudar={(v) => v && despachar({ tipo: 'cabecalho', campos: { numero: v } })} />}
            <View style={{ gap: 4 }}>
              <Text style={estilos.rotulo}>Início (AAAA-MM-DD)</Text>
              <TextInput
                accessibilityLabel="Data de início"
                style={[s.campo, { width: 130 }, r.travada > 0 && { opacity: 0.5 }]}
                editable={r.travada === 0}
                value={r.dataInicio}
                onChangeText={(t) => despachar({ tipo: 'cabecalho', campos: { dataInicio: t.trim() } })}
              />
            </View>
            <View style={{ gap: 4 }}>
              <Text style={estilos.rotulo}>Semanas</Text>
              <View style={s.linha}>
                <Chip rotulo="−" onPress={() => despachar({ tipo: 'semanasTotal', total: r.semanasTotal - 1 })} desativado={r.semanasTotal <= Math.max(SEMANAS_MIN, r.travada)} />
                <Text style={s.valor}>{r.semanasTotal}</Text>
                <Chip rotulo="+" onPress={() => despachar({ tipo: 'semanasTotal', total: r.semanasTotal + 1 })} desativado={r.semanasTotal >= SEMANAS_MAX} />
              </View>
            </View>
          </View>
          <Text style={estilos.rotulo}>Fase</Text>
          <View style={s.linha}>
            {FASES.map((f) => (
              <Chip key={f} rotulo={ROTULO_FASE[f]} ativo={r.fase === f} onPress={() => despachar({ tipo: 'cabecalho', campos: { fase: f } })} />
            ))}
          </View>
          <TextInput
            accessibilityLabel="Briefing"
            style={[s.campo, s.texto]}
            placeholder="Briefing: como usar este mês, foco, observações"
            placeholderTextColor={cores.textoSuave}
            value={r.briefing}
            onChangeText={(t) => despachar({ tipo: 'cabecalho', campos: { briefing: t } })}
            multiline
          />
        </Secao>

        <Secao titulo="Semana em edição">
          <View style={s.linha}>
            {r.semanas.map((w) => (
              <Chip
                key={w.numero}
                rotulo={`${w.numero}${w.tipo === 'deload' ? ' D' : ''}${w.numero <= r.travada ? ' 🔒' : ''}`}
                ativo={w.numero === semanaAtual}
                onPress={() => setSemana(w.numero)}
              />
            ))}
          </View>
          {semanaAtual > r.travada && (
            <View style={s.linha}>
              <Chip
                rotulo={r.semanas[semanaAtual - 1]?.tipo === 'deload' ? 'Marcar como normal' : 'Marcar como deload'}
                onPress={() => despachar({ tipo: 'alternarDeload', semana: semanaAtual })}
              />
              {semanaAtual < r.semanasTotal && (
                // RN-049A1: cópia como rascunho até o motor de progressão (M2)
                <Chip rotulo={`Preencher semanas seguintes com a ${semanaAtual}`} onPress={() => despachar({ tipo: 'preencherSeguintes', semana: semanaAtual })} />
              )}
            </View>
          )}
          {r.travada > 0 && <Text style={estilos.rotulo}>Semanas com 🔒 já começaram e não mudam (RN-028).</Text>}
        </Secao>

        {r.sessoes.map((sessao, i) => (
          <EditorSessao
            key={sessao.chave}
            sessao={sessao}
            posicao={i}
            total={r.sessoes.length}
            semana={semanaAtual}
            travada={r.travada}
            despachar={despachar}
            aoAdicionarExercicio={setSeletorPara}
          />
        ))}
        <Chip rotulo="+ Sessão" onPress={() => despachar({ tipo: 'adicionarSessao', nome: `Sessão ${r.sessoes.length + 1}` })} />

        {erro && <Text style={estilos.erro}>{erro}</Text>}
        <Botao titulo={novo ? 'Criar mesociclo' : 'Salvar alterações'} onPress={salvar} carregando={salvando} />
      </ScrollView>

      <SeletorExercicio visivel={seletorPara != null} aoEscolher={escolherExercicio} aoFechar={() => setSeletorPara(null)} />
    </View>
  );
}

type PropsSessao = {
  sessao: SessaoRascunho;
  posicao: number;
  total: number;
  semana: number;
  travada: number;
  despachar: (a: Acao) => void;
  aoAdicionarExercicio: (sessao: string) => void;
};

function EditorSessao({ sessao, posicao, total, semana, travada, despachar, aoAdicionarExercicio }: PropsSessao) {
  const chave = sessao.chave;
  // RN-028A: sessão salva com série em semana iniciada não pode ser removida
  const removivel = !sessao.id || !sessao.exercicios.some((e) => e.series.some((x) => x.semana <= travada));
  return (
    <Secao titulo={`Sessão ${posicao + 1}`}>
      <View style={s.linha}>
        <TextInput
          accessibilityLabel="Nome da sessão"
          style={[s.campo, { flex: 1, textAlign: 'left' }]}
          value={sessao.nome}
          maxLength={60}
          onChangeText={(t) => despachar({ tipo: 'sessao', sessao: chave, campos: { nome: t } })}
        />
        {posicao > 0 && <Chip rotulo="↑" onPress={() => despachar({ tipo: 'moverSessao', sessao: chave, direcao: -1 })} />}
        {posicao < total - 1 && <Chip rotulo="↓" onPress={() => despachar({ tipo: 'moverSessao', sessao: chave, direcao: 1 })} />}
        {removivel && <Chip rotulo="✕" onPress={() => despachar({ tipo: 'removerSessao', sessao: chave })} />}
      </View>
      {/* RN-023: dia sugerido; pode treinar em outro dia */}
      <View style={s.linha}>
        {DIAS.map((d, i) => (
          <Chip
            key={d}
            rotulo={d}
            ativo={sessao.diaSemanaSugerido === i + 1}
            onPress={() => despachar({ tipo: 'sessao', sessao: chave, campos: { diaSemanaSugerido: sessao.diaSemanaSugerido === i + 1 ? null : i + 1 } })}
          />
        ))}
      </View>
      {sessao.exercicios.map((e) => (
        <EditorExercicio key={e.chave} sessao={chave} exercicio={e} semana={semana} travada={travada} despachar={despachar} />
      ))}
      <Chip rotulo="+ Exercício" onPress={() => aoAdicionarExercicio(chave)} />
    </Secao>
  );
}

function Concluido({ resultado, novo, aoConcluir }: { resultado: ResultadoMesociclo; novo: boolean; aoConcluir: (id: string) => void }) {
  const [ativando, setAtivando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const { recarregar } = useDadosTreino();
  const { mesociclo, avisos } = resultado;

  // RN-021: ativar encerra o mesociclo ativo anterior
  const ativar = async () => {
    setAtivando(true);
    try {
      await ativarMesociclo(mesociclo.id);
      await recarregar();
      aoConcluir(mesociclo.id);
    } catch (e) {
      setErro(e instanceof ErroApi ? e.message : 'Não foi possível ativar.');
      setAtivando(false);
    }
  };

  return (
    <ScrollView style={estilos.tela} contentContainerStyle={estilos.conteudo}>
      <Text style={estilos.titulo}>{novo ? 'Mesociclo criado' : 'Alterações salvas'}</Text>
      <Text style={estilos.subtitulo}>Mês {mesociclo.numero} · versão {mesociclo.versao}</Text>
      {/* RN-011: cargas inexistentes no equipamento foram arredondadas */}
      {avisos.map((a) => (
        <Text key={a} style={s.aviso}>⚠ {a}</Text>
      ))}
      {erro && <Text style={estilos.erro}>{erro}</Text>}
      {mesociclo.status !== 'ativo' && (
        <Botao titulo="Ativar este mesociclo" onPress={ativar} carregando={ativando} />
      )}
      <Pressable accessibilityRole="button" onPress={() => aoConcluir(mesociclo.id)}>
        <Text style={estilos.link}>Ver mesociclo</Text>
      </Pressable>
    </ScrollView>
  );
}

function Secao({ titulo, children }: { titulo: string; children: React.ReactNode }) {
  return (
    <View style={s.secao}>
      <Text style={s.secaoTitulo}>{titulo}</Text>
      {children}
    </View>
  );
}

function Chip({ rotulo, onPress, ativo, desativado }: { rotulo: string; onPress: () => void; ativo?: boolean; desativado?: boolean }) {
  return (
    <Pressable
      accessibilityRole="button"
      disabled={desativado}
      onPress={onPress}
      style={[s.chip, ativo && s.chipAtivo, desativado && { opacity: 0.4 }]}
    >
      <Text style={[s.chipTexto, ativo && { color: cores.textoPrimaria }]}>{rotulo}</Text>
    </Pressable>
  );
}

const s = StyleSheet.create({
  topo: {
    flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center',
    paddingHorizontal: 16, paddingVertical: 12, borderBottomColor: cores.borda, borderBottomWidth: 1,
  },
  titulo: { color: cores.texto, fontSize: 20, fontWeight: '700' },
  conteudo: { padding: 16, gap: 16 },
  secao: { backgroundColor: cores.superficie, borderRadius: 16, padding: 14, gap: 10 },
  secaoTitulo: { color: cores.textoSuave, fontSize: 13, textTransform: 'uppercase', letterSpacing: 0.5 },
  linha: { flexDirection: 'row', flexWrap: 'wrap', gap: 8, alignItems: 'center' },
  campo: {
    backgroundColor: cores.fundo, borderColor: cores.borda, borderWidth: 1, borderRadius: 10,
    color: cores.texto, fontSize: 15, minHeight: 42, paddingHorizontal: 10, textAlign: 'center',
  },
  texto: { textAlign: 'left', minHeight: 70, paddingVertical: 8, textAlignVertical: 'top' },
  valor: { color: cores.texto, fontSize: 18, fontWeight: '700', minWidth: 24, textAlign: 'center' },
  chip: { borderColor: cores.primaria, borderWidth: 1, borderRadius: 999, paddingHorizontal: 12, paddingVertical: 8 },
  chipAtivo: { backgroundColor: cores.primaria },
  chipTexto: { color: cores.texto, fontSize: 13 },
  aviso: { color: '#FBBF24', fontSize: 14 },
});
