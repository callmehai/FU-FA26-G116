// Chạy thử code.js của plugin trên một Figma giả lập (không cần Figma):
//   node mock.js ../figma-v6/code.js
//   node mock.js ../figma-v6/code.js ../figma-v4/code.js   (thêm lượt nâng cấp từ file Figma ở bản cũ hơn)
// Lần 1 trên trang trống (dựng mọi màn), lần 2 trên chính kết quả đó (giữ mọi màn). Sau mỗi lượt so từng màn
// với LAYOUT: đúng section, đúng thứ tự, đúng tên và đúng chữ bên trong; lệch thì báo và thoát mã 1.
const fs = require('fs'), vm = require('vm')
const [code, ...older] = process.argv.slice(2).map((f) => fs.readFileSync(f, 'utf8'))
let uid = 0
const node = (type) => { const n = { id: String(++uid), type, name: '', children: [], x: 0, y: 0, width: 0, height: 0, parent: null,
  appendChild(c) { if (c.parent) c.parent.children.splice(c.parent.children.indexOf(c), 1); c.parent = this; this.children.push(c) },
  remove() { if (this.parent) this.parent.children.splice(this.parent.children.indexOf(this), 1); this.parent = null },
  resize(w, h) { this.width = w; this.height = h }, resizeWithoutConstraints(w, h) { this.width = w; this.height = h },
  data: {}, getSharedPluginData(ns, k) { return this.data[ns + k] || '' }, setSharedPluginData(ns, k, v) { this.data[ns + k] = v },
  findAll(f) { const o = []; const w = (n) => n.children.forEach((c) => { if (f(c)) o.push(c); w(c) }); w(this); return o },
  findAllWithCriteria({ types }) { return this.findAll((c) => types.includes(c.type)) } }
  // Figma refuses a gradient stop without a numeric position, so the mock has to as well.
  Object.defineProperty(n, 'fills', { set(v) { for (const p of v) for (const s of p.gradientStops || []) if (!Number.isFinite(s.position)) throw new Error('gradient stop có position không phải số') } })
  if (type === 'TEXT') Object.defineProperty(n, 'characters', { get() { return this._c || '' }, set(v) { this._c = v; this.width = v.length * 6; this.height = 16 } })
  return n }
const run = async (page, code) => {
  let msg; const figma = { root: { children: [page], getSharedPluginDataKeys: () => [], setSharedPluginData() {} }, currentPage: page,
    setCurrentPageAsync: async () => {}, loadFontAsync: async () => {}, createFrame: () => node('FRAME'), createText: () => node('TEXT'),
    createVector: () => node('VECTOR'), createSection: () => node('SECTION'), viewport: { scrollAndZoomIntoView() {} }, closePlugin: (m) => { msg = m } }
  vm.runInNewContext(code, { figma, console })
  for (let i = 0; i < 300 && !msg; i++) await new Promise((r) => setTimeout(r, 10))
  return msg }
;(async () => {
  const i = code.indexOf('const LAYOUT='), layout = JSON.parse(code.slice(i + 13, code.indexOf('\n', i)).trim().replace(/;$/, ''))
  const texts = (n) => n.t === 'T' ? (n.split ? n.split.map((g) => g.s) : [n.s]) : (n.ch || []).flatMap(texts)
  const want = layout.map((g) => [g.name, g.screens.map((s) => [s.root.n, texts(s.root).join('|')])])
  const check = (page) => {
    const got = page.children.map((s) => [s.name, s.children.map((f) => [f.name, f.findAll((n) => n.type === 'TEXT').map((t) => t.characters).join('|')])])
    const bad = want.flatMap(([sec, frames]) => { const g = (got.find((x) => x[0] === sec) || [, []])[1]
      return frames.filter((f, k) => !g[k] || g[k][0] !== f[0] || g[k][1] !== f[1]).map((f) => f[0]).concat(g.length > frames.length ? [sec + ': thừa màn'] : []) })
    if (got.length !== want.length) bad.push('số section: ' + got.length + ' thay vì ' + want.length)
    if (bad.length) process.exitCode = 1
    return bad.length ? `  SAI ${bad.length}: ${bad.slice(0, 8).join('; ')}` : '  đúng mọi màn' }
  const blank = () => { const p = node('PAGE'); p.name = 'Wireframe'; return p }
  const page = blank()
  console.log('Trang trống :', await run(page, code), check(page))
  console.log('Chạy lần 2  :', await run(page, code), check(page))
  if (older.length) {
    const p = blank(); for (const c of older) console.log('Bản cũ hơn  :', await run(p, c))
    console.log('Nâng cấp    :', await run(p, code), check(p))
    console.log('Chạy lại    :', await run(p, code), check(p))
  }
})()
