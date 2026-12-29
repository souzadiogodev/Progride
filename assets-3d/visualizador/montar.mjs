// Junta um GLB e o visualizador num único HTML, que abre com dois cliques e sem internet.
// npm run montar -- <exercicio>
import { build } from 'esbuild';
import { readFile, writeFile } from 'node:fs/promises';

const codigo = process.argv[2];
if (!/^[a-z0-9_]+$/.test(codigo ?? '')) throw new Error('Informe o código do exercício.');

const pasta = new URL(`../saida/${codigo}/`, import.meta.url);
const glb = (await readFile(new URL(`${codigo}.glb`, pasta))).toString('base64');
const corpo = (await readFile(new URL('corpo.png', pasta))).toString('base64');
const vista = await readFile(new URL('vista.json', pasta), 'utf8');
const { outputFiles } = await build({
  entryPoints: [new URL('visor.js', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')],
  bundle: true, minify: true, write: false, format: 'iife',
});
const script = outputFiles[0].text.replaceAll('</script', '<\\/script');
const modelo = await readFile(new URL('visor.html', import.meta.url), 'utf8');
const html = modelo.replace('<!--GLB-->', () => glb).replace('<!--CORPO-->', () => corpo).replace('<!--VISTA-->', () => vista)
  .replace('<!--SCRIPT-->', () => `<script>${script}</script>`);
await writeFile(new URL('ver.html', pasta), html);
console.log(`saida/${codigo}/ver.html`);
