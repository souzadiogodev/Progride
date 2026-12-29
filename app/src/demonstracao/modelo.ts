import {
  AnimationMixer, Mesh, MeshStandardMaterial, PropertyBinding, SRGBColorSpace, TextureLoader, Vector3,
  type Group, type Object3D, type Texture,
} from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { abrirArquivo, lerBytes } from './arquivos';
import type { Animacao, VistaDoVideo } from './catalogo';
import type { Vista } from './orbita';

export type NomeVista = 'geral' | 'frente' | 'lado' | 'costas' | 'pegada' | 'pes';
export type Modelo = {
  cena: Group;
  animador: AnimationMixer;
  vistas: Record<NomeVista, Vista>;
  posicaoDaMao: (destino: Vector3) => Vector3;
  mostrarMusculos: (ligado: boolean) => void;
  descartar: () => void;
};

const AFASTAR = 1.35; // a lente daqui é mais aberta que a do vídeo

async function carregarTextura(arquivo: string): Promise<Texture> {
  const { uri, liberar } = await abrirArquivo(arquivo);
  try {
    const textura = await new TextureLoader().loadAsync(uri);
    textura.colorSpace = SRGBColorSpace;
    textura.flipY = false; // padrão do glTF
    return textura;
  } finally {
    liberar();
  }
}

function osso(cena: Object3D, nome: string): Object3D {
  const achado = cena.getObjectByName(PropertyBinding.sanitizeNodeName(nome));
  if (!achado) throw new Error(`Osso ausente na animação: ${nome}`);
  return achado;
}

export async function carregarModelo(animacao: Animacao): Promise<Modelo> {
  const [bytes, comMusculos, semMusculos] = await Promise.all([
    lerBytes(animacao.modelo), carregarTextura(animacao.musculos), carregarTextura(animacao.corpo),
  ]);
  const { scene: cena, animations } = await new GLTFLoader().parseAsync(bytes, '');
  const animador = new AnimationMixer(cena);
  for (const a of animations) animador.clipAction(a).play();
  animador.update(0);
  cena.updateMatrixWorld(true);

  const manequim = cena.getObjectByName('Manequim');
  if (!(manequim instanceof Mesh) || !(manequim.material instanceof MeshStandardMaterial)) throw new Error('Animação sem manequim.');
  const pele = manequim.material;
  cena.traverse((o) => { o.frustumCulled = false; }); // o corpo se move, e a caixa medida é a da pose parada

  const mao = osso(cena, 'wrist.L');
  const tronco = osso(cena, 'spine02').getWorldPosition(new Vector3());
  const pes = osso(cena, 'foot.L').getWorldPosition(new Vector3()).setX(0);
  const doVideo = ({ alvo, afastamento }: VistaDoVideo): Vista =>
    ({ alvo: new Vector3(...alvo), afastamento: new Vector3(...afastamento).multiplyScalar(AFASTAR) });

  return {
    cena, animador,
    vistas: {
      geral: doVideo(animacao.vista.geral),
      frente: doVideo(animacao.vista.frente),
      lado: { alvo: tronco, afastamento: new Vector3(-3.6, 0.4, 0) },
      costas: { alvo: tronco, afastamento: new Vector3(0, 1.2, -3.6) },
      pegada: { alvo: mao.getWorldPosition(new Vector3()), afastamento: new Vector3(0.25, 0.25, 0.75) },
      pes: { alvo: pes, afastamento: new Vector3(-0.9, 0.7, 1.4) },
    },
    posicaoDaMao: (destino) => mao.getWorldPosition(destino),
    mostrarMusculos: (ligado) => {
      pele.map = ligado ? comMusculos : semMusculos;
      pele.needsUpdate = true;
    },
    descartar: () => {
      animador.stopAllAction();
      animador.uncacheRoot(cena);
      comMusculos.dispose();
      semMusculos.dispose();
      cena.traverse((o) => {
        if (!(o instanceof Mesh)) return;
        o.geometry.dispose();
        for (const m of [o.material].flat()) m.dispose();
        if ('skeleton' in o) (o.skeleton as { dispose: () => void }).dispose();
      });
    },
  };
}
