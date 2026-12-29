import { bodyBack } from 'react-native-body-highlighter/dist/assets/bodyBack';
import { bodyFront } from 'react-native-body-highlighter/dist/assets/bodyFront';

// Desenho do corpo: react-native-body-highlighter (MIT). Só os traços; as cores e os toques são nossos,
// porque a biblioteca pinta as costas inteiras de uma cor e aqui dorsal e trapézio são grupos separados.

/** Ids fixos do catálogo oficial (CatalogoOficial.IdDe). Um teste da API confere esta lista. */
export const GRUPOS = {
  peitoral: '4129dbc5-dd4b-ddee-0dbf-5689b3ad2947',
  deltoide_anterior: '7ae189f4-ddd4-2e25-cb5f-12a2fb8ad06b',
  deltoide_lateral: '2482ab0d-a706-328c-8651-1acfd11650b4',
  deltoide_posterior: '05a96979-fb89-4bef-527d-9fbf2ac203bf',
  triceps: 'd1f67276-f05b-bf27-89b7-7129770910d5',
  biceps: '06fbd4c8-c758-34d6-af7e-578f2e73d1e8',
  antebraco: '01c044fe-a136-1d4f-6579-7af3dda1535a',
  dorsal: '1ce475b3-73db-993b-d80d-c1d24f65e3b8',
  trapezio_romboides: 'e90bbd5d-9ef0-612f-8c4a-c4828d51550c',
  lombar: 'a77c9e30-bbf8-ae06-3e67-1a392fa83234',
  abdomen: '127c0494-5bf0-dfe1-0244-be6245496570',
  quadriceps: '11ffe838-8302-7ea6-86eb-12f1cc2e4752',
  isquiotibiais: 'aed76864-e2e0-e99a-c3ea-912efc687095',
  gluteos: 'f251b4b2-e54d-c033-6d2e-4476cd8c7b5e',
  panturrilha: 'f27d9d17-2616-9cc6-dd4c-f9501413d262',
} as const;
type Grupo = keyof typeof GRUPOS;

export type Forma = { d: string; grupoId: string | null; /** Só o pedaço entre estes dois x. */ faixa?: [number, number] };

type Peca = (typeof bodyFront)[number];
type Lado = 'left' | 'right' | 'common';

const FRENTE: Partial<Record<string, Grupo>> = {
  chest: 'peitoral', abs: 'abdomen', biceps: 'biceps', triceps: 'triceps', trapezius: 'trapezio_romboides',
  quadriceps: 'quadriceps', calves: 'panturrilha', forearm: 'antebraco',
};
const COSTAS: Partial<Record<string, Grupo>> = {
  trapezius: 'trapezio_romboides', deltoids: 'deltoide_posterior', triceps: 'triceps', 'lower-back': 'lombar',
  forearm: 'antebraco', gluteal: 'gluteos', hamstring: 'isquiotibiais', calves: 'panturrilha',
};
/** As três peças do alto das costas: sobre a escápula, dorsal e redondo (que puxa junto com o dorsal). */
const ALTO_DAS_COSTAS: Grupo[] = ['trapezio_romboides', 'dorsal', 'dorsal'];

/** O ombro de frente é um desenho só: a metade de fora é o deltoide lateral, a de dentro o anterior. */
const CORTE_DO_OMBRO = { left: 232, right: 494 };
const FIM = 1448;

const formas = (pecas: Peca[], montar: (slug: string, lado: Lado, d: string, i: number) => Forma[]) =>
  pecas.flatMap((p) => (['common', 'left', 'right'] as const).flatMap((lado) => (p.path?.[lado] ?? []).flatMap((d, i) => montar(p.slug ?? '', lado, d, i))));

const idDe = (grupo: Grupo | undefined) => (grupo ? GRUPOS[grupo] : null);

export const CORPO_FRENTE = formas(bodyFront, (slug, lado, d) => {
  if (slug !== 'deltoids' || lado === 'common') return [{ d, grupoId: idDe(FRENTE[slug]) }];
  const corte = CORTE_DO_OMBRO[lado];
  const [antes, depois] = lado === 'left' ? [GRUPOS.deltoide_lateral, GRUPOS.deltoide_anterior] : [GRUPOS.deltoide_anterior, GRUPOS.deltoide_lateral];
  return [{ d, grupoId: antes, faixa: [0, corte - 2] }, { d, grupoId: depois, faixa: [corte + 2, FIM] }];
});

export const CORPO_COSTAS = formas(bodyBack, (slug, _, d, i) => [{ d, grupoId: idDe(slug === 'upper-back' ? ALTO_DAS_COSTAS[i] : COSTAS[slug]) }]);
