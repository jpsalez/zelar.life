// Desenha localmente os scripts do Penpot, sem usar o Penpot. Uso: node ver.mjs <saida> <filtro> scripts...
import { readFileSync, mkdirSync } from 'fs'
import { createRequire } from 'module'
const { chromium } = createRequire(import.meta.url)(process.env.HOME + '/.local/share/mise/installs/playwright/1.66.1/node_modules/playwright')
const [out, filtro, ...scripts] = process.argv.slice(2)
let pagina
class Forma {
  constructor(type) { Object.assign(this, { type, x: 0, y: 0, width: 0, height: 0, children: [], fills: [], strokes: [] }) }
  resize(w, h) { this.width = w; this.height = h }
  appendChild(s) { s.remove(); s.parent = this; this.children.push(s) }
  remove() { const l = this.parent?.children; if (l?.includes(this)) l.splice(l.indexOf(this), 1) }
}
const novo = t => { const s = new Forma(t); pagina.root.appendChild(s); return s }
const paginas = [], cria = name => { const p = { name, root: new Forma('root') }; paginas.push(p); return p }
pagina = cria('Page 1')
const penpot = {
  get root() { return pagina.root }, get currentPage() { return pagina },
  createPage: () => cria('nova'), openPage: async p => { pagina = p },
  createBoard: () => novo('board'), createRectangle: () => novo('rect'),
  createText: s => Object.assign(novo('text'), { characters: s }),
  createShapeFromSvg: svg => { const g = novo('svg'); g.svg = svg; g.width = +svg.match(/width='(\d+)'/)[1]; g.height = +svg.match(/height='(\d+)'/)[1]; return g },
  fonts: { findByName: () => ({ variants: [200,300,400,500,600,700,800].map(w => ({ fontWeight: String(w) })), applyToText: (t, v) => { t.fontWeight = v.fontWeight } }) },
  waitForLayoutUpdate: async () => {},
}
const todas = r => r.children.flatMap(c => [c, ...todas(c)])
const penpotUtils = { getPageByName: n => paginas.find(p => p.name === n) ?? null, findShapes: (f, r) => todas(r).filter(f) }
const storage = {}, Async = (async () => {}).constructor
for (const s of scripts) await new Async('penpot', 'penpotUtils', 'storage', readFileSync(s, 'utf8'))(penpot, penpotUtils, storage)
const cor = f => f?.[0] ? `${f[0].fillColor}${Math.round((f[0].fillOpacity ?? 1) * 255).toString(16).padStart(2, '0')}` : 'transparent'
const html = (s, b) => {
  const base = `position:absolute;box-sizing:border-box;left:${s.x - b.x}px;top:${s.y - b.y}px;width:${s.width}px;height:${s.height}px;`
  if (s.type === 'svg') return `<div style="${base}">${s.svg}</div>`
  if (s.type === 'text') return `<div style="${base}color:${cor(s.fills)};font:${s.fontWeight} ${s.fontSize}px/${s.lineHeight} Manrope;letter-spacing:${s.letterSpacing ?? 0}px;display:flex;align-items:center;justify-content:${{ center: 'center', right: 'flex-end' }[s.align] ?? 'flex-start'};text-align:${s.align}"><span>${s.characters}</span></div>`
  const k = s.strokes[0]
  return `<div style="${base}background:${cor(s.fills)};border-radius:${s.borderRadius ?? 0}px;${k ? `border:${k.strokeWidth}px solid ${k.strokeColor}` : ''}"></div>`
}
mkdirSync(out, { recursive: true })
const nav = await chromium.launch({ executablePath: process.env.NAVEGADOR }), aba = await nav.newPage()
for (const p of paginas) for (const b of p.root.children) {
  if (!`${p.name}/${b.name}`.includes(filtro)) continue
  await aba.setViewportSize({ width: b.width, height: b.height })
  await aba.setContent(`<link href="https://fonts.googleapis.com/css2?family=Manrope:wght@200..800&display=swap" rel="stylesheet"><body style="margin:0;background:${cor(b.fills)}">${b.children.map(s => html(s, b)).join('')}`)
  await aba.evaluate(() => document.fonts.ready)
  const cortes = await aba.evaluate(() => [...document.querySelectorAll('span')].filter(s => s.offsetWidth > s.parentElement.clientWidth + 1 || s.offsetHeight > s.parentElement.clientHeight + 6).map(s => s.textContent))
  const nome = `${p.name}-${b.name}`.replace(/[^\p{L}\d]+/gu, '-')
  await aba.screenshot({ path: `${out}/${nome}.png` }); console.log(nome, cortes.length ? 'TEXTO NÃO CABE: ' + cortes.join(' | ') : 'ok')
}
await nav.close()
