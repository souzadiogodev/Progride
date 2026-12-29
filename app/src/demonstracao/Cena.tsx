import { useEffect, useMemo, useRef, useState } from 'react';
import { ActivityIndicator, PanResponder, StyleSheet, View } from 'react-native';
import { Vector3 } from 'three';
import { cores } from '../tema';
import type { Animacao } from './catalogo';
import { carregarModelo, type Modelo, type NomeVista } from './modelo';
import { Orbita } from './orbita';
import { Canvas, useFrame } from './tela3d';

type Props = {
  animacao: Animacao;
  /** `vez` muda a cada toque: tocar de novo na mesma vista volta a câmera para ela. */
  vista: { nome: NomeVista; vez: number };
  /** 0 = pausado. */
  velocidade: number;
  musculos: boolean;
  aoFalhar: (erro: unknown) => void;
};

const LUZES: [number, [number, number, number]][] = [[2.4, [-2, 3.5, 2.5]], [1.4, [2.5, 2, 1.5]], [2.2, [1.5, 2.5, -3]]];
const PASSO_MAX = 0.1; // volta de segundo plano sem dar um salto
const LARGURA_CHEIA = 0.75; // proporção a partir da qual o corpo cabe sem afastar

/** Demonstração 3D em tempo real (RN-096, ADR-005). Carregada só quando a tela abre: o three.js é pesado. */
export default function Cena({ animacao, vista, velocidade, musculos, aoFalhar }: Props) {
  const [modelo, setModelo] = useState<Modelo | null>(null);
  const [orbita] = useState(() => new Orbita());

  useEffect(() => {
    let ativo = true;
    let carregado: Modelo | null = null;
    carregarModelo(animacao).then(
      (m) => {
        if (!ativo) return m.descartar();
        carregado = m;
        setModelo(m);
      },
      (erro) => { if (ativo) aoFalhar(erro); },
    );
    return () => { ativo = false; carregado?.descartar(); };
  }, [animacao, aoFalhar]);

  useEffect(() => { modelo?.mostrarMusculos(musculos); }, [modelo, musculos]);

  const gestos = useMemo(() => PanResponder.create({
    onStartShouldSetPanResponder: () => true,
    onMoveShouldSetPanResponder: () => true,
    onPanResponderTerminationRequest: () => false,
    onPanResponderGrant: () => orbita.soltar(),
    onPanResponderMove: (ev) => orbita.arrastar(ev),
    onPanResponderRelease: () => orbita.soltar(),
    onPanResponderTerminate: () => orbita.soltar(),
  }), [orbita]);
  // Só na web: a roda do mouse. No celular a propriedade é ignorada.
  const roda = { onWheel: (ev: { deltaY: number }) => orbita.aproximar(Math.exp(ev.deltaY * 0.001)) };

  if (!modelo) return <View style={e.centro}><ActivityIndicator color={cores.primaria} /></View>;

  return (
    <View style={e.cheia}>
      <Canvas flat dpr={[1, 2]} camera={{ fov: 35, near: 0.05, far: 50 }}>
        <color attach="background" args={['#0b0c0f']} />
        <hemisphereLight args={['#dfe8ff', '#202228', 1.1]} />
        {LUZES.map(([intensidade, posicao]) => <directionalLight key={intensidade} intensity={intensidade} position={posicao} />)}
        <mesh rotation-x={-Math.PI / 2}>
          <circleGeometry args={[3, 64]} />
          <meshStandardMaterial color="#17191e" roughness={0.9} />
        </mesh>
        <primitive object={modelo.cena} />
        <Movimento modelo={modelo} orbita={orbita} vista={vista} velocidade={velocidade} />
      </Canvas>
      <View
        accessible
        accessibilityLabel="Demonstração em 3D. Arraste para girar e use dois dedos para aproximar."
        style={[StyleSheet.absoluteFill, SEM_ROLAGEM]}
        {...gestos.panHandlers}
        {...roda}
      />
    </View>
  );
}

function Movimento({ modelo, orbita, vista, velocidade }: { modelo: Modelo; orbita: Orbita } & Pick<Props, 'vista' | 'velocidade'>) {
  const mao = useRef(new Vector3());

  useEffect(() => {
    orbita.olhar(modelo.vistas[vista.nome]);
    if (vista.nome === 'pegada') modelo.posicaoDaMao(orbita.alvo);
  }, [modelo, orbita, vista]);

  useFrame(({ camera, size }, passo) => {
    modelo.animador.update(Math.min(passo, PASSO_MAX) * velocidade);
    if (vista.nome === 'pegada') orbita.alvo.copy(modelo.posicaoDaMao(mao.current)); // acompanha a mão
    orbita.posicao(Math.max(1, LARGURA_CHEIA / (size.width / size.height)), camera.position);
    camera.lookAt(orbita.alvo);
  });
  return null;
}

// A página não pode rolar nem dar zoom enquanto o dedo gira o boneco (web).
const SEM_ROLAGEM = { touchAction: 'none', cursor: 'grab' } as object;

const e = StyleSheet.create({
  cheia: { flex: 1 },
  centro: { flex: 1, alignItems: 'center', justifyContent: 'center' },
});
