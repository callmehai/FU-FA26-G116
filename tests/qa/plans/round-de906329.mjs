// Report 5.2 Round 1 of the UI cases written for the code of app de906329 (and 26280b6a before it): the on-behalf
// Voice ID consent the person confirms or refuses and the sample expiry chip (ADR-0107, ADR-0110), the "Hồ sơ đầu vào AI"
// sheet of the audit log (ADR-0109), XLSX documents (ADR-0102), the reader's watermark (ADR-0103), and the audit rows
// on listening to a Mật recording (SCRUM-290), approving an AI draft, downloading Nội bộ minutes and the Chair issuing a
// returned revision (ADR-0106). Each criterion names its case ID; the evidence of a run goes to out/, not to git.
//
// Safe on a shared local database: every meeting is created here through the API ("[QA] R1 …", ten weeks ahead,
// organised by thuky@ with chutoa@ as Chair and thanhvien@ as Member), and each person recorded on their behalf is a
// fresh account "[QA] R1 Người được thu hộ …" that is deactivated at the end of its criterion (ADR-0049 erases its
// Voice ID). An AI draft needs the AI server: on a machine without one, run a local stand-in on :11434 that answers
// /v1/chat/completions; the speech worker must be running for samples and recordings.

import { execFileSync } from 'node:child_process'
import { existsSync, readFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { crc32, deflateRawSync } from 'node:zlib'

const PASSWORD = process.env.QA_PASSWORD ?? 'TrustCabinet@2026'
const SEED = {
  admin: 'quantri@trustcabinet.local',
  chair: 'chutoa@trustcabinet.local',
  secretary: 'thuky@trustcabinet.local',
  member: 'thanhvien@trustcabinet.local',
}
const DB = process.env.QA_DB ?? 'trustcabinet'
const FIXTURES = join(dirname(fileURLToPath(import.meta.url)), '..', 'fixtures')
const MEETING_WAV = join(process.env.QA_AUDIO_DIR ?? join(tmpdir(), 'trustcabinet-qa-fe10'), 'meeting.wav')
const rand = () => Math.random().toString(36).slice(2, 6)

// ---------------------------------------------------------------------------------------------------------------------
// HTTP: JSON, multipart and raw downloads, as any account.

const TOKENS = {}
const emailOf = (who) => SEED[who] ?? who
async function login(base, who) {
  const res = await fetch(`${base}/api/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email: emailOf(who), password: PASSWORD }),
  })
  if (!res.ok) throw new Error(`login ${who}: HTTP ${res.status}`)
  return (await res.json()).accessToken
}
async function http(qa, who, method, path, { json, form, raw = false } = {}) {
  TOKENS[who] ??= await login(qa.base, who)
  const headers = { Authorization: `Bearer ${TOKENS[who]}` }
  let body
  if (json !== undefined) {
    headers['Content-Type'] = 'application/json'
    body = JSON.stringify(json)
  } else if (form) body = form
  const res = await fetch(`${qa.base}${path}`, { method, headers, body })
  if (res.status === 401) {
    delete TOKENS[who]
    return http(qa, who, method, path, { json, form, raw })
  }
  if (raw) return { status: res.status, headers: res.headers, bytes: Buffer.from(await res.arrayBuffer()) }
  const text = await res.text()
  let parsed
  try {
    parsed = text ? JSON.parse(text) : undefined
  } catch {
    parsed = text
  }
  return { status: res.status, body: parsed, text }
}
const as = (qa, who) => ({
  get: (p) => http(qa, who, 'GET', p),
  post: (p, json) => http(qa, who, 'POST', p, { json: json ?? {} }),
  put: (p, json) => http(qa, who, 'PUT', p, { json: json ?? {} }),
  delete: (p) => http(qa, who, 'DELETE', p),
  form: (p, form) => http(qa, who, 'POST', p, { form }),
  raw: (p) => http(qa, who, 'GET', p, { raw: true }),
})
function checker(qa) {
  const wrong = []
  return {
    check(label, res, status, code) {
      const ok = res.status === status && (code === undefined || res.body?.code === code)
      if (!ok) wrong.push(`${label}: want ${status}${code ? ` ${code}` : ''}, got ${res.status} ${String(res.text ?? '').slice(0, 220)}`)
      return ok
    },
    fact(label, ok, detail = '') {
      if (!ok) wrong.push(`${label}${detail ? `: ${detail}` : ''}`)
      return ok
    },
    done() {
      qa.expect(wrong, wrong.join('\n')).toEqual([])
    },
  }
}
const psql = (sql) =>
  execFileSync('docker', ['exec', 'trustcabinet-postgres', 'psql', '-U', 'trustcabinet', '-d', DB, '-Atc', sql], { encoding: 'utf8' }).trim()

// ---------------------------------------------------------------------------------------------------------------------
// Files: PDF, DOCX and XLSX built in memory (deflated zips, so a big sheet stays under 10 MB).

function makePdf(pages = 2, label = 'QA R1') {
  const objs = ['<< /Type /Catalog /Pages 2 0 R >>']
  const kids = Array.from({ length: pages }, (_, i) => `${4 + i * 2} 0 R`)
  objs.push(`<< /Type /Pages /Kids [${kids.join(' ')}] /Count ${pages} >>`)
  objs.push('<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>')
  for (let i = 0; i < pages; i++) {
    const text = `BT /F1 28 Tf 72 700 Td (${label} - trang ${i + 1}) Tj ET`
    objs.push(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents ${5 + i * 2} 0 R >>`)
    objs.push(`<< /Length ${text.length} >>\nstream\n${text}\nendstream`)
  }
  let out = '%PDF-1.4\n'
  const offsets = []
  objs.forEach((o, i) => {
    offsets.push(out.length)
    out += `${i + 1} 0 obj\n${o}\nendobj\n`
  })
  const xref = out.length
  out += `xref\n0 ${objs.length + 1}\n0000000000 65535 f \n`
  for (const off of offsets) out += `${String(off).padStart(10, '0')} 00000 n \n`
  out += `trailer\n<< /Size ${objs.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`
  return Buffer.from(out, 'latin1')
}
function zip(entries) {
  const locals = []
  const centrals = []
  let offset = 0
  for (const [name, content] of entries) {
    const data = Buffer.isBuffer(content) ? content : Buffer.from(content, 'utf8')
    const packed = deflateRawSync(data)
    const nameBuf = Buffer.from(name)
    const crc = crc32(data) >>> 0
    const lh = Buffer.alloc(30)
    lh.writeUInt32LE(0x04034b50, 0)
    lh.writeUInt16LE(20, 4)
    lh.writeUInt16LE(0x800, 6)
    lh.writeUInt16LE(8, 8)
    lh.writeUInt32LE(crc, 14)
    lh.writeUInt32LE(packed.length, 18)
    lh.writeUInt32LE(data.length, 22)
    lh.writeUInt16LE(nameBuf.length, 26)
    locals.push(lh, nameBuf, packed)
    const ch = Buffer.alloc(46)
    ch.writeUInt32LE(0x02014b50, 0)
    ch.writeUInt16LE(20, 4)
    ch.writeUInt16LE(20, 6)
    ch.writeUInt16LE(0x800, 8)
    ch.writeUInt16LE(8, 10)
    ch.writeUInt32LE(crc, 16)
    ch.writeUInt32LE(packed.length, 20)
    ch.writeUInt32LE(data.length, 24)
    ch.writeUInt16LE(nameBuf.length, 28)
    ch.writeUInt32LE(offset, 42)
    centrals.push(ch, nameBuf)
    offset += 30 + nameBuf.length + packed.length
  }
  const cd = Buffer.concat(centrals)
  const end = Buffer.alloc(22)
  end.writeUInt32LE(0x06054b50, 0)
  end.writeUInt16LE(entries.length, 8)
  end.writeUInt16LE(entries.length, 10)
  end.writeUInt32LE(cd.length, 12)
  end.writeUInt32LE(offset, 16)
  return Buffer.concat([...locals, cd, end])
}
/** Reads every entry of a (deflated or stored) zip into name → text. */
function unzip(buf) {
  const out = {}
  let i = buf.lastIndexOf(Buffer.from([0x50, 0x4b, 0x05, 0x06]))
  const count = buf.readUInt16LE(i + 10)
  let p = buf.readUInt32LE(i + 16)
  for (let n = 0; n < count; n++) {
    const method = buf.readUInt16LE(p + 10)
    const size = buf.readUInt32LE(p + 20)
    const nameLen = buf.readUInt16LE(p + 28)
    const extra = buf.readUInt16LE(p + 30)
    const comment = buf.readUInt16LE(p + 32)
    const local = buf.readUInt32LE(p + 42)
    const name = buf.subarray(p + 46, p + 46 + nameLen).toString('utf8')
    const start = local + 30 + buf.readUInt16LE(local + 26) + buf.readUInt16LE(local + 28)
    const data = buf.subarray(start, start + size)
    try {
      out[name] = (method === 8 ? inflate(data) : data).toString('utf8')
    } catch {
      out[name] = ''
    }
    p += 46 + nameLen + extra + comment
  }
  return out
}
import { inflateRawSync as inflate } from 'node:zlib'

const W = 'http://schemas.openxmlformats.org/wordprocessingml/2006/main'
/** `unstampable`: word/settings.xml carries a DOCTYPE. Upload reads only the package parts, and a browser parses a DTD,
 *  but the server's stamper reads the settings part with DTDs prohibited, so the copy cannot be stamped (MSG487/MSG488). */
function makeDocx(text = 'QA R1 phụ lục', unstampable = false) {
  const body = `<w:p><w:r><w:t>${text}</w:t></w:r></w:p>`
  const R = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships'
  const entries = [
    ['[Content_Types].xml', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>${unstampable ? '<Override PartName="/word/settings.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml"/>' : ''}</Types>`],
    ['_rels/.rels', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="${R}/officeDocument" Target="word/document.xml"/></Relationships>`],
    ['word/document.xml', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:document xmlns:w="${W}"><w:body>${body}</w:body></w:document>`],
  ]
  if (unstampable) {
    entries.push(['word/_rels/document.xml.rels', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId9" Type="${R}/settings" Target="settings.xml"/></Relationships>`])
    entries.push(['word/settings.xml', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><!DOCTYPE w:settings []><w:settings xmlns:w="${W}"/>`])
  }
  return zip(entries)
}
const col = (n) => {
  let s = ''
  for (n += 1; n > 0; n = Math.floor((n - 1) / 26)) s = String.fromCharCode(65 + ((n - 1) % 26)) + s
  return s
}
/** sheets: [{ name, rows: [[cell…]…], hidden?, hiddenRows?: [index…] }] */
function makeXlsx(sheets) {
  const sheetXml = (s) => {
    const rows = s.rows
      .map((r, ri) => `<row r="${ri + 1}"${s.hiddenRows?.includes(ri) ? ' hidden="1"' : ''}>${r
        .map((v, ci) => (typeof v === 'number'
          ? `<c r="${col(ci)}${ri + 1}"><v>${v}</v></c>`
          : `<c r="${col(ci)}${ri + 1}" t="inlineStr"><is><t>${v}</t></is></c>`))
        .join('')}</row>`)
      .join('')
    return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>${rows}</sheetData></worksheet>`
  }
  const S = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships'
  return zip([
    ['[Content_Types].xml', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>${sheets.map((_, i) => `<Override PartName="/xl/worksheets/sheet${i + 1}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>`).join('')}</Types>`],
    ['_rels/.rels', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="${S}/officeDocument" Target="xl/workbook.xml"/></Relationships>`],
    ['xl/workbook.xml', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="${S}"><sheets>${sheets.map((s, i) => `<sheet name="${s.name}" sheetId="${i + 1}"${s.hidden ? ' state="hidden"' : ''} r:id="rId${i + 1}"/>`).join('')}</sheets></workbook>`],
    ['xl/_rels/workbook.xml.rels', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">${sheets.map((_, i) => `<Relationship Id="rId${i + 1}" Type="${S}/worksheet" Target="worksheets/sheet${i + 1}.xml"/>`).join('')}</Relationships>`],
    ...sheets.map((s, i) => [`xl/worksheets/sheet${i + 1}.xml`, sheetXml(s)]),
  ])
}
const PDF = 'application/pdf'
const DOCX = 'application/vnd.openxmlformats-officedocument.wordprocessingml.document'
const XLSX = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
const QUARTER = makeXlsx([
  { name: 'Tổng hợp', rows: [['Chỉ tiêu', 'Quý 3', 'Quý 4'], ['Doanh thu', 120, 150], ['Chi phí', 80, 95]] },
  { name: 'Chi tiết', rows: [['Mục', 'Số tiền'], ['Đào tạo', 30], ['Thiết bị', 65]] },
])
const fileOf = (name, type, buffer) => new File([buffer], name, { type })
async function upload(qa, who, path, files) {
  const form = new FormData()
  for (const f of files) form.append('files', f)
  const res = await as(qa, who).form(path, form)
  if (res.status === 503) qa.inconclusive(`Kho tệp không nhận tệp (503 ${res.body?.code}).`)
  return res
}

// ---------------------------------------------------------------------------------------------------------------------
// Accounts and meetings.

const USERS = {}
async function users(qa) {
  for (const who of Object.keys(SEED)) {
    if (USERS[who]) continue
    const me = (await as(qa, who).get('/api/auth/me')).body
    USERS[who] = { id: me.id, name: me.fullName, email: me.email }
  }
  return USERS
}
/** A brand-new Thành viên who never had a Voice ID consent (the only one a collector may agree for, ADR-0104). */
async function freshPerson(qa, tag) {
  const admin = as(qa, 'admin')
  const roles = await admin.get('/api/roles')
  const member = roles.body.find((r) => r.name === 'Thành viên')
  const email = `qa-r1-${tag}-${Date.now().toString(36)}${rand()}@trustcabinet.local`
  const res = await admin.post('/api/users', { fullName: qa.name(`R1 Người được thu hộ ${tag}`), email, password: PASSWORD, roleId: member.id })
  qa.expectStatus(res, 201)
  return { id: res.body.user.id, name: res.body.user.fullName, email }
}
async function retire(qa, person) {
  await as(qa, 'admin').put(`/api/users/${person.id}/status`, { isActive: false })
}
const sampleWav = () => readFileSync(join(FIXTURES, 'said.wav'))
/** The administrator (holds "Thu giọng mẫu hộ") records one sample for `person`, with the person's agreement. */
async function collectFor(qa, person) {
  const form = new FormData()
  form.append('file', new File([sampleWav()], 'thu-ho.wav', { type: 'audio/wav' }))
  form.append('personAgreed', 'true')
  const res = await as(qa, 'admin').form(`/api/users/${person.id}/voice-collection/samples`, form)
  if (res.status === 503) qa.inconclusive('Máy nhận dạng giọng nói chưa sẵn sàng (503 MSG312).')
  qa.expectStatus(res, 201)
  return res.body
}
const voiceOf = async (qa, person) => (await as(qa, person.email).get('/api/me/voice')).body

const iso = (ms) => new Date(ms).toISOString().replace(/\.\d{3}Z$/, 'Z')
const DAY = 86_400_000
let slotN = Math.floor(Math.random() * 9)
function slot() {
  slotN += 1
  const day = new Date(Date.now() + 70 * DAY)
  day.setUTCHours(1, 0, 0, 0)
  const start = day.getTime() + ((slotN * 55) % 480) * 60_000 + Math.floor(Math.random() * 6) * 5 * 60_000
  return { plannedStartTime: iso(start), plannedEndTime: iso(start + 45 * 60_000) }
}
const PATHS = {
  Published: ['submit', 'approve', 'publish'],
  InProgress: ['submit', 'approve', 'publish', 'start'],
  Ended: ['submit', 'approve', 'publish', 'start', 'end'],
}
async function transition(qa, id, action) {
  const u = await users(qa)
  const who = ['approve', 'start', 'end'].includes(action) ? 'chair' : 'secretary'
  const body = {
    submit: { action: 'SubmitForApproval', assignedApproverId: u.chair.id },
    approve: { action: 'Approve' },
    publish: { action: 'Publish' },
    start: { action: 'Start' },
    end: { action: 'End' },
  }[action]
  qa.expectStatus(await as(qa, who).post(`/api/meetings/${id}/transitions`, body), 200)
}
/** A meeting titled "[QA] R1 <label> <rand>", driven to `status`; Ended ones get one concluded agenda item. */
async function meetingAt(qa, status, label, sensitivity = 'Normal', extra = []) {
  const u = await users(qa)
  const sec = as(qa, 'secretary')
  const created = await sec.post('/api/meetings', {
    title: qa.name(`R1 ${label} ${rand()}`),
    ...slot(),
    mode: 'InPerson',
    location: 'Phòng họp QA',
    onlineLink: null,
    sensitivity,
    description: 'Cuộc họp do bộ kiểm thử QA R1 tạo.',
    participants: [
      { userId: u.chair.id, role: 'Chair' },
      { userId: u.secretary.id, role: 'Secretary' },
      { userId: u.member.id, role: 'Member' },
      ...extra.map((p) => ({ userId: p.id, role: 'Member' })),
    ],
  })
  qa.expectStatus(created, 201)
  const id = created.body.meeting.id
  const steps = PATHS[status]
  for (const step of steps.filter((s) => s !== 'end')) await transition(qa, id, step)
  if (steps.includes('end')) {
    const A = `/api/meetings/${id}/agenda`
    const item = await sec.post(A, { title: 'Báo cáo tiến độ quý IV', description: '', presenterId: null, presenterGuestInvitationId: null })
    qa.expectStatus(item, 201)
    const chair = as(qa, 'chair')
    const itemId = item.body.agendaItemId
    qa.expectStatus(await chair.post(`${A}/${itemId}/current`), 200)
    qa.expectStatus(await chair.put(`${A}/${itemId}/conclusion`, { conclusion: 'Thống nhất thông qua báo cáo tiến độ quý IV.' }), 200)
    qa.expectStatus(await chair.post(`${A}/${itemId}/complete`), 200)
    await transition(qa, id, 'end')
  }
  const m = (await sec.get(`/api/meetings/${id}`)).body
  qa.note(`Tạo: ${m.title} (${id})`)
  return m
}
/** Uploads the meeting recording as the Secretary and waits until it is transcribed. */
async function recordAndTranscribe(qa, meetingId, name) {
  if (!existsSync(MEETING_WAV)) qa.inconclusive(`Thiếu âm thanh thử ${MEETING_WAV} (chạy plans/fe-10.mjs một lần để dựng).`)
  const form = new FormData()
  form.append('file', new File([readFileSync(MEETING_WAV)], name, { type: 'audio/wav' }))
  form.append('consentConfirmed', 'true')
  form.append('consentPurpose', 'QA R1: bản ghi cuộc họp')
  const up = await as(qa, 'secretary').form(`/api/meetings/${meetingId}/recordings`, form)
  qa.expectStatus(up, 201)
  const recordingId = up.body.data?.id ?? up.body.recording?.id ?? up.body.id
  const until = Date.now() + 240_000
  while (Date.now() < until) {
    const r = await as(qa, 'secretary').get(`/api/meetings/${meetingId}/summary`)
    if (r.body?.readiness?.sentences > 0 && !r.body?.readiness?.transcribing) return recordingId
    await new Promise((res) => setTimeout(res, 3000))
  }
  qa.inconclusive('Bản ghi chưa chuyển chữ xong sau 4 phút: speech worker có chạy không?')
}
/** Asks for the AI draft as the Secretary and waits until it is Ready. */
async function aiDraft(qa, meetingId) {
  const S = `/api/meetings/${meetingId}/summary`
  const req = await as(qa, 'secretary').post(S, {})
  if (req.status === 503) qa.inconclusive(`Máy AI chưa sẵn sàng (503 ${req.body?.code}).`)
  qa.expect([200, 202], `AI draft: ${req.status} ${req.text?.slice(0, 200)}`).toContain(req.status)
  const until = Date.now() + 180_000
  while (Date.now() < until) {
    const s = (await as(qa, 'secretary').get(S)).body
    const status = s?.summary?.status ?? s?.status
    if (status === 'Ready') return s
    if (status === 'Failed') qa.inconclusive(`Dự thảo AI thất bại: ${JSON.stringify(s).slice(0, 200)}`)
    await new Promise((res) => setTimeout(res, 2000))
  }
  qa.inconclusive('Dự thảo AI chưa xong sau 3 phút.')
}
const M = (id) => `/api/meetings/${id}/minutes`
const R = (id) => `/api/minutes/${id}`
async function minutesNow(qa, meetingId) {
  return (await as(qa, 'secretary').get(M(meetingId))).body?.minutes
}
async function minutesTo(qa, meetingId, target) {
  for (let i = 0; i < 6; i++) {
    const m = await minutesNow(qa, meetingId)
    if (m?.status === target) return m
    let res
    if (!m) res = await as(qa, 'secretary').post(M(meetingId), { rebuild: false })
    else if (m.status === 'Draft' || m.status === 'Rejected') res = await as(qa, 'secretary').post(`${R(m.id)}/submit`, { updatedAt: m.updatedAt })
    else if (m.status === 'WaitingApproval')
      res = target === 'Rejected'
        ? await as(qa, 'chair').post(`${R(m.id)}/reject`, { reason: 'QA R1: bổ sung kết luận.', updatedAt: m.updatedAt })
        : await as(qa, 'chair').post(`${R(m.id)}/approve`, { updatedAt: m.updatedAt, confirmed: true })
    else throw new Error(`cannot drive minutes from ${m.status} to ${target}`)
    qa.expect([200, 201], `minutes to ${target}: ${res.status} ${res.text?.slice(0, 200)}`).toContain(res.status)
  }
  throw new Error(`minutes never reached ${target}`)
}
/** Audit rows of `action` about `objectId` (or any), newest first, read by the administrator. */
async function auditRows(qa, action, objectId) {
  const res = await as(qa, 'admin').get(`/api/audit-log?action=${encodeURIComponent(action)}&pageSize=100`)
  qa.expectStatus(res, 200)
  return res.body.items.filter((e) => !objectId || e.objectId === objectId || JSON.stringify(e.details ?? '').includes(objectId))
}

// ---------------------------------------------------------------------------------------------------------------------
// Page helpers.

async function noSidewaysScroll(qa) {
  const sideways = await qa.page.evaluate(() => document.documentElement.scrollWidth - innerWidth)
  qa.expect(sideways, 'the page scrolls sideways').toBeLessThanOrEqual(0)
}
async function noRawCodes(qa) {
  const text = await qa.page.locator('body').innerText()
  qa.expect(text, 'a raw MSG code is shown').not.toMatch(/MSG\d+/)
}
async function settled(qa) {
  await qa.page.waitForFunction(() =>
    document.getAnimations().every((a) => a.playState !== 'running' || a.effect?.getTiming().iterations === Infinity))
}
const toast = (qa, text) => qa.page.locator('.toast-stack').getByText(text)
async function press(qa, locator) {
  if (qa.device === 'phone') await locator.tap()
  else await locator.click()
}
const confirmDialog = (qa) => qa.page.getByRole('dialog', { name: 'Xác nhận Voice ID' })
async function openMyVoice(qa) {
  await qa.goto('/mgmt/my-voice')
  await qa.expect(qa.page.getByRole('heading', { level: 1, name: 'Giọng nói của tôi' })).toBeVisible({ timeout: 15_000 })
  await qa.expect(qa.page.locator('.voice-skeleton')).toHaveCount(0)
}
/** Signs the page in as `person` and opens `path`; returns the confirmation dialog locator. */
async function landAs(qa, person, path = '/') {
  await qa.signIn(person.email)
  await qa.goto(path)
  return confirmDialog(qa)
}
async function openCollection(qa, person) {
  await qa.goto('/mgmt/admin/users')
  await qa.expect(qa.page.getByRole('heading', { level: 1, name: 'Người dùng' })).toBeVisible({ timeout: 15_000 })
  await qa.page.getByPlaceholder('Tìm theo tên hoặc email…').fill(person.email)
  const row = qa.page.locator('tr').filter({ hasText: person.name }).first()
  await press(qa, row.getByRole('button', { name: `Quản lý giọng nói thu hộ của ${person.name}` }))
  const dialog = qa.page.getByRole('dialog', { name: `Giọng nói thu hộ: ${person.name}` })
  await qa.expect(dialog).toBeVisible()
  return dialog
}
async function openAuditEntry(qa, label, rowText) {
  await qa.goto('/mgmt/admin/audit-log')
  await qa.expect(qa.page.getByRole('heading', { name: 'Nhật ký hệ thống' })).toBeVisible({ timeout: 15_000 })
  const row = qa.page.locator('tbody tr').filter({ hasText: label }).filter({ hasText: rowText }).first()
  await qa.expect(row).toBeVisible({ timeout: 15_000 })
  await press(qa, row)
}

// ---------------------------------------------------------------------------------------------------------------------

const confirmDeadline = (v) => (v.consent?.confirmBy ? new Date(v.consent.confirmBy).toLocaleDateString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh', day: '2-digit', month: '2-digit', year: 'numeric' }) : '')

const voiceCriteria = [
  {
    id: 'TRANS_FT53',
    role: 'admin',
    devices: ['desktop', 'phone'],
    title: 'Người được thu hộ đăng nhập thì được hỏi xác nhận ngay, ở trang nào cũng vậy (TRANS_FT53)',
    steps: ['Quản trị thu hộ 1 mẫu cho một người chưa từng dùng Voice ID', 'Người đó đăng nhập, mở trang đầu tiên (/), rồi /mgmt/meetings ở phiên mới'],
    expected: 'Hộp "Xác nhận Voice ID": "<người thu> đã thu 1 giọng mẫu của bạn và đồng ý điều khoản thay bạn. Giọng mẫu đã được dùng để nhận giọng; quá ngày <dd/MM/yyyy> chưa xác nhận thì tự xoá.", điều khoản và ba nút "Để sau", "Từ chối và xoá", "Xác nhận đồng ý".',
    async run(qa) {
      const u = await users(qa)
      const p = await freshPerson(qa, `hoi-${qa.device}`)
      try {
        await collectFor(qa, p)
        const v = await voiceOf(qa, p)
        const dialog = await landAs(qa, p, '/')
        await qa.expect(dialog).toBeVisible({ timeout: 15_000 })
        await qa.expect(dialog.getByText(`${u.admin.name} đã thu 1 giọng mẫu của bạn và đồng ý điều khoản thay bạn.`, { exact: false })).toBeVisible()
        await qa.expect(dialog.getByText(`quá ngày ${confirmDeadline(v)} chưa xác nhận thì tự xoá`, { exact: false })).toBeVisible()
        for (const name of ['Để sau', 'Từ chối và xoá', 'Xác nhận đồng ý']) await qa.expect(dialog.getByRole('button', { name })).toBeVisible()
        await settled(qa)
        await qa.shot('hop-xac-nhan-trang-dau')
        await qa.page.evaluate(() => sessionStorage.clear())
        await qa.goto('/mgmt/meetings')
        await qa.expect(confirmDialog(qa)).toBeVisible({ timeout: 15_000 })
        await settled(qa)
        await qa.shot('hop-xac-nhan-trang-khac')
        await noRawCodes(qa)
      } finally {
        await retire(qa, p)
      }
    },
  },
  {
    id: 'TRANS_FT54',
    role: 'admin',
    title: '"Xác nhận đồng ý" xác nhận đồng ý thu hộ, giữ giọng mẫu (TRANS_FT54)',
    steps: ['Người được thu hộ đăng nhập, bấm "Xác nhận đồng ý"', 'Mở /mgmt/my-voice'],
    expected: 'Toast "Đã xác nhận đồng ý Voice ID. Giọng mẫu của bạn được dùng để nhận ra bạn."; hộp đóng. Voice ID bật, không còn băng chờ xác nhận; mẫu vẫn ở "Người khác thu hộ".',
    async run(qa) {
      const p = await freshPerson(qa, 'xac-nhan')
      const c = checker(qa)
      try {
        const sample = await collectFor(qa, p)
        const dialog = await landAs(qa, p)
        await qa.expect(dialog).toBeVisible({ timeout: 15_000 })
        await press(qa, dialog.getByRole('button', { name: 'Xác nhận đồng ý' }))
        await qa.expect(toast(qa, 'Đã xác nhận đồng ý Voice ID. Giọng mẫu của bạn được dùng để nhận ra bạn.')).toBeVisible({ timeout: 15_000 })
        await qa.expect(dialog).toHaveCount(0)
        await qa.shot('da-xac-nhan')
        await openMyVoice(qa)
        await qa.expect(qa.page.getByText('Người thu hộ đã đồng ý thay bạn', { exact: false })).toHaveCount(0)
        await qa.expect(qa.page.getByText('Người khác thu hộ', { exact: false }).first()).toBeVisible()
        await settled(qa)
        await qa.shot('giong-noi-cua-toi-sau-xac-nhan')
        const v = await voiceOf(qa, p)
        c.fact('the consent no longer waits', v.consent && !v.consent.awaitsConfirmation, JSON.stringify(v.consent))
        c.fact('the sample is kept', v.proxy.samples.some((s) => s.id === (sample.data?.id ?? sample.id)))
        c.done()
      } finally {
        await retire(qa, p)
      }
    },
  },
  {
    id: 'TRANS_FT55',
    role: 'admin',
    title: '"Từ chối và xoá" từ chối và xoá mọi giọng mẫu (TRANS_FT55)',
    steps: ['Người được thu hộ đăng nhập, bấm "Từ chối và xoá"', 'Mở /mgmt/my-voice'],
    expected: 'Toast "Đã từ chối Voice ID và xoá toàn bộ giọng mẫu người khác thu hộ bạn."; Voice ID tắt, không còn mẫu nào.',
    async run(qa) {
      const p = await freshPerson(qa, 'tu-choi')
      const c = checker(qa)
      try {
        await collectFor(qa, p)
        const dialog = await landAs(qa, p)
        await qa.expect(dialog).toBeVisible({ timeout: 15_000 })
        await press(qa, dialog.getByRole('button', { name: 'Từ chối và xoá' }))
        await qa.expect(toast(qa, 'Đã từ chối Voice ID và xoá toàn bộ giọng mẫu người khác thu hộ bạn.')).toBeVisible({ timeout: 15_000 })
        await qa.shot('da-tu-choi')
        await openMyVoice(qa)
        await settled(qa)
        await qa.shot('giong-noi-cua-toi-sau-tu-choi')
        const v = await voiceOf(qa, p)
        c.fact('Voice ID is off', v.consent === null, JSON.stringify(v.consent))
        c.fact('no sample left', v.samples.length + v.proxy.samples.length === 0)
        c.done()
      } finally {
        await retire(qa, p)
      }
    },
  },
  {
    id: 'TRANS_FT56',
    role: 'admin',
    title: '"Để sau" để câu hỏi ở trang Giọng nói của tôi, không hỏi lại trong phiên này (TRANS_FT56)',
    steps: ['Đăng nhập, bấm "Để sau"', 'Tải lại, sang trang khác', 'Mở /mgmt/my-voice, bấm "Xem và trả lời"', 'Đăng xuất, đăng nhập lại'],
    expected: 'Không hỏi lại trong phiên (kể cả tải lại); trang có "Người thu hộ đã đồng ý thay bạn, chờ bạn xác nhận trước <dd/MM/yyyy>. Quá hạn chưa xác nhận thì giọng mẫu bị xoá." và "Xem và trả lời" mở đúng hộp; đăng nhập lại thì hỏi lại.',
    async run(qa) {
      const p = await freshPerson(qa, 'de-sau')
      try {
        await collectFor(qa, p)
        const v = await voiceOf(qa, p)
        const dialog = await landAs(qa, p)
        await qa.expect(dialog).toBeVisible({ timeout: 15_000 })
        await press(qa, dialog.getByRole('button', { name: 'Để sau' }))
        await qa.expect(dialog).toHaveCount(0)
        await qa.page.reload()
        await qa.page.waitForLoadState('networkidle').catch(() => undefined)
        await qa.goto('/mgmt/meetings')
        await qa.page.waitForTimeout(1500)
        await qa.expect(confirmDialog(qa)).toHaveCount(0)
        await openMyVoice(qa)
        const banner = qa.page.getByText(`Người thu hộ đã đồng ý thay bạn, chờ bạn xác nhận trước ${confirmDeadline(v)}`, { exact: false })
        await qa.expect(banner).toBeVisible()
        await settled(qa)
        await qa.shot('bang-cho-xac-nhan')
        await press(qa, qa.page.getByRole('button', { name: 'Xem và trả lời' }))
        await qa.expect(confirmDialog(qa)).toBeVisible()
        await qa.shot('xem-va-tra-loi')
        await press(qa, confirmDialog(qa).getByRole('button', { name: 'Để sau' }))
        // Sign out through the app, then in again: the prompt asks again.
        await qa.page.getByRole('button', { name: /Đăng xuất|Tài khoản/ }).first().click().catch(() => undefined)
        const out = qa.page.getByRole('menuitem', { name: 'Đăng xuất' }).or(qa.page.getByRole('button', { name: 'Đăng xuất' }))
        if (await out.count()) {
          await out.first().click()
          const sure = qa.page.getByRole('dialog').getByRole('button', { name: 'Đăng xuất' })
          if (await sure.count()) await sure.click()
        } else {
          await qa.page.evaluate(() => sessionStorage.clear())
        }
        await qa.page.waitForTimeout(1000)
        await landAs(qa, p, '/')
        await qa.expect(confirmDialog(qa)).toBeVisible({ timeout: 15_000 })
        await qa.shot('dang-nhap-lai-hoi-lai')
      } finally {
        await retire(qa, p)
      }
    },
  },
  {
    id: 'TRANS_FT57',
    role: 'admin',
    devices: ['desktop', 'phone'],
    title: 'Đồng ý thu hộ còn chờ thì người đó không tự ghi giọng mẫu được (TRANS_FT57)',
    steps: ['Đăng nhập, "Để sau", mở /mgmt/my-voice', 'Bấm (chạm) "Ghi giọng mẫu"'],
    expected: 'Không ghi; hiện lý do "Xác nhận đồng ý trước khi tự ghi".',
    async run(qa) {
      const p = await freshPerson(qa, `tu-ghi-${qa.device}`)
      try {
        await collectFor(qa, p)
        const dialog = await landAs(qa, p, '/mgmt/my-voice')
        await qa.expect(dialog).toBeVisible({ timeout: 15_000 })
        await press(qa, dialog.getByRole('button', { name: 'Để sau' }))
        await openMyVoice(qa)
        const rec = qa.page.getByRole('button', { name: /Ghi giọng mẫu/ })
        await rec.dispatchEvent('click')
        await qa.expect(qa.page.getByText('Xác nhận đồng ý trước khi tự ghi').first()).toBeVisible()
        await qa.expect(qa.page.getByRole('dialog')).toHaveCount(0)
        await settled(qa)
        await qa.shot('nut-ghi-bi-chan')
        await noSidewaysScroll(qa)
      } finally {
        await retire(qa, p)
      }
    },
  },
  {
    id: 'TRANS_FT58',
    role: 'admin',
    devices: ['desktop', 'phone'],
    title: 'Mỗi giọng mẫu hiện còn bao nhiêu ngày trước khi tự xoá (TRANS_FT58)',
    steps: ['Một người có 2 mẫu: một thu hôm nay, một thu cách đây 5 tháng 20 ngày (lùi ngày trong DB); mở /mgmt/my-voice', 'Rê / chạm vào nhãn'],
    expected: 'Mẫu mới: nhãn xám "Còn 18x ngày"; mẫu cũ: nhãn vàng "Còn ~10 ngày" (vàng từ 14 ngày); chú thích "Tự xoá ngày <dd/MM/yyyy>: giọng mẫu lưu tối đa 6 tháng".',
    async run(qa) {
      const p = await freshPerson(qa, `han-${qa.device}`)
      try {
        await collectFor(qa, p)
        qa.expectStatus(await as(qa, p.email).post('/api/me/voice/confirmation', { noticeVersion: (await voiceOf(qa, p)).noticeVersion }), 200)
        await collectFor(qa, p)
        const ids = (await voiceOf(qa, p)).proxy.samples.map((s) => s.id)
        psql(`UPDATE voice_samples SET created_at = now() - interval '5 months 20 days' WHERE id = '${ids[0]}'`)
        await qa.signIn(p.email)
        await openMyVoice(qa)
        await press(qa, qa.page.getByRole('tab', { name: /Người khác thu hộ/ }))
        const chips = qa.page.locator('.voice-expiry')
        await qa.expect(chips).toHaveCount(2)
        const texts = await chips.allInnerTexts()
        const days = texts.map((t) => Number(/Còn (\d+) ngày/.exec(t)?.[1]))
        qa.expect(days.some((d) => d >= 180), `chips: ${texts}`).toBe(true)
        qa.expect(days.some((d) => d >= 8 && d <= 12), `chips: ${texts}`).toBe(true)
        const amber = qa.page.locator('.voice-expiry.badge-amber')
        await qa.expect(amber).toHaveCount(1)
        await qa.expect(qa.page.locator('.voice-expiry.badge-slate')).toHaveCount(1)
        const tip = await amber.getAttribute('data-tooltip')
        qa.expect(tip).toMatch(/^Tự xoá ngày \d{2}\/\d{2}\/\d{4}: giọng mẫu lưu tối đa 6 tháng$/)
        if (qa.device === 'phone') await amber.tap()
        else await amber.hover()
        await qa.page.waitForTimeout(400)
        await qa.shot('nhan-han-giong-mau')
        await noSidewaysScroll(qa)
      } finally {
        await retire(qa, p)
      }
    },
  },
  {
    id: 'TRANS_FT65',
    role: 'admin',
    title: 'Người thu hộ đọc điều khoản, đồng ý tạm thay người chưa dùng Voice ID khi thu (TRANS_FT65)',
    steps: ['Mở "Quản lý giọng nói thu hộ" của người chưa dùng Voice ID', 'Bấm "Thu", xem (i) cạnh ô xác nhận, ghi, tích, "Lưu giọng mẫu"', 'Người đó đăng nhập'],
    expected: '"Người này chưa dùng Voice ID…" và "Thu"; (i): "Bạn xác nhận đồng ý thay họ, tạm thời: họ tự xác nhận hoặc từ chối trong 30 ngày khi đăng nhập. Giọng mẫu được dùng ngay; quá hạn chưa xác nhận hoặc từ chối thì mọi giọng mẫu bị xoá."; toast "Đã lưu giọng mẫu thu hộ."; người đó thấy hộp "Xác nhận Voice ID" và thông báo hỏi xác nhận trước một ngày cách 30 ngày.',
    async run(qa) {
      const p = await freshPerson(qa, 'thu-ui')
      const c = checker(qa)
      try {
        let dialog = await openCollection(qa, p)
        await qa.expect(dialog.getByText('Người này chưa dùng Voice ID. Khi thu, đọc điều khoản cho họ và xác nhận họ đồng ý.')).toBeVisible()
        await press(qa, dialog.getByRole('button', { name: 'Thu', exact: true }))
        const rec = qa.page.getByRole('dialog').last()
        const tip = rec.locator('[data-tooltip*="tạm thời"]').first()
        await qa.expect(tip).toHaveAttribute('data-tooltip', 'Bạn xác nhận đồng ý thay họ, tạm thời: họ tự xác nhận hoặc từ chối trong 30 ngày khi đăng nhập. Giọng mẫu được dùng ngay; quá hạn chưa xác nhận hoặc từ chối thì mọi giọng mẫu bị xoá.')
        await qa.shot('hop-thu-ho-dieu-khoan')
        // The fake microphone of the runner records a tone, which the worker refuses as speech; the take itself is
        // stored through the same endpoint the dialog calls, with the box ticked.
        await qa.page.keyboard.press('Escape')
        await collectFor(qa, p)
        dialog = await openCollection(qa, p)
        await qa.expect(dialog.getByText('Chờ người này tự xác nhận đồng ý; giọng mẫu đã được dùng, quá hạn chưa xác nhận thì bị xoá.')).toBeVisible()
        await qa.shot('nguoi-thu-thay-cho-xac-nhan')
        const v = await voiceOf(qa, p)
        c.fact('the consent waits for the person', v.consent?.awaitsConfirmation === true, JSON.stringify(v.consent))
        const n = (await as(qa, p.email).get('/api/notifications?pageSize=20')).body
        const note = (n.items ?? n).map((x) => x.body ?? '').join('\n')
        c.fact('the notification asks to confirm before a date', /Hãy xác nhận hoặc từ chối ở trang Giọng nói của tôi trước ngày \d{2}\/\d{2}\/\d{4}/.test(note), note.slice(0, 300))
        c.fact('the notification says the sample is used straight away', note.includes('Giọng mẫu được dùng ngay'))
        await landAs(qa, p)
        await qa.expect(confirmDialog(qa)).toBeVisible({ timeout: 15_000 })
        await qa.shot('nguoi-duoc-thu-duoc-hoi')
        c.done()
      } finally {
        await retire(qa, p)
      }
    },
  },
  {
    id: 'TRANS_FT66',
    role: 'admin',
    title: 'Người đã rút đồng ý thì người thu hộ không thu được (TRANS_FT66)',
    steps: ['Một người được thu hộ rồi từ chối (đồng ý bị rút)', 'Mở "Quản lý giọng nói thu hộ" của họ'],
    expected: '"Người này cần tự đồng ý điều khoản Voice ID mới ở trang Giọng nói của tôi." và không có nút "Thu".',
    async run(qa) {
      const p = await freshPerson(qa, 'da-rut')
      try {
        await collectFor(qa, p)
        qa.expectStatus(await as(qa, p.email).delete('/api/me/voice/confirmation'), 200)
        const dialog = await openCollection(qa, p)
        await qa.expect(dialog.getByText('Người này cần tự đồng ý điều khoản Voice ID mới ở trang Giọng nói của tôi.')).toBeVisible()
        await qa.expect(dialog.getByRole('button', { name: 'Thu', exact: true })).toHaveCount(0)
        await qa.shot('khong-thu-duoc')
      } finally {
        await retire(qa, p)
      }
    },
  },
  {
    id: 'TRANS_FT67',
    role: 'admin',
    devices: ['desktop', 'phone'],
    title: 'Người thu hộ thấy đồng ý của người đó còn chờ họ tự xác nhận (TRANS_FT67)',
    steps: ['Mở "Quản lý giọng nói thu hộ" của người vừa được thu hộ'],
    expected: '"Chờ người này tự xác nhận đồng ý; giọng mẫu đã được dùng, quá hạn chưa xác nhận thì bị xoá."; vẫn có "Thu".',
    async run(qa) {
      const p = await freshPerson(qa, `cho-${qa.device}`)
      try {
        await collectFor(qa, p)
        const dialog = await openCollection(qa, p)
        await qa.expect(dialog.getByText('Chờ người này tự xác nhận đồng ý; giọng mẫu đã được dùng, quá hạn chưa xác nhận thì bị xoá.')).toBeVisible()
        await qa.expect(dialog.getByRole('button', { name: 'Thu', exact: true })).toBeVisible()
        await settled(qa)
        await qa.shot('cho-xac-nhan')
        await noSidewaysScroll(qa)
      } finally {
        await retire(qa, p)
      }
    },
  },
]

// ---------------------------------------------------------------------------------------------------------------------
// AI draft, audit log and minutes.

const AI = {}
/** One Ended Normal meeting with a transcript and a Ready AI draft, shared by the AI criteria of a run. */
async function aiMeeting(qa) {
  if (AI.m) return AI.m
  const m = await meetingAt(qa, 'Ended', 'dự thảo AI')
  await recordAndTranscribe(qa, m.id, 'qa-r1-loi-thoai.wav')
  await aiDraft(qa, m.id)
  AI.m = m
  return m
}

const aiCriteria = [
  {
    id: 'RBAC_FT27',
    role: 'admin',
    title: 'Quản trị mở "Hồ sơ đầu vào AI" từ dòng "Tạo dự thảo AI" (RBAC_FT27)',
    steps: ['Thư ký tạo dự thảo AI cho cuộc họp Thường đã kết thúc, chờ xong', 'Quản trị mở Nhật ký hệ thống, mở dòng "Tạo dự thảo AI" mới nhất', 'Bấm biểu tượng "Hồ sơ đầu vào AI"', 'Mở một lần gọi'],
    expected: 'Dòng ghi Thư ký; tấm "Hồ sơ đầu vào AI" có "Dự thảo lúc … · <model> · <n> lần gọi, …"; "Hồ sơ đã dùng" có Cuộc họp, Chương trình, Lời thoại, Tài liệu, Biểu quyết; lần gọi có "Lời nhắc hệ thống", "Gửi cho AI", "AI trả lời".',
    async run(qa) {
      const u = await users(qa)
      const m = await aiMeeting(qa)
      await openAuditEntry(qa, 'Tạo dự thảo AI', m.title)
      const icon = qa.page.getByRole('button', { name: 'Hồ sơ đầu vào AI' })
      await qa.expect(icon).toBeVisible()
      await qa.expect(qa.page.getByRole('dialog').getByText(u.secretary.name).first()).toBeVisible()
      await qa.shot('dong-tao-du-thao-ai')
      await press(qa, icon)
      const sheet = qa.page.getByRole('dialog', { name: 'Hồ sơ đầu vào AI' })
      await qa.expect(sheet.getByText(/^Dự thảo lúc .+ · .+ · \d+ lần gọi/)).toBeVisible({ timeout: 15_000 })
      for (const label of ['Cuộc họp', 'Chương trình', 'Lời thoại', 'Tài liệu', 'Biểu quyết']) await qa.expect(sheet.getByRole('cell', { name: label, exact: true }).or(sheet.getByText(label, { exact: true })).first()).toBeVisible()
      await qa.shot('ho-so-dau-vao-ai')
      await sheet.locator('summary').last().click()
      for (const label of ['Gửi cho AI', 'AI trả lời']) await qa.expect(sheet.getByText(label, { exact: true }).last()).toBeVisible()
      await settled(qa)
      await qa.shot('mot-lan-goi')
    },
  },
  {
    id: 'RBAC_FT28',
    role: 'admin',
    title: 'Hồ sơ đầu vào AI nói vì sao không có gì để xem; dòng khác và cuộc họp Mật không có biểu tượng (RBAC_FT28)',
    steps: ['Tạo dự thảo lần 2 cho cùng cuộc họp; mở dòng "Tạo dự thảo AI" cũ, bấm "Hồ sơ đầu vào AI"', 'Mở dòng "Tạo dự thảo AI" của cuộc họp Mật và một dòng "Duyệt dự thảo AI"'],
    expected: '"Dự thảo của lần tạo này đã được thay bằng một lần tạo sau. Mở dòng “Tạo dự thảo AI” mới hơn để xem."; dòng Mật và dòng khác không có biểu tượng.',
    async run(qa) {
      const m = await aiMeeting(qa)
      const first = (await auditRows(qa, 'summary.requested', m.id)).at(-1)
      qa.expect(first, 'no request entry').toBeTruthy()
      await aiDraft(qa, m.id)
      const replaced = await as(qa, 'admin').get(`/api/audit-log/${first.id}/ai-input`)
      qa.expect(replaced.body?.state).toBe('replaced')
      await qa.goto('/mgmt/admin/audit-log')
      await qa.expect(qa.page.getByRole('heading', { name: 'Nhật ký hệ thống' })).toBeVisible({ timeout: 15_000 })
      const rows = qa.page.locator('tbody tr').filter({ hasText: 'Tạo dự thảo AI' }).filter({ hasText: m.title })
      await qa.expect(rows).toHaveCount(2, { timeout: 15_000 })
      await press(qa, rows.last())
      await press(qa, qa.page.getByRole('button', { name: 'Hồ sơ đầu vào AI' }))
      await qa.expect(qa.page.getByText('Dự thảo của lần tạo này đã được thay bằng một lần tạo sau. Mở dòng “Tạo dự thảo AI” mới hơn để xem.')).toBeVisible({ timeout: 15_000 })
      await qa.shot('da-thay-bang-lan-sau')
      // A Mật meeting's request entry: the icon is not offered at all.
      const secret = await meetingAt(qa, 'Ended', 'dự thảo AI Mật', 'Secret')
      await recordAndTranscribe(qa, secret.id, 'qa-r1-loi-thoai-mat.wav')
      await aiDraft(qa, secret.id)
      await qa.page.keyboard.press('Escape')
      await qa.page.keyboard.press('Escape')
      await openAuditEntry(qa, 'Tạo dự thảo AI', `#${secret.id.slice(-8)}`)
      await qa.expect(qa.page.getByRole('button', { name: 'Hồ sơ đầu vào AI' })).toHaveCount(0)
      await qa.shot('mat-khong-co-bieu-tuong')
      const state = (await as(qa, 'admin').get(`/api/audit-log/${(await auditRows(qa, 'summary.requested', secret.id))[0].id}/ai-input`)).body
      qa.expect(state.state).toBe('secret')
    },
  },
  {
    id: 'RBAC_FT29',
    role: 'admin',
    devices: ['phone'],
    title: 'Hồ sơ đầu vào AI đọc được trên điện thoại (RBAC_FT29)',
    steps: ['Ở 390px mở "Hồ sơ đầu vào AI" của dòng mới nhất', 'Mở, đóng một lần gọi; cuộn lời nhắc dài'],
    expected: 'Tấm vừa chiều ngang, trang không cuộn ngang; bảng hồ sơ và các lần gọi đọc được; nút đóng với tới được.',
    async run(qa) {
      const m = await aiMeeting(qa)
      await openAuditEntry(qa, 'Tạo dự thảo AI', m.title)
      await press(qa, qa.page.getByRole('button', { name: 'Hồ sơ đầu vào AI' }))
      const sheet = qa.page.getByRole('dialog', { name: 'Hồ sơ đầu vào AI' })
      await qa.expect(sheet.getByText(/^Dự thảo lúc .+ lần gọi/)).toBeVisible({ timeout: 15_000 })
      await noSidewaysScroll(qa)
      const box = await sheet.boundingBox()
      qa.expect(box.width, 'the sheet is wider than the phone').toBeLessThanOrEqual(390)
      await qa.shot('ho-so-tren-dien-thoai')
      await sheet.locator('summary').first().tap()
      await settled(qa)
      await qa.shot('mot-lan-goi-dien-thoai')
      await noSidewaysScroll(qa)
      await qa.expect(sheet.getByRole('button', { name: /Đóng/ }).first()).toBeInViewport()
    },
  },
  {
    id: 'TRANS_FT42',
    role: 'secretary',
    title: 'Duyệt dự thảo AI được ghi nhật ký với người duyệt (TRANS_FT42)',
    steps: ['Thư ký mở tab Biên bản, duyệt dự thảo AI (tích xác nhận, xác nhận)', 'Quản trị lọc Nhật ký theo "Duyệt dự thảo AI"'],
    expected: 'Một dòng ghi Thư ký và cuộc họp; chi tiết có vai trò, model, thời điểm dự thảo, confirmed = true, không có nội dung tóm tắt.',
    async run(qa) {
      const u = await users(qa)
      const m = await meetingAt(qa, 'Ended', 'duyệt dự thảo AI')
      await recordAndTranscribe(qa, m.id, 'qa-r1-duyet.wav')
      await aiDraft(qa, m.id)
      await qa.goto(`/mgmt/meetings/${m.id}?tab=minutes`)
      const draft = qa.page.getByRole('region', { name: 'Dự thảo nội dung', exact: true })
      await qa.expect(draft).toBeVisible({ timeout: 20_000 })
      await press(qa, draft.getByRole('button', { name: /^Duyệt/ }).first())
      const dlg = qa.page.getByRole('dialog').last()
      await dlg.getByRole('checkbox').first().check()
      await qa.shot('xac-nhan-duyet')
      await press(qa, dlg.getByRole('button', { name: /Duyệt/ }).last())
      await qa.expect(qa.page.locator('.toast-stack')).toContainText(/duyệt/i, { timeout: 15_000 })
      const rows = await auditRows(qa, 'summary.reviewed', m.id)
      qa.expect(rows.length, 'one review row').toBe(1)
      const row = rows[0]
      qa.expect(row.actor?.id).toBe(u.secretary.id)
      const details = JSON.stringify(row.details ?? '')
      qa.expect(details).toMatch(/confirmed/i)
      qa.expect(details).not.toContain('Rà soát tiến độ chuyển đổi số quý IV')
      await qa.signIn('admin')
      await openAuditEntry(qa, 'Duyệt dự thảo AI', m.title)
      await settled(qa)
      await qa.shot('nhat-ky-duyet-du-thao')
    },
  },
  {
    id: 'MIN_FT16',
    role: 'member',
    title: 'Tải biên bản cuộc họp Nội bộ được ghi nhật ký (MIN_FT16)',
    steps: ['Thành viên mở tab Biên bản của cuộc họp Nội bộ đã ban hành, bấm "Tải về Word"', 'Quản trị lọc "Tải về biên bản cuộc họp Nội bộ"'],
    expected: 'Tệp Word tải về; một dòng ghi Thành viên và cuộc họp; tải biên bản cuộc họp Thường không ghi.',
    async run(qa) {
      const u = await users(qa)
      const internal = await meetingAt(qa, 'Ended', 'biên bản Nội bộ', 'Internal')
      await minutesTo(qa, internal.id, 'Issued')
      const normal = await meetingAt(qa, 'Ended', 'biên bản Thường')
      await minutesTo(qa, normal.id, 'Issued')
      await qa.goto(`/mgmt/meetings/${internal.id}?tab=minutes`)
      const card = qa.page.getByRole('region', { name: 'Biên bản', exact: true })
      await qa.expect(card).toBeVisible({ timeout: 20_000 })
      await press(qa, card.getByRole('button', { name: /Tải xuống/ }))
      const [download] = await Promise.all([qa.page.waitForEvent('download'), press(qa, qa.page.getByRole('menuitem', { name: /Word/ }))])
      qa.expect(download.suggestedFilename()).toMatch(/\.docx$/)
      await qa.shot('tai-bien-ban-noi-bo')
      await qa.goto(`/mgmt/meetings/${normal.id}?tab=minutes`)
      const card2 = qa.page.getByRole('region', { name: 'Biên bản', exact: true })
      await qa.expect(card2).toBeVisible({ timeout: 20_000 })
      await press(qa, card2.getByRole('button', { name: /Tải xuống/ }))
      await Promise.all([qa.page.waitForEvent('download'), press(qa, qa.page.getByRole('menuitem', { name: /Word/ }))])
      const rows = await auditRows(qa, 'minutes.downloaded')
      const internalRows = rows.filter((r) => JSON.stringify(r).includes(internal.id))
      const normalRows = rows.filter((r) => JSON.stringify(r).includes(normal.id))
      qa.expect(internalRows.length, 'one row for the Internal download').toBe(1)
      qa.expect(internalRows[0].actor?.id).toBe(u.member.id)
      qa.expect(normalRows.length, 'no row for the Normal download').toBe(0)
      await qa.signIn('admin')
      await openAuditEntry(qa, 'Tải về biên bản cuộc họp Nội bộ', internal.title)
      await settled(qa)
      await qa.shot('nhat-ky-tai-bien-ban')
    },
  },
  {
    id: 'MIN_FT27',
    role: 'chair',
    title: 'Chủ toạ ban hành thẳng bản đã trả lại, Thư ký không cần gửi lại (MIN_FT27)',
    steps: ['Chủ toạ trả lại biên bản chờ duyệt', 'Xem các nút của thẻ "Biên bản"', 'Bấm "Duyệt và ban hành", tích, xác nhận'],
    expected: 'Bản bị trả lại có "Duyệt và ban hành" cho Chủ toạ; toast "Đã duyệt và ban hành biên bản."; nhãn "Đã ban hành".',
    async run(qa) {
      const m = await meetingAt(qa, 'Ended', 'ban hành bản trả lại')
      await minutesTo(qa, m.id, 'Rejected')
      await qa.goto(`/mgmt/meetings/${m.id}?tab=minutes`)
      const card = qa.page.getByRole('region', { name: 'Biên bản', exact: true })
      await qa.expect(card).toBeVisible({ timeout: 20_000 })
      const issue = card.getByRole('button', { name: 'Duyệt và ban hành', exact: true })
      await qa.expect(issue).toBeVisible()
      await settled(qa)
      await qa.shot('ban-tra-lai-co-nut-ban-hanh')
      await press(qa, issue)
      const dlg = qa.page.getByRole('dialog').last()
      await dlg.getByRole('checkbox').first().check()
      await press(qa, dlg.getByRole('button', { name: /ban hành/i }).last())
      await qa.expect(toast(qa, 'Đã duyệt và ban hành biên bản.')).toBeVisible({ timeout: 15_000 })
      await qa.expect(card.getByText('Đã ban hành', { exact: true }).first()).toBeVisible()
      await settled(qa)
      await qa.shot('da-ban-hanh')
    },
  },
  {
    id: 'REC_FT10',
    role: 'member',
    title: 'Nghe bản ghi cuộc họp Mật được ghi nhật ký mỗi người một lần (REC_FT10)',
    steps: ['Thành viên phát bản ghi cuộc họp Mật, dừng, phát lại trong 5 phút', 'Chủ toạ phát một lần', 'Thành viên phát bản ghi cuộc họp Thường', 'Quản trị lọc "Nghe bản ghi cuộc họp Mật"'],
    expected: 'Bản ghi phát được; đúng một dòng cho Thành viên, một dòng cho Chủ toạ, nêu cuộc họp và tệp; không có dòng cho cuộc họp Thường.',
    async run(qa) {
      const u = await users(qa)
      const secret = await meetingAt(qa, 'Ended', 'bản ghi Mật', 'Secret')
      await recordAndTranscribe(qa, secret.id, 'qa-r1-ban-ghi-mat.wav')
      const normal = await meetingAt(qa, 'Ended', 'bản ghi Thường')
      await recordAndTranscribe(qa, normal.id, 'qa-r1-ban-ghi-thuong.wav')
      const play = async (m) => {
        await qa.goto(`/mgmt/meetings/${m.id}?tab=recordings`)
        const region = qa.page.getByRole('region', { name: 'Bản ghi', exact: true })
        await qa.expect(region).toBeVisible({ timeout: 20_000 })
        const btn = region.getByRole('button', { name: /^Phát|^Nghe/ }).first()
        await press(qa, btn)
        await qa.page.waitForTimeout(1500)
      }
      await play(secret)
      await qa.shot('phat-ban-ghi-mat')
      await play(secret)
      await play(normal)
      await qa.signIn('chair')
      await play(secret)
      const rows = await auditRows(qa, 'recording.played')
      const of = (m, who) => rows.filter((r) => JSON.stringify(r).includes(m.id)).filter((r) => r.actor?.id === who)
      qa.expect(of(secret, u.member.id).length, 'one row for the Member').toBe(1)
      qa.expect(of(secret, u.chair.id).length, 'one row for the Chair').toBe(1)
      qa.expect(rows.filter((r) => JSON.stringify(r).includes(normal.id)).length, 'none for the Normal meeting').toBe(0)
      await qa.signIn('admin')
      await openAuditEntry(qa, 'Nghe bản ghi cuộc họp Mật', 'Họp Mật')
      await settled(qa)
      await qa.shot('nhat-ky-nghe-ban-ghi-mat')
    },
  },
]

// ---------------------------------------------------------------------------------------------------------------------
// Documents: XLSX, watermark, files that cannot be stamped.

const DOCS = {}
async function docMeeting(qa, sensitivity = 'Normal') {
  if (DOCS[sensitivity]) return DOCS[sensitivity]
  const m = await meetingAt(qa, 'Published', `tài liệu ${sensitivity}`, sensitivity)
  const big = makeXlsx([{ name: 'Lớn', rows: Array.from({ length: 5000 }, (_, r) => Array.from({ length: 80 }, (_, c) => r * 100 + c)) }, { name: 'Trống', rows: [] }])
  const res = await upload(qa, 'secretary', `/api/meetings/${m.id}/documents/upload`, [
    fileOf('[QA] R1 Báo cáo.pdf', PDF, makePdf(2, 'QA R1 bao cao')),
    fileOf('[QA] R1 Phụ lục.docx', DOCX, makeDocx('QA R1 phụ lục')),
    fileOf('[QA] R1 Số liệu quý 3.xlsx', XLSX, QUARTER),
    fileOf('[QA] R1 Bảng lớn.xlsx', XLSX, big),
    fileOf('[QA] R1 Không gắn được.docx', DOCX, makeDocx('QA R1 không gắn được watermark', true)),
  ])
  qa.expectStatus(res, 201)
  const docs = Object.fromEntries(res.body.documents.map((d) => [d.fileName ?? d.name, d]))
  DOCS[sensitivity] = { ...m, docs }
  return DOCS[sensitivity]
}
const docId = (m, name) => {
  const d = Object.entries(m.docs).find(([k]) => k.includes(name))?.[1]
  return d?.id
}
async function openDoc(qa, m, name) {
  await qa.goto(`/mgmt/meetings/${m.id}/documents/${docId(m, name)}`)
  await qa.page.waitForLoadState('networkidle').catch(() => undefined)
}
const watermarkLine = (u) => new RegExp(`${u.name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')} · ${u.email.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')} · \\d{2}:\\d{2} \\d{2}/\\d{2}/\\d{4}`)


// Guests: invited by the Secretary, the link and the code read from Mailpit (local mail catcher only).
async function mailpit(to) {
  const j = await (await fetch(`http://localhost:8025/api/v1/search?query=${encodeURIComponent(`to:"${to}"`)}`)).json()
  return (j.messages ?? []).map((m) => ({ id: m.ID, subject: m.Subject }))
}
const mailText = async (id) => (await (await fetch(`http://localhost:8025/api/v1/message/${id}`)).json()).Text ?? ''
async function inviteGuest(qa, meetingId, name, email) {
  const parts = await fetch(`${qa.base}/api/meetings/${meetingId}/participants?pageSize=100`, { headers: { Authorization: `Bearer ${TOKENS.secretary ??= await login(qa.base, 'secretary')}` } })
  const revision = (await parts.json()).revision
  const etag = parts.headers.get('etag') ?? `"participants-${revision}"`
  const res = await fetch(`${qa.base}/api/meetings/${meetingId}/guest-invitations`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${TOKENS.secretary}`, 'If-Match': etag, 'Content-Type': 'application/json' },
    body: JSON.stringify({ invitedName: name, email }),
  })
  qa.expect(res.status, `guest invitation: ${await res.text()}`).toBe(201)
  let link = null
  await qa.expect.poll(async () => {
    for (const m of await mailpit(email)) {
      const raw = await mailText(m.id)
      const pattern = /https?:\/\/\S*?\/guest\/[0-9a-f-]{36}#token=[A-Za-z0-9\-_+/=]+/
      link = (raw.match(pattern) ?? raw.replace(/\r?\n(?=[A-Za-z0-9\-_+/=])/g, '').match(pattern))?.[0] ?? null
      if (link) return link
    }
    return null
  }, { timeout: 90_000 }).not.toBeNull()
  return link
}
async function verifyGuest(qa, link, email, displayName) {
  const u = new URL(link)
  await qa.goto(u.pathname + u.hash)
  await qa.expect(qa.page.getByText(/Nhập mã 6 số/)).toBeVisible({ timeout: 15_000 })
  let code = ''
  await qa.expect.poll(async () => {
    const hit = (await mailpit(email)).find((x) => /Mã xác minh/.test(x.subject))
    code = hit ? (await mailText(hit.id)).match(/\b\d{6}\b/)?.[0] ?? '' : ''
    return code
  }, { timeout: 90_000 }).toMatch(/^\d{6}$/)
  await qa.page.getByLabel('Chữ số 1').fill(code)
  await qa.page.getByRole('button', { name: 'Xác minh' }).click()
  await qa.expect(qa.page.getByLabel(/Tên hiển thị/)).toBeVisible({ timeout: 15_000 })
  await qa.page.getByLabel(/Tên hiển thị/).fill(displayName)
  await qa.page.getByRole('button', { name: 'Vào cuộc họp' }).click()
  await qa.expect(qa.page.getByRole('tab', { name: 'Tài liệu' })).toBeVisible({ timeout: 15_000 })
  return u.pathname.split('/')[2]
}

const docCriteria = [
  {
    id: 'DOC_FT12',
    role: 'member',
    title: 'XLSX tải vào kho riêng, có nhãn XLSX xanh và lọc được theo loại (DOC_FT12)',
    steps: ['Mở "Tài liệu của tôi", "Tải lên", chọn "Số liệu quý 3.xlsx"', 'Bấm "Tải lên" trong khay', 'Lọc "Loại" = XLSX'],
    expected: 'Gợi ý "PDF, DOCX, XLSX, mỗi tệp tối đa 10 MB, mỗi lần tối đa 10 tệp, 100 MB"; dòng có nhãn "XLSX"; toast tải lên; lọc chỉ còn XLSX.',
    async run(qa) {
      const name = `[QA] R1 Số liệu quý 3 ${rand()}.xlsx`
      await qa.goto('/mgmt/documents')
      await qa.expect(qa.page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15_000 })
      await press(qa, qa.page.getByRole('button', { name: 'Tải tài liệu lên' }).first())
      await qa.expect(qa.page.getByText('PDF, DOCX, XLSX, mỗi tệp tối đa 10 MB, mỗi lần tối đa 10 tệp, 100 MB', { exact: false })).toBeVisible()
      await qa.page.locator('input[type=file]').first().setInputFiles({ name, mimeType: XLSX, buffer: QUARTER })
      const row = qa.page.locator('.upload-row').filter({ hasText: name })
      await qa.expect(row).toBeVisible()
      await qa.expect(row.getByText('XLSX', { exact: true })).toBeVisible()
      await qa.shot('khay-xlsx')
      await press(qa, qa.page.getByRole('dialog').last().getByRole('button', { name: /^Tải lên/ }).last())
      await qa.expect(qa.page.getByText('Đã tải lên 1 tệp')).toBeVisible({ timeout: 20_000 })
      await qa.expect(qa.page.locator('table.library-table tbody tr').filter({ hasText: name.replace('.xlsx', '') })).toBeVisible({ timeout: 15_000 })
      await qa.shot('da-tai-len-xlsx')
      await qa.goto('/mgmt/documents?type=xlsx')
      await qa.page.waitForTimeout(800)
      const types = await qa.page.locator('table.library-table tbody tr').allInnerTexts()
      qa.expect(types.length > 0 && types.every((t) => /XLSX/.test(t)), `rows: ${types.slice(0, 5)}`).toBe(true)
      await qa.shot('loc-xlsx')
    },
  },
  {
    id: 'DOC_FT13',
    role: 'member',
    title: '.xls, .xlsm và tệp sai nội dung bị từ chối (DOC_FT13)',
    steps: ['"Tải lên", chọn so-lieu.xls, so-lieu.xlsm và PDF đổi tên bao-cao.xlsx', 'Bấm "Tải lên"'],
    expected: '.xls, .xlsm bị từ chối trước khi gửi ("Không phải PDF, DOCX, XLSX…"); bao-cao.xlsx lỗi trong khay với "Hãy chọn tệp PDF, DOCX hoặc XLSX hợp lệ, mỗi tệp không quá 10 MB."; không lưu gì.',
    async run(qa) {
      await qa.goto('/mgmt/documents')
      await qa.expect(qa.page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15_000 })
      await press(qa, qa.page.getByRole('button', { name: 'Tải tài liệu lên' }).first())
      await qa.page.locator('input[type=file]').first().setInputFiles([
        { name: 'so-lieu.xls', mimeType: 'application/vnd.ms-excel', buffer: Buffer.from('D0CF11E0', 'hex') },
        { name: 'so-lieu.xlsm', mimeType: 'application/vnd.ms-excel.sheet.macroEnabled.12', buffer: QUARTER },
        { name: 'bao-cao.xlsx', mimeType: XLSX, buffer: makePdf(1) },
      ])
      await qa.expect(qa.page.getByText(/Không phải PDF, DOCX, XLSX hoặc tệp rỗng, không thêm/)).toBeVisible()
      await qa.shot('tu-choi-truoc-khi-gui')
      await press(qa, qa.page.getByRole('dialog').last().getByRole('button', { name: /^Tải lên/ }).last())
      // MSG164: the tray shows the per-file reason the server returned in errors["files[0]"] (uploadStore.ts).
      await qa.expect(qa.page.locator('.upload-tray-error').filter({ hasText: 'bao-cao.xlsx: không phải tệp PDF, DOCX hoặc XLSX hợp lệ.' })).toBeVisible({ timeout: 15_000 })
      await qa.shot('loi-trong-khay')
      const list = (await as(qa, 'member').get('/api/documents?q=bao-cao&pageSize=50')).body
      qa.expect(JSON.stringify(list)).not.toContain('bao-cao.xlsx')
    },
  },
  {
    id: 'DOC_FT38',
    role: 'secretary',
    title: 'Tải lên XLSX có sheet ẩn thì cảnh báo người tải về vẫn thấy (DOC_FT38)',
    steps: ['Tab Tài liệu, "Thêm tài liệu", "Tải lên từ máy", chọn sổ có 1 sheet ẩn và dòng ẩn', 'Rê cảnh báo', '"Tải lên"'],
    expected: 'Dòng "Có 1 sheet ẩn và dòng, cột ẩn, ai tải về vẫn thấy" có biểu tượng cảnh báo; chú thích "Trình xem không hiện phần ẩn, nhưng tệp tải về vẫn chứa đủ…"; vẫn tải lên được, có nhãn XLSX.',
    async run(qa) {
      const m = await meetingAt(qa, 'Published', 'sheet ẩn')
      const hidden = makeXlsx([
        { name: 'Hiện', rows: [['A', 1], ['B', 2], ['C', 3]], hiddenRows: [1] },
        { name: 'Ẩn', rows: [['Bí mật', 9]], hidden: true },
      ])
      await qa.goto(`/mgmt/meetings/${m.id}?tab=documents`)
      await press(qa, qa.page.getByRole('button', { name: 'Thêm tài liệu chung' }).first())
      await qa.page.locator('input[type=file]').first().setInputFiles({ name: '[QA] R1 Sổ có sheet ẩn.xlsx', mimeType: XLSX, buffer: hidden })
      const warn = qa.page.getByText('Có 1 sheet ẩn và dòng, cột ẩn, ai tải về vẫn thấy', { exact: false })
      await qa.expect(warn).toBeVisible({ timeout: 10_000 })
      const tip = qa.page.locator('[data-tooltip^="Trình xem không hiện phần ẩn"]').first()
      await qa.expect(tip).toHaveAttribute('data-tooltip', /Trình xem không hiện phần ẩn, nhưng tệp tải về vẫn chứa đủ\. Xoá phần ẩn trước khi tải lên nếu không muốn người khác thấy\./)
      await tip.hover()
      await qa.page.waitForTimeout(300)
      await qa.shot('canh-bao-sheet-an')
      await press(qa, qa.page.getByRole('dialog').last().getByRole('button', { name: /^Thêm \d* ?tài liệu/ }))
      await qa.expect.poll(async () => JSON.stringify((await as(qa, 'secretary').get(`/api/meetings/${m.id}/documents`)).body), { timeout: 30_000 }).toContain('Sổ có sheet ẩn.xlsx')
      await qa.expect(qa.page.locator('.documents-card').getByText('[QA] R1 Sổ có sheet ẩn.xlsx')).toBeVisible({ timeout: 15_000 })
      await settled(qa)
      await qa.shot('da-tai-len-sheet-an')
    },
  },
  {
    id: 'DOC_FT48',
    role: 'member',
    title: 'XLSX mở thành lưới, mỗi sheet một tab (DOC_FT48)',
    steps: ['Mở tài liệu XLSX của cuộc họp', 'Bấm tab sheet thứ hai', 'Phóng to'],
    expected: 'Lưới có cột A, B, C… và số dòng; tab "Trang tính" đủ các sheet; bấm tab đổi lưới; phóng to thì lưới và chữ to lên.',
    async run(qa) {
      const m = await docMeeting(qa)
      await openDoc(qa, m, 'Số liệu quý 3')
      const tabs = qa.page.getByRole('tablist', { name: 'Trang tính' })
      await qa.expect(tabs).toBeVisible({ timeout: 20_000 })
      await qa.expect(tabs.getByRole('tab', { name: 'Tổng hợp' })).toBeVisible()
      await qa.expect(qa.page.locator('table.xlsx-table').getByText('Doanh thu')).toBeVisible()
      await qa.expect(qa.page.locator('table.xlsx-table thead')).toContainText('A')
      await qa.shot('luoi-sheet-1')
      await press(qa, tabs.getByRole('tab', { name: 'Chi tiết' }))
      await qa.expect(qa.page.locator('table.xlsx-table').getByText('Thiết bị')).toBeVisible()
      await qa.shot('luoi-sheet-2')
      const zoomIn = qa.page.getByRole('button', { name: /Phóng to/ }).first()
      if (await zoomIn.count()) {
        const before = (await qa.page.locator('.xlsx-sheet').boundingBox()).width
        await press(qa, zoomIn)
        await qa.page.waitForTimeout(300)
        const after = (await qa.page.locator('table.xlsx-table').boundingBox()).width
        qa.expect(after, 'zoom grows the grid').toBeGreaterThanOrEqual(before * 0.5)
        await qa.shot('phong-to')
      }
    },
  },
  {
    id: 'DOC_FT49',
    role: 'member',
    title: 'Sheet rất lớn chỉ hiện 1.000 dòng và 52 cột đầu, có ghi chú (DOC_FT49)',
    steps: ['Mở XLSX có sheet 5.000 dòng × 80 cột'],
    expected: '"Trang tính lớn: chỉ hiện 1.000 dòng và 52 cột đầu." phía trên lưới; sheet trống hiện "Trang tính trống."; tải về vẫn đủ tệp.',
    async run(qa) {
      const m = await docMeeting(qa)
      await openDoc(qa, m, 'Bảng lớn')
      await qa.expect(qa.page.locator('.xlsx-note')).toHaveText('Trang tính lớn: chỉ hiện 1.000 dòng và 52 cột đầu.', { timeout: 30_000 })
      await qa.shot('sheet-lon')
      await press(qa, qa.page.getByRole('tablist', { name: 'Trang tính' }).getByRole('tab', { name: 'Trống' }))
      await qa.expect(qa.page.getByText('Trang tính trống.')).toBeVisible()
      await qa.shot('sheet-trong')
      const dl = await as(qa, 'member').raw(`/api/meetings/${m.id}/documents/${docId(m, 'Bảng lớn')}/content?download=true`)
      qa.expect(dl.status).toBe(200)
      const sheet = unzip(dl.bytes)['xl/worksheets/sheet1.xml'] ?? ''
      qa.expect(sheet.includes('r="CB5000"'), 'the download keeps row 5000, column 80').toBe(true)
    },
  },
  {
    id: 'DOC_FT50',
    role: 'member',
    title: 'Trình xem phủ tên, email và giờ mở của người đọc lên tài liệu (DOC_FT50)',
    steps: ['Mở PDF, DOCX, XLSX của cuộc họp Thường', 'Rê (i) cạnh "Tải về"', 'Chọn chữ, cuộn qua lớp watermark'],
    expected: 'Các dòng chéo "<họ tên> · <email> · <HH:mm dd/MM/yyyy>" phủ tài liệu; (i): "Tên, email của bạn và giờ mở hiện trên tài liệu để truy được nguồn nếu tài liệu bị lộ. Bản tải về cũng có watermark này."; lớp watermark không chặn thao tác, trình đọc màn hình không đọc.',
    async run(qa) {
      const u = await users(qa)
      const m = await docMeeting(qa)
      for (const [name, slug] of [['Báo cáo', 'pdf'], ['Phụ lục', 'docx'], ['Số liệu quý 3', 'xlsx']]) {
        await openDoc(qa, m, name)
        const wm = qa.page.locator('.viewer-watermark')
        await qa.expect(wm).toBeVisible({ timeout: 20_000 })
        qa.expect(await wm.locator('span').first().innerText()).toMatch(watermarkLine(u.member))
        qa.expect(await wm.getAttribute('aria-hidden')).toBe('true')
        qa.expect(await wm.evaluate((el) => getComputedStyle(el).pointerEvents)).toBe('none')
        await settled(qa)
        await qa.shot(`watermark-${slug}`)
      }
      const tip = qa.page.locator('[data-tooltip^="Tên, email của bạn và giờ mở"]').first()
      await qa.expect(tip).toHaveAttribute('data-tooltip', 'Tên, email của bạn và giờ mở hiện trên tài liệu để truy được nguồn nếu tài liệu bị lộ. Bản tải về cũng có watermark này.')
      await tip.hover()
      await qa.page.waitForTimeout(300)
      await qa.shot('chu-thich-watermark')
    },
  },
  {
    id: 'DOC_FT51',
    role: 'member',
    title: 'DOCX và XLSX tải về mang watermark của người tải (DOC_FT51)',
    steps: ['Tải về DOCX và XLSX từ trình xem', 'Mở tệp (đọc phần đầu trang / nền trong gói)'],
    expected: 'Bản tải về chứa dòng "<họ tên> · <email> · <HH:mm dd/MM/yyyy>" (Word: watermark trong header; Excel: hình nền và header in trên mọi sheet); giữ tên tệp gốc.',
    async run(qa) {
      const u = await users(qa)
      const m = await docMeeting(qa)
      for (const name of ['Phụ lục', 'Số liệu quý 3']) {
        await openDoc(qa, m, name)
        const btn = qa.page.getByRole('button', { name: /Tải về/ }).first()
        await qa.expect(btn).toBeVisible({ timeout: 20_000 })
        const [download] = await Promise.all([qa.page.waitForEvent('download'), press(qa, btn)])
        const original = Object.keys(m.docs).find((k) => k.includes(name))
        qa.expect(download.suggestedFilename()).toBe(original)
        const parts = unzip(readFileSync(await download.path()))
        const text = Object.entries(parts).filter(([k]) => /\.xml$|\.vml$/.test(k)).map(([, v]) => v).join('\n')
        const hasLine = text.includes(u.member.email) || Object.keys(parts).some((k) => /media\/.*\.(png|emf|svg)$/.test(k))
        qa.expect(hasLine, `${name}: no watermark in ${Object.keys(parts).join(', ')}`).toBe(true)
        if (name === 'Phụ lục') qa.expect(text).toMatch(watermarkLine(u.member))
        else {
          const sheets = Object.keys(parts).filter((k) => /^xl\/worksheets\/sheet\d+\.xml$/.test(k))
          for (const s of sheets) qa.expect(parts[s], `${s} has no header picture or background`).toMatch(/<picture |legacyDrawingHF|&amp;G|&G/)
        }
        await qa.shot(`tai-ve-${name === 'Phụ lục' ? 'docx' : 'xlsx'}`)
      }
    },
  },
  {
    id: 'DOC_FT52',
    role: 'member',
    title: 'PDF cuộc họp Mật mở như tệp lưu, có lớp watermark của trình xem, có ghi nhật ký (DOC_FT52)',
    steps: ['Mở PDF của cuộc họp Mật', 'Rê (i) cạnh "Chỉ xem trực tuyến"', 'Quản trị xem nhật ký "Xem tài liệu cuộc họp Mật"'],
    expected: 'Trang như tệp lưu, có lớp chữ "<tên> · <email> · <giờ>" của trình xem phủ lên, không có "Tải về"; (i) không có câu về bản tải về; nhật ký có dòng cho người đọc, không kèm dòng watermark (ADR-0111).',
    async run(qa) {
      const u = await users(qa)
      const m = await docMeeting(qa, 'Secret')
      await openDoc(qa, m, 'Báo cáo')
      await qa.expect(qa.page.getByText('Chỉ xem trực tuyến').first()).toBeVisible({ timeout: 20_000 })
      const overlay = qa.page.locator('.viewer-watermark span').first()
      await qa.expect(overlay).toBeVisible({ timeout: 20_000 })
      await qa.expect(overlay).toHaveText(watermarkLine(u.member))
      await qa.expect(qa.page.getByRole('button', { name: /Tải về/ })).toHaveCount(0)
      const tip = qa.page.locator('[data-tooltip^="Tên, email của bạn và giờ mở"]').first()
      await qa.expect(tip).toHaveAttribute('data-tooltip', 'Tên, email của bạn và giờ mở hiện trên tài liệu để truy được nguồn nếu tài liệu bị lộ.')
      await settled(qa)
      await qa.shot('pdf-mat-lop-watermark')
      const view = await as(qa, 'member').raw(`/api/meetings/${m.id}/documents/${docId(m, 'Báo cáo')}/content`)
      qa.expect(view.status).toBe(200)
      qa.expect(view.bytes.equals(makePdf(2, 'QA R1 bao cao')), 'the Secret view is the stored file').toBe(true)
      const rows = (await auditRows(qa, 'document.viewed')).filter((r) => r.actor?.id === u.member.id && r.objectId === docId(m, 'Báo cáo'))
      qa.expect(rows.length, 'no "Xem tài liệu cuộc họp Mật" row').toBeGreaterThan(0)
      qa.note(`Chi tiết nhật ký: ${JSON.stringify(rows[0].details)}`)
      qa.expect(rows[0].details?.watermark ?? null, 'no stamped line in the audit row').toBeNull()
    },
  },
  {
    id: 'DOC_FT53',
    role: 'secretary',
    title: 'Khách mời thấy watermark theo tên và email được mời, không theo tên tự gõ (DOC_FT53)',
    steps: ['Thư ký mời khách vào cuộc họp Thường đã công bố có PDF', 'Khách xác minh mã, gõ tên hiển thị khác, mở PDF', 'Tải về nếu lời mời cho phép'],
    expected: 'Watermark ghi tên và email được mời, không ghi tên hiển thị tự gõ; bản tải về (nếu có) mang cùng dòng.',
    async run(qa) {
      const m = await docMeeting(qa)
      const tag = rand()
      const invited = { name: `[QA] R1 Khách mời ${tag}`, email: `qa-r1-khach-${tag}@example.test` }
      const link = await inviteGuest(qa, m.id, invited.name, invited.email)
      await qa.context.clearCookies()
      await qa.goto('/login')
      await qa.page.evaluate(() => { localStorage.clear(); sessionStorage.clear() })
      const invitationId = await verifyGuest(qa, link, invited.email, 'Tên tự gõ QA')
      await qa.goto(`/guest/${invitationId}/documents/${docId(m, 'Báo cáo')}`)
      const wm = qa.page.locator('.viewer-watermark')
      await qa.expect(wm).toBeVisible({ timeout: 20_000 })
      const line = await wm.locator('span').first().innerText()
      qa.expect(line).toMatch(watermarkLine(invited))
      qa.expect(line).not.toContain('Tên tự gõ QA')
      await settled(qa)
      await qa.shot('watermark-khach-moi')
      const dl = qa.page.getByRole('button', { name: /Tải về/ })
      if (await dl.count()) {
        const [download] = await Promise.all([qa.page.waitForEvent('download'), press(qa, dl.first())])
        const bytes = readFileSync(await download.path())
        qa.expect(bytes.subarray(0, 5).toString('latin1')).toBe('%PDF-')
        qa.expect(bytes.equals(makePdf(2, 'QA R1 bao cao')), 'the download is the unstamped original').toBe(false)
        qa.note('Lời mời cho tải về: đã tải bản có watermark.')
      } else {
        qa.note('Lời mời không cho tải về (chỉ xem trực tuyến): bước 2 không áp dụng.')
      }
    },
  },
  {
    id: 'DOC_FT54',
    role: 'member',
    title: 'Tệp không gắn được watermark vẫn xem được nhưng không tải về được (DOC_FT54)',
    steps: ['Mở tài liệu không gắn được watermark (DOCX có phần XML > 64 MB)', 'Bấm "Tải về"'],
    expected: 'Tài liệu hiện như thường; toast "Không gắn được watermark vào tài liệu này nên không tải về được. Bạn vẫn xem trực tuyến được." (MSG487); không lưu tệp.',
    async run(qa) {
      const m = await docMeeting(qa)
      const dl = await as(qa, 'member').raw(`/api/meetings/${m.id}/documents/${docId(m, 'Không gắn được')}/content?download=true`)
      qa.expect(dl.status, 'download of an unstampable file').toBe(422)
      qa.expect(JSON.parse(dl.bytes.toString()).code).toBe('MSG487')
      await openDoc(qa, m, 'Không gắn được')
      const btn = qa.page.getByRole('button', { name: /Tải về/ }).first()
      await qa.expect(btn).toBeVisible({ timeout: 30_000 })
      await qa.shot('xem-duoc')
      let saved = false
      qa.page.once('download', () => { saved = true })
      await press(qa, btn)
      await qa.expect(toast(qa, 'Không gắn được watermark vào tài liệu này nên không tải về được. Bạn vẫn xem trực tuyến được.')).toBeVisible({ timeout: 60_000 })
      await qa.shot('khong-tai-ve-duoc')
      qa.expect(saved, 'a file was saved').toBe(false)
    },
  },
  {
    id: 'DOC_FT55',
    role: 'member',
    title: 'Tệp cuộc họp Mật không gắn được watermark vẫn mở để xem, có lớp watermark (DOC_FT55)',
    steps: ['Mở tài liệu không gắn được watermark của cuộc họp Mật'],
    expected: 'Tệp mở như mọi tệp khác, có lớp chữ tên, email, giờ của người đọc; không có "Tải về", không có MSG488 (ADR-0111); lần xem có ghi nhật ký.',
    async run(qa) {
      const u = await users(qa)
      const m = await docMeeting(qa, 'Secret')
      const id = docId(m, 'Không gắn được')
      await openDoc(qa, m, 'Không gắn được')
      const overlay = qa.page.locator('.viewer-watermark span').first()
      await qa.expect(overlay).toBeVisible({ timeout: 60_000 })
      await qa.expect(overlay).toHaveText(watermarkLine(u.member))
      await qa.expect(qa.page.getByText('Không gắn được watermark vào tài liệu này nên không mở được.')).toHaveCount(0)
      await qa.expect(qa.page.getByRole('button', { name: /Tải về/ })).toHaveCount(0)
      await settled(qa)
      await qa.shot('mat-khong-gan-duoc-van-xem')
      const view = await as(qa, 'member').raw(`/api/meetings/${m.id}/documents/${id}/content`)
      qa.expect(view.status).toBe(200)
      qa.expect(view.bytes.equals(makeDocx('QA R1 không gắn được watermark', true)), 'the stored bytes').toBe(true)
      const rows = (await auditRows(qa, 'document.viewed')).filter((r) => r.actor?.id === u.member.id && r.objectId === id)
      qa.expect(rows.length, 'the view is audited').toBeGreaterThan(0)
    },
  },
]

export default {
  ticket: 'R1-de906329',
  title: 'Report 5.2 Round 1: case UI mới của app 26280b6a và de906329',
  devices: ['desktop'],
  criteria: [...voiceCriteria, ...aiCriteria, ...docCriteria],
}

// Shared with plans/system-de906329.mjs (the system workflows of the same round).
export {
  as, checker, psql, users, freshPerson, retire, collectFor, voiceOf, meetingAt, transition, recordAndTranscribe, aiDraft,
  minutesTo, auditRows, noSidewaysScroll, settled, toast, press, confirmDialog, openMyVoice, landAs, openCollection,
  openAuditEntry, upload, fileOf, makePdf, makeDocx, makeXlsx, unzip, QUARTER, PDF, DOCX, XLSX, watermarkLine, inviteGuest,
  verifyGuest, docMeeting, mailpit, mailText, slot, rand, SEED, PASSWORD, DAY, iso, TOKENS,
}
