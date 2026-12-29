// Página única com os vídeos de todos os exercícios, para aprovar (RN-096C).
// npm run revisao   → saida/revisao.html
import { access, readFile, writeFile } from 'node:fs/promises';

const catalogo = await readFile(new URL('../../src/Modules/Catalogo/Catalogo.Domain/CatalogoOficial.cs', import.meta.url), 'utf8');
const saida = new URL('../saida/', import.meta.url);
const existe = (caminho) => access(new URL(caminho, saida)).then(() => true, () => false);
const lista = (texto) => [...texto.matchAll(/"(\w+)"/g)].map(([, c]) => nomes.get(c) ?? c).join(', ');

const nomes = new Map([...catalogo.matchAll(/new\("(\w+)", "([^"]+)", Regioes/g)].map(([, codigo, nome]) => [codigo, nome]));
const exercicios = [...catalogo.matchAll(/new\("(\w+)", "([^"]+)", "\w+", "\w+", \w+, \[(.*?)\], \[(.*?)\]/g)];

const cartoes = [];
for (const [, codigo, nome, principais, secundarios] of exercicios) {
  if (!await existe(`${codigo}/${codigo}.mp4`) || !await existe(`${codigo}/ver.html`)) {
    console.log(`sem animação: ${codigo}`);
    continue;
  }
  cartoes.push(`<article data-codigo="${codigo}" data-nome="${nome}">
  <video src="${codigo}/${codigo}.mp4" muted loop playsinline preload="metadata"></video>
  <h2>${nome}</h2>
  <p><b class="principal">${lista(principais)}</b>${secundarios ? ` <span class="secundario">${lista(secundarios)}</span>` : ''}</p>
  <div class="acoes"><button data-voto="ok">Aprovar</button><button data-voto="corrigir">Corrigir</button>
  <a href="${codigo}/ver.html" target="_blank">Girar em 3D</a></div>
  <textarea rows="2" placeholder="O que corrigir?" aria-label="O que corrigir em ${nome}" hidden></textarea>
</article>`);
}
const modelo = await readFile(new URL('revisao.html', import.meta.url), 'utf8');
await writeFile(new URL('revisao.html', saida), modelo.replace('<!--CARTOES-->', () => cartoes.join('\n')));
console.log(`${cartoes.length} exercícios em saida/revisao.html`);
