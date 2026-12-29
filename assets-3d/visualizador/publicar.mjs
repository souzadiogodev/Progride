// Leva as animações aprovadas para o app (app/public/animacoes).
// npm run aprovar -- <codigo ...>|todas   registra a aprovação humana da versão atual (RN-096C)
// npm run publicar                        copia só o que está aprovado e não mudou desde então
import { createHash } from 'node:crypto';
import { mkdir, readFile, readdir, rm, writeFile } from 'node:fs/promises';

const saida = new URL('../saida/', import.meta.url);
const destino = new URL('../../app/public/animacoes/', import.meta.url);
const registro = new URL('../aprovadas.json', import.meta.url);
const resumo = (bytes) => createHash('sha256').update(bytes).digest('hex').slice(0, 12);
const ler = (codigo, arquivo) => readFile(new URL(`${codigo}/${arquivo}`, saida));

/** O mesmo id de CatalogoOficial.IdDe: o Guid do .NET inverte os três primeiros blocos do MD5. */
function idDoExercicio(codigo) {
  const h = createHash('md5').update(`progride:catalogo:ex:${codigo}`).digest();
  const partes = [h.subarray(0, 4).reverse(), h.subarray(4, 6).reverse(), h.subarray(6, 8).reverse(), h.subarray(8, 10), h.subarray(10)];
  return partes.map((p) => p.toString('hex')).join('-');
}

/** Tira a textura de dentro do GLB: ela vai em arquivo próprio, que abre igual na web e no celular. */
function separarTextura(glb) {
  const tamanhoJson = glb.readUInt32LE(12);
  const json = JSON.parse(glb.subarray(20, 20 + tamanhoJson));
  const dados = glb.subarray(28 + tamanhoJson);
  if (json.images?.length !== 1) throw new Error('Esperava uma única textura no GLB.');
  const daImagem = json.images[0].bufferView;
  const { byteOffset = 0, byteLength } = json.bufferViews[daImagem];
  const textura = Buffer.from(dados.subarray(byteOffset, byteOffset + byteLength));

  const pedacos = [];
  let posicao = 0;
  json.bufferViews = json.bufferViews.filter((_, i) => i !== daImagem).map((v) => {
    const pedaco = dados.subarray(v.byteOffset ?? 0, (v.byteOffset ?? 0) + v.byteLength);
    const sobra = Buffer.alloc((4 - (v.byteLength % 4)) % 4);
    pedacos.push(pedaco, sobra);
    const nova = { ...v, byteOffset: posicao };
    posicao += pedaco.length + sobra.length;
    return nova;
  });
  for (const a of json.accessors) if (a.bufferView > daImagem) a.bufferView -= 1;
  for (const m of json.materials) delete m.pbrMetallicRoughness?.baseColorTexture;
  delete json.images; delete json.textures; delete json.samplers;
  json.buffers = [{ byteLength: posicao }];

  let texto = Buffer.from(JSON.stringify(json));
  texto = Buffer.concat([texto, Buffer.alloc((4 - (texto.length % 4)) % 4, ' ')]);
  const bloco = (tipo, conteudo) => {
    const cabecalho = Buffer.alloc(8);
    cabecalho.writeUInt32LE(conteudo.length, 0); cabecalho.writeUInt32LE(tipo, 4);
    return Buffer.concat([cabecalho, conteudo]);
  };
  const corpo = Buffer.concat([bloco(0x4e4f534a, texto), bloco(0x004e4942, Buffer.concat(pedacos))]);
  const inicio = Buffer.alloc(12);
  inicio.write('glTF', 0); inicio.writeUInt32LE(2, 4); inicio.writeUInt32LE(corpo.length + 12, 8);
  return { modelo: Buffer.concat([inicio, corpo]), textura };
}

const aprovadas = JSON.parse(await readFile(registro, 'utf8').catch(() => '{}'));
const comAnimacao = (await readdir(saida, { withFileTypes: true })).filter((p) => p.isDirectory()).map((p) => p.name).sort();

if (process.argv[2] === 'aprovar') {
  const pedidos = process.argv[3] === 'todas' ? comAnimacao : process.argv.slice(3);
  if (pedidos.length === 0) throw new Error('Informe os códigos aprovados ou "todas".');
  for (const codigo of pedidos) {
    if (!comAnimacao.includes(codigo)) throw new Error(`Sem animação: ${codigo}`);
    aprovadas[codigo] = resumo(await ler(codigo, `${codigo}.glb`));
  }
  const ordenadas = Object.fromEntries(Object.entries(aprovadas).sort(([a], [b]) => a.localeCompare(b)));
  await writeFile(registro, `${JSON.stringify(ordenadas, null, 2)}\n`);
  console.log(`${pedidos.length} aprovadas`);
} else {
  await rm(destino, { recursive: true, force: true });
  await mkdir(destino, { recursive: true });
  /** O resumo no nome deixa o arquivo ficar em cache para sempre: versão nova, nome novo. */
  const gravar = async (nome, extensao, bytes) => {
    const arquivo = `${nome}.${resumo(bytes)}.${extensao}`;
    await writeFile(new URL(arquivo, destino), bytes);
    return arquivo;
  };
  const indice = { corpo: null, exercicios: {} };
  for (const codigo of comAnimacao) {
    const glb = await ler(codigo, `${codigo}.glb`);
    if (aprovadas[codigo] !== resumo(glb)) { console.log(`não aprovada, ficou de fora: ${codigo}`); continue; }
    const { modelo, textura } = separarTextura(glb);
    indice.corpo ??= await gravar('corpo', 'png', await ler(codigo, 'corpo.png'));
    indice.exercicios[idDoExercicio(codigo)] = {
      modelo: await gravar(codigo, 'glb', modelo), musculos: await gravar('musculos', 'png', textura),
      video: await gravar(codigo, 'mp4', await ler(codigo, `${codigo}.mp4`)), vista: JSON.parse(await ler(codigo, 'vista.json')),
    };
  }
  await writeFile(new URL('indice.json', destino), JSON.stringify(indice));
  console.log(`${Object.keys(indice.exercicios).length} animações em app/public/animacoes`);
}
