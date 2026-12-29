import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';

const AFASTAR = 1.35; // a lente do visualizador é mais aberta que a do vídeo
const VELOCIDADES = [1, 0.5, 0.25];

const tela = new THREE.WebGLRenderer({ antialias: true });
tela.setPixelRatio(Math.min(devicePixelRatio, 2));
tela.shadowMap.enabled = true;
document.body.prepend(tela.domElement);

const cena = new THREE.Scene();
cena.background = new THREE.Color(0x0b0c0f);
cena.add(new THREE.HemisphereLight(0xdfe8ff, 0x202228, 1.1));
for (const [intensidade, posicao] of [[2.4, [-2, 3.5, 2.5]], [1.4, [2.5, 2, 1.5]], [2.2, [1.5, 2.5, -3]]]) {
  const luz = new THREE.DirectionalLight(0xffffff, intensidade);
  luz.position.set(...posicao);
  cena.add(luz);
}
const chao = new THREE.Mesh(new THREE.CircleGeometry(3, 64), new THREE.MeshStandardMaterial({ color: 0x17191e, roughness: 0.9 }));
chao.rotation.x = -Math.PI / 2;
cena.add(chao);

const camera = new THREE.PerspectiveCamera(35, 1, 0.05, 50);
const controle = new OrbitControls(camera, tela.domElement);
controle.enableDamping = true;

async function iniciar() {
const bytes = Uint8Array.from(atob(document.getElementById('glb').textContent.trim()), (c) => c.charCodeAt(0));
const { scene: modelo, animations } = await new Promise((ok, falha) => new GLTFLoader().parse(bytes.buffer, '', ok, falha));
cena.add(modelo);
const animador = new THREE.AnimationMixer(modelo);
animations.forEach((a) => animador.clipAction(a).play());
animador.update(0);
modelo.updateMatrixWorld(true);

const osso = (nome) => modelo.getObjectByName(THREE.PropertyBinding.sanitizeNodeName(nome)).getWorldPosition(new THREE.Vector3());
const tronco = osso('spine02');
const mao = osso('wrist.L');
const pe = osso('foot.L').setX(0);
const doVideo = JSON.parse(document.getElementById('vista').textContent);
const comoNoVideo = ({ alvo, afastamento }) => [new THREE.Vector3(...alvo), afastamento.map((v) => v * AFASTAR)];
const vistas = {
  geral: comoNoVideo(doVideo.geral), frente: comoNoVideo(doVideo.frente), lado: [tronco, [-3.6, 0.4, 0]],
  costas: [tronco, [0, 1.2, -3.6]], pegada: [mao, [0.25, 0.25, 0.75]], pes: [pe, [-0.9, 0.7, 1.4]],
};
let seguindoMao = false;
function ver(nome) {
  seguindoMao = nome === 'pegada';
  if (seguindoMao) mao.copy(osso('wrist.L'));
  const [alvo, afastamento] = vistas[nome];
  controle.target.copy(alvo);
  camera.position.copy(alvo).add(new THREE.Vector3(...afastamento));
}
document.querySelectorAll('[data-vista]').forEach((b) => b.addEventListener('click', () => ver(b.dataset.vista)));

const corpo = modelo.getObjectByName('Manequim').material;
const comMusculos = corpo.map;
const imagem = document.getElementById('corpo');
await imagem.decode();
const semMusculos = new THREE.Texture(imagem);
semMusculos.colorSpace = THREE.SRGBColorSpace;
semMusculos.flipY = false; // padrão do glTF
semMusculos.needsUpdate = true;
document.getElementById('musculos').addEventListener('click', () => {
  corpo.map = corpo.map === comMusculos ? semMusculos : comMusculos;
});
let indice = 0;
document.getElementById('velocidade').addEventListener('click', (e) => {
  indice = (indice + 1) % VELOCIDADES.length;
  e.target.textContent = `Velocidade ${String(VELOCIDADES[indice]).replace('.', ',')}×`;
});
let pausado = false;
document.getElementById('pausa').addEventListener('click', (e) => {
  pausado = !pausado;
  e.target.textContent = pausado ? 'Continuar' : 'Pausar';
});

function ajustar() {
  tela.setSize(innerWidth, innerHeight);
  camera.aspect = innerWidth / innerHeight;
  camera.updateProjectionMatrix();
}
addEventListener('resize', ajustar);
ajustar();
ver('geral');
const relogio = new THREE.Clock();
tela.setAnimationLoop(() => {
  const passo = relogio.getDelta();
  if (!pausado) animador.update(passo * VELOCIDADES[indice]);
  if (seguindoMao) {
    const atual = osso('wrist.L');
    const passoMao = atual.clone().sub(mao);
    controle.target.add(passoMao);
    camera.position.add(passoMao);
    mao.copy(atual);
  }
  controle.update();
  tela.render(cena, camera);
});
}
iniciar();
