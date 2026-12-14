// Report 5.4 Round 1 of the Security NFR cases written for app 26280b6a and de906329: storage encryption (ADR-0105),
// the download watermark and the stamper's limits (ADR-0103), Voice ID retention (ADR-0107, ADR-0110) and the AI input of
// a draft (ADR-0109). TC-SEC-016 (start without the key, the migration's Down, --encrypt-existing) is an operator check on
// a copy of the database, run apart from this plan.
//
// Reads the stored bytes the way an operator would: the SeaweedFS filer inside the trustcabinet-files container, the
// recordings folder of the backend on disk and psql in trustcabinet-postgres. Local machine only.

import { execFileSync } from 'node:child_process'
import { existsSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import round, {
  as, checker, psql, users, freshPerson, retire, collectFor, voiceOf, meetingAt, upload, fileOf, makePdf, PDF, auditRows,
  docMeeting, rand, settled, TOKENS,
} from './round-de906329.mjs'
import system from './system-de906329.mjs'

const UI = Object.fromEntries(round.criteria.map((c) => [c.id, c]))
const SYS = Object.fromEntries(system.criteria.map((c) => [c.id, c]))
const BUCKET = process.env.QA_BUCKET ?? 'trustcabinet-dev'
const RECORDINGS_ROOT = process.env.QA_RECORDINGS_ROOT ?? 'C:/github/TrustCabinet/backend/TrustCabinet.Web/App_Data/recordings'
const AUDIO_DIR = process.env.QA_AUDIO_DIR ?? join(tmpdir(), 'trustcabinet-qa-fe10')
const MAGIC = Buffer.from([0x89, 0x54, 0x43, 0x45, 0x4e, 0x43, 0x0d, 0x0a])
const wait = (ms) => new Promise((r) => setTimeout(r, ms))

/** The stored object as SeaweedFS holds it, read through the filer inside the container. */
const stored = (key) => execFileSync('docker', ['exec', 'trustcabinet-files', 'wget', '-qO-', `http://127.0.0.1:8888/buckets/${BUCKET}/${key}`], { maxBuffer: 64 * 1024 * 1024 })
/** Writes `bytes` over the stored object: `weed filer.copy` into its folder under the same name. */
function overwrite(key, bytes) {
  const base = key.split('/').pop()
  const dir = key.slice(0, key.length - base.length)
  const tmp = join(tmpdir(), base)
  writeFileSync(tmp, bytes)
  execFileSync('docker', ['cp', tmp, `trustcabinet-files:/tmp/${base}`])
  execFileSync('docker', ['exec', 'trustcabinet-files', 'weed', 'filer.copy', `/tmp/${base}`, `http://127.0.0.1:8888/buckets/${BUCKET}/${dir}`])
  execFileSync('docker', ['exec', 'trustcabinet-files', 'rm', '-f', `/tmp/${base}`])
}
const keyOfFile = (name) => psql(`SELECT storage_key FROM stored_files WHERE original_file_name = '${name.replace(/'/g, "''")}' ORDER BY created_at DESC LIMIT 1`)
/** Renders the evidence of a check that has no screen of its own. */
async function evidence(qa, name, title, lines) {
  const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;')
  await qa.page.setContent(`<meta charset="utf-8"><body style="font:14px sans-serif;padding:24px"><h2>${esc(title)}</h2><pre style="white-space:pre-wrap;font-size:13px">${lines.map(esc).join('\n')}</pre></body>`)
  await qa.shot(name)
}

export default {
  ticket: 'R1-NFR-de906329',
  title: 'Report 5.4 Round 1: NFR Security mới của app 26280b6a và de906329',
  devices: ['desktop'],
  criteria: [
    {
      id: 'TC-SEC-014',
      role: 'member',
      title: 'Tài liệu và bản ghi lưu mã hoá, vẫn mở được qua ứng dụng (TC-SEC-014)',
      steps: ['Tải PDF vào cuộc họp, ghi một lượt micro phòng', 'Đọc thẳng object SeaweedFS và tệp bản ghi trên đĩa', 'Sửa một byte của object, mở lại', 'Mở qua ứng dụng, đọc theo đoạn (Range), mở một tệp cũ chưa mã hoá'],
      expected: 'Tệp lưu bắt đầu bằng dấu mã hoá TrustCabinet; sửa chunk bị từ chối; qua ứng dụng mở nguyên vẹn, đọc theo đoạn đúng byte; tệp cũ vẫn đọc như cũ.',
      async run(qa) {
        const c = checker(qa)
        const log = []
        // A document after the key: stored encrypted, served whole.
        const m = await meetingAt(qa, 'InProgress', 'mã hoá lưu trữ')
        const name = `[QA] R1 Mã hoá ${rand()}.pdf`
        const original = makePdf(3, 'QA R1 ma hoa')
        const up = await upload(qa, 'secretary', `/api/meetings/${m.id}/documents/upload`, [fileOf(name, PDF, original)])
        qa.expectStatus(up, 201)
        const doc = up.body.documents[0]
        const key = keyOfFile(name)
        const raw = stored(key)
        c.fact('the stored document starts with the marker', raw.subarray(0, 8).equals(MAGIC), raw.subarray(0, 8).toString('hex'))
        c.fact('the stored document is not the PDF', !raw.includes(Buffer.from('%PDF')) && !raw.includes(Buffer.from('QA R1 ma hoa')))
        log.push(`Object ${key}: ${raw.length} byte, đầu ${raw.subarray(0, 8).toString('hex')} (89 54 43 45 4e 43 0d 0a = "\\x89TCENC\\r\\n"), không chứa "%PDF".`)
        const served = await as(qa, 'member').raw(`/api/meetings/${m.id}/documents/${doc.id}/content`)
        c.fact('the app serves the original bytes', served.status === 200 && served.bytes.equals(original), `${served.status} ${served.bytes.length}`)
        log.push(`Qua ứng dụng: HTTP ${served.status}, ${served.bytes.length} byte, giống hệt tệp gốc: ${served.bytes.equals(original)}.`)
        // A changed chunk is refused (AES-GCM), the original restored afterwards.
        const tampered = Buffer.from(raw)
        tampered[tampered.length - 40] ^= 0xff
        overwrite(key, tampered)
        const bad = await as(qa, 'member').raw(`/api/meetings/${m.id}/documents/${doc.id}/content`)
        c.fact('a changed chunk is refused', bad.status >= 400 || !bad.bytes.equals(original), `${bad.status}`)
        log.push(`Đổi 1 byte trong chunk: HTTP ${bad.status} (${bad.bytes.toString('utf8').slice(0, 120)}).`)
        const dropped = Buffer.concat([raw.subarray(0, raw.length - 1)])
        overwrite(key, dropped)
        const cut = await as(qa, 'member').raw(`/api/meetings/${m.id}/documents/${doc.id}/content`)
        c.fact('a cut object is refused', cut.status >= 400 || !cut.bytes.equals(original), `${cut.status}`)
        log.push(`Cắt mất byte cuối: HTTP ${cut.status}.`)
        overwrite(key, raw)
        const back = await as(qa, 'member').raw(`/api/meetings/${m.id}/documents/${doc.id}/content`)
        c.fact('restored object opens again', back.status === 200 && back.bytes.equals(original))
        // An older document stored before the key: still read as it is.
        const old = psql(`SELECT md.meeting_id || '|' || md.id || '|' || sf.storage_key FROM meeting_documents md JOIN stored_files sf ON sf.id = md.stored_file_id JOIN meeting_participants mp ON mp.meeting_id = md.meeting_id JOIN users u ON u.id = mp.user_id JOIN meetings mt ON mt.id = md.meeting_id WHERE u.email = 'thanhvien@trustcabinet.local' AND mt.sensitivity = 'Normal' AND sf.content_type = 'application/pdf' AND md.removed_at IS NULL AND sf.purged_at IS NULL AND sf.created_at < '2026-12-11' ORDER BY sf.created_at DESC LIMIT 1`)
        if (old) {
          const [om, od, ok] = old.split('|')
          const plain = stored(ok)
          const viaApp = await as(qa, 'member').raw(`/api/meetings/${om}/documents/${od}/content`)
          c.fact('the old object is plain', plain.subarray(0, 5).toString('latin1') === '%PDF-')
          c.fact('the old plain file is read as it is', viaApp.status === 200 && viaApp.bytes.equals(plain), `${viaApp.status}`)
          log.push(`Tệp cũ ${ok}: object bắt đầu "%PDF-" (chưa mã hoá); qua ứng dụng HTTP ${viaApp.status}, giống object: ${viaApp.bytes.equals(plain)}.`)
        }
        // A room-microphone take: the file on disk is encrypted (AES-CTR); playback seeks return the same bytes.
        // 16 kHz mono 16-bit PCM with a bare 44-byte header, as the room microphone sends (ffmpeg -fflags +bitexact).
        const webm = join(AUDIO_DIR, 'qa-r1-take.wav')
        const open = await as(qa, 'secretary').post(`/api/meetings/${m.id}/recordings/takes`, { consentConfirmed: true, consentPurpose: 'QA R1: mã hoá bản ghi' })
        c.check('open a take', open, 201)
        const recId = open.body.recordingId
        const bytes = readFileSync(webm)
        const size = open.body.partSize
        const count = Math.ceil(bytes.length / size)
        for (let i = 0; i < count; i++) {
          const put = await fetch(`${qa.base}/api/recordings/${recId}/parts/${i + 1}${i === count - 1 ? '?final=true' : ''}`, {
            method: 'PUT',
            headers: { Authorization: `Bearer ${TOKENS.secretary}`, 'Content-Type': 'application/octet-stream' },
            body: bytes.subarray(i * size, (i + 1) * size),
          })
          c.fact(`part ${i + 1} taken`, put.ok, `${put.status} ${await put.text()}`)
        }
        c.check('complete the take', await as(qa, 'secretary').post(`/api/recordings/${recId}/complete`), 200)
        await wait(3000)
        const rec = psql(`SELECT storage_path FROM recordings WHERE id = '${recId}'`)
        const file = join(RECORDINGS_ROOT, rec)
        if (rec && existsSync(file)) {
          const disk = readFileSync(file)
          c.fact('the recording file starts with the marker', disk.subarray(0, 8).equals(MAGIC), disk.subarray(0, 8).toString('hex'))
          log.push(`Tệp bản ghi ${rec}: ${disk.length} byte, đầu ${disk.subarray(0, 8).toString('hex')}.`)
        } else c.fact('the recording file is on disk', false, file)
        const play = await as(qa, 'member').get(`/api/recordings/${recId}/playback`)
        if (play.status === 200) {
          const url = new URL(play.body.url, qa.base).toString()
          const whole = Buffer.from(await (await fetch(url)).arrayBuffer())
          const part = await fetch(url, { headers: { Range: 'bytes=1000-1999' } })
          const slice = Buffer.from(await part.arrayBuffer())
          c.fact('a seek returns the same bytes', part.status === 206 && slice.equals(whole.subarray(1000, 2000)), `${part.status} ${slice.length}`)
          log.push(`Phát qua ứng dụng: ${whole.length} byte; Range 1000-1999: HTTP ${part.status}, trùng đoạn tương ứng: ${slice.equals(whole.subarray(1000, 2000))}.`)
        } else log.push(`Lấy link phát: HTTP ${play.status} ${play.text?.slice(0, 120)}`)
        await evidence(qa, 'doc-thang-kho-va-dia', 'TC-SEC-014: đọc thẳng kho và đĩa', log)
        c.done()
      },
    },
    {
      id: 'TC-SEC-015',
      role: 'admin',
      title: 'Biên bản, dự thảo, kết quả biểu quyết mã hoá trong DB (TC-SEC-015)',
      steps: ['Đọc 7 cột bằng psql', 'So độ dài lưu', 'Chép giá trị sang dòng khác, mở qua ứng dụng, trả lại'],
      expected: 'Không cột nào có chữ hay số đọc được; mọi số phiếu và mọi kết luận cùng độ dài; giá trị chép sang dòng khác không giải mã được; ứng dụng hiện đúng.',
      async run(qa) {
        const c = checker(qa)
        const log = []
        const u = await users(qa)
        const m = await meetingAt(qa, 'InProgress', 'biểu quyết kín mã hoá')
        const made = await as(qa, 'chair').post(`/api/meetings/${m.id}/votes`, { title: '[QA] R1 Biểu quyết kín', description: 'QA R1', options: ['Đồng ý', 'Không đồng ý', 'Ý kiến khác'], isAnonymous: true, eligibleRoles: ['Chair', 'Secretary', 'Member'], openImmediately: true })
        c.check('create and open a secret vote', made, 200, 'MSG217')
        const voteId = made.body.voteId
        const vote = (await as(qa, 'member').get(`/api/meetings/${m.id}/votes/${voteId}`)).body
        const opt = (label) => vote.options.find((o) => o.label === label).id
        for (const [who, label] of [['chair', 'Đồng ý'], ['secretary', 'Đồng ý'], ['member', 'Không đồng ý']]) c.check(`${who} votes`, await as(qa, who).post(`/api/meetings/${m.id}/votes/${voteId}/ballots`, { optionId: opt(label) }), 200)
        c.check('close', await as(qa, 'chair').post(`/api/meetings/${m.id}/votes/${voteId}/close`), 200)
        c.check('conclusion', await as(qa, 'chair').post(`/api/meetings/${m.id}/votes/${voteId}/conclusion`, { conclusion: 'Passed', note: 'QA R1 kết luận thông qua' }), 200)
        // A named vote keeps each voter's choice, sealed to the vote and the voter (a secret one keeps no choice at all).
        const named = await as(qa, 'chair').post(`/api/meetings/${m.id}/votes`, { title: '[QA] R1 Biểu quyết công khai', description: 'QA R1', options: ['Đồng ý', 'Không đồng ý'], isAnonymous: false, eligibleRoles: ['Chair', 'Secretary', 'Member'], openImmediately: true })
        c.check('create and open a named vote', named, 200, 'MSG217')
        const namedId = named.body.voteId
        const nv = (await as(qa, 'member').get(`/api/meetings/${m.id}/votes/${namedId}`)).body
        for (const [who, i] of [['chair', 0], ['member', 1]]) c.check(`${who} votes (named)`, await as(qa, who).post(`/api/meetings/${m.id}/votes/${namedId}/ballots`, { optionId: nv.options[i].id }), 200)
        const secretChoices = psql(`SELECT count(*) || ' dòng, ' || count(voting_option) || ' có lựa chọn' FROM vote_choices WHERE voting_session_id = '${voteId}'`)
        log.push(`Biểu quyết kín ${voteId}: vote_choices ${secretChoices}.`)
        void u
        // Rows written by this version today: the secret vote above, the minutes and summaries of today's QA meetings.
        const today = `created_at >= date_trunc('day', now())`
        const scope = {
          meeting_summaries: `${today} AND meeting_id IN (SELECT id FROM meetings WHERE title LIKE '[QA] R1 %')`,
          meeting_minutes: `${today} AND meeting_id IN (SELECT id FROM meetings WHERE title LIKE '[QA] R1 %')`,
          voting_sessions: `id = '${voteId}'`,
          voting_options: `voting_session_id = '${voteId}'`,
          vote_choices: `voting_session_id = '${namedId}'`,
        }
        const cols = [
          ['meeting_summaries', 'content'], ['meeting_minutes', 'content'], ['meeting_minutes', 'rejection_reason'],
          ['voting_sessions', 'conclusion'], ['voting_sessions', 'conclusion_note'], ['voting_options', 'ballot_count'], ['vote_choices', 'voting_option'],
        ]
        for (const [t, col] of cols) {
          const where = `${scope[t]} AND ${col} IS NOT NULL AND ${col} <> ''`
          const total = psql(`SELECT count(*) FROM ${t} WHERE ${where}`)
          const plain = psql(`SELECT count(*) FROM ${t} WHERE ${where} AND ${col} NOT LIKE 'enc:v1:%'`)
          const sample = psql(`SELECT left(${col}, 48) FROM ${t} WHERE ${where} LIMIT 1`)
          log.push(`${t}.${col}: ${total} giá trị ghi hôm nay, ${plain} không mã hoá; ví dụ ${sample}…`)
          c.fact(`${t}.${col} encrypted`, Number(total) > 0 && Number(plain) === 0, `${plain} of ${total} plain`)
        }
        const older = psql(`SELECT count(*) FROM meeting_minutes WHERE content NOT LIKE 'enc:v1:%' AND created_at < '2026-12-11'`)
        log.push(`(Biên bản ghi trước bản mã hoá, chưa chạy --encrypt-existing trên DB cục bộ: ${older} dòng — phần này thuộc TC-SEC-016.)`)
        for (const [t, col] of [['voting_options', 'ballot_count'], ['voting_sessions', 'conclusion'], ['vote_choices', 'voting_option']]) {
          const lens = psql(`SELECT string_agg(DISTINCT length(${col})::text, ',') FROM ${t} WHERE ${col} LIKE 'enc:v1:%'`)
          log.push(`${t}.${col}: độ dài lưu của mọi giá trị đã mã hoá = {${lens}}`)
          c.fact(`${t}.${col} one stored length`, !!lens && !lens.includes(','), lens)
        }
        // A ballot count copied onto another option does not decrypt.
        const [o1, o2] = vote.options.map((o) => o.id)
        const keepCount = psql(`SELECT ballot_count FROM voting_options WHERE id = '${o2}'`)
        psql(`UPDATE voting_options SET ballot_count = (SELECT ballot_count FROM voting_options WHERE id = '${o1}') WHERE id = '${o2}'`)
        const swapped = await as(qa, 'chair').get(`/api/meetings/${m.id}/votes/${voteId}`)
        psql(`UPDATE voting_options SET ballot_count = '${keepCount}' WHERE id = '${o2}'`)
        const result = await as(qa, 'chair').get(`/api/meetings/${m.id}/votes/${voteId}`)
        const counts = (b) => JSON.stringify((b?.result?.options ?? b?.results?.options ?? b?.options ?? []).map((o) => [o.label, o.count]))
        c.fact('a count copied from another option is not read as that count', swapped.status >= 400 || counts(swapped.body) !== JSON.stringify([['Đồng ý', 2], ['Đồng ý', 2]]), `${swapped.status} ${counts(swapped.body)}`)
        log.push(`Chép ballot_count của "Đồng ý" sang "Không đồng ý": ứng dụng trả HTTP ${swapped.status} ${swapped.text.slice(0, 160)}`)
        log.push(`Trả lại: HTTP ${result.status}, kết quả ${counts(result.body)}, kết luận ${result.body?.conclusion ?? result.body?.result?.conclusion ?? ''}`)
        c.fact('the app shows the vote as written', result.status === 200 && /Đồng ý",2/.test(counts(result.body)) && /Không đồng ý",1/.test(counts(result.body)), counts(result.body))
        // Copy one issued minutes' content onto another of ours, read it through the app, then put it back.
        const rows = psql(`SELECT mm.id || '|' || mm.meeting_id FROM meeting_minutes mm JOIN meetings m ON m.id = mm.meeting_id WHERE m.title LIKE '[QA] R1 %' AND mm.created_at >= date_trunc('day', now()) AND mm.content LIKE 'enc:v1:%' ORDER BY mm.created_at DESC LIMIT 2`).split('\n').filter(Boolean)
        if (rows.length === 2) {
          const [[a, am], [b]] = rows.map((r) => r.split('|'))
          const before = (await as(qa, 'secretary').get(`/api/meetings/${am}/minutes`))
          const keep = psql(`SELECT content FROM meeting_minutes WHERE id = '${a}'`)
          psql(`UPDATE meeting_minutes SET content = (SELECT content FROM meeting_minutes WHERE id = '${b}') WHERE id = '${a}'`)
          const moved = await as(qa, 'secretary').get(`/api/meetings/${am}/minutes`)
          psql(`UPDATE meeting_minutes SET content = '${keep.replace(/'/g, "''")}' WHERE id = '${a}'`)
          const after = await as(qa, 'secretary').get(`/api/meetings/${am}/minutes`)
          const same = JSON.stringify(after.body) === JSON.stringify(before.body)
          c.fact('a value copied from another row does not decrypt', moved.status >= 500 || moved.status >= 400 || JSON.stringify(moved.body) !== JSON.stringify(before.body), `${moved.status}`)
          c.fact('the app shows the minutes again once restored', after.status === 200 && same)
          log.push(`Chép content biên bản ${b} sang ${a}: ứng dụng trả HTTP ${moved.status} ${String(moved.text).slice(0, 100)}; trả lại: HTTP ${after.status}, như trước: ${same}.`)
        }
        await evidence(qa, 'cot-ma-hoa-trong-db', 'TC-SEC-015: các cột mã hoá (psql)', log)
        c.done()
      },
    },
    {
      id: 'TC-SEC-017',
      role: 'member',
      title: 'Mọi bản rời hệ thống mang tên người lấy và giờ Việt Nam (TC-SEC-017)',
      steps: ['= SYS_WF08_TC06 (PDF, DOCX, XLSX của Thành viên, bản của khách)', '= SYS_WF08_TC07 (Nội bộ ghi nhật ký)', '= SYS_WF08_TC08 (Mật xem bản đã gắn, ghi nhật ký)', '= DOC_FT54, DOC_FT55 (MSG487, MSG488)', 'Giờ trên watermark là giờ Việt Nam'],
      expected: 'Mỗi bản mang "<tên> · <email> · <HH:mm dd/MM/yyyy>" giờ Việt Nam; bản khách mang tên được mời; Mật là bản đã gắn; Nội bộ và Mật ghi nhật ký; tệp không gắn được không bao giờ giao bản gốc.',
      async run(qa) {
        const u = await users(qa)
        await SYS.SYS_WF08_TC06.run(qa)
        await qa.signIn('member')
        await SYS.SYS_WF08_TC07.run(qa)
        await qa.signIn('member')
        await SYS.SYS_WF08_TC08.run(qa)
        await UI.DOC_FT54.run(qa)
        await UI.DOC_FT55.run(qa)
        // Vietnam time: the line on the viewer matches the clock in Asia/Ho_Chi_Minh.
        const m = await docMeeting(qa)
        await qa.goto(`/mgmt/meetings/${m.id}/documents/${Object.entries(m.docs).find(([k]) => k.includes('Báo cáo'))[1].id}`)
        const line = await qa.page.locator('.viewer-watermark span').first().innerText({ timeout: 20_000 })
        const hhmm = /· (\d{2}):(\d{2}) (\d{2}\/\d{2}\/\d{4})$/.exec(line)
        const now = new Date(new Date().toLocaleString('en-US', { timeZone: 'Asia/Ho_Chi_Minh' }))
        const diff = hhmm ? Math.abs(now.getHours() * 60 + now.getMinutes() - (Number(hhmm[1]) * 60 + Number(hhmm[2]))) : 999
        qa.note(`Dòng watermark: ${line}; giờ Việt Nam lúc đọc ${now.toTimeString().slice(0, 5)}`)
        qa.expect(line.startsWith(`${u.member.name} · ${u.member.email} · `)).toBe(true)
        qa.expect(diff, 'the watermark time is Vietnam time').toBeLessThanOrEqual(2)
        await settled(qa)
        await qa.shot('gio-viet-nam')
      },
    },
    {
      id: 'TC-SEC-018',
      role: 'member',
      title: 'Tệp dựng để làm cạn trình gắn watermark không làm sập server (TC-SEC-018)',
      steps: ['Tải về DOCX có phần XML giải nén > 64 MB và PDF có luồng nội dung giải nén > 512 MB', 'Trong lúc đó gọi /api/health', 'Ba người tải cùng lúc một PDF thường'],
      expected: 'Tệp dựng trả 422 MSG487 trong khoảng 30 giây, /api/health vẫn trả lời; tối đa hai bản gắn cùng lúc, bản thứ ba chờ hoặc "thử lại" (MSG160), không sập.',
      async run(qa) {
        const c = checker(qa)
        const log = []
        const { makeDocx } = await import('./round-de906329.mjs')
        // A DOCX whose document.xml unpacks past 64 MB (deflated: about 200 KB).
        const { deflateRawSync, crc32 } = await import('node:zlib')
        const big = Buffer.from(`<?xml version="1.0" encoding="UTF-8"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>${'<w:p><w:r><w:t>QA</w:t></w:r></w:p>'.repeat(2_000_000)}</w:body></w:document>`)
        const plainDocx = makeDocx('x')
        void plainDocx
        const zipOne = (entries) => {
          const parts = []
          const central = []
          let off = 0
          for (const [n, d] of entries) {
            const data = Buffer.isBuffer(d) ? d : Buffer.from(d)
            const packed = deflateRawSync(data, { level: 9 })
            const nb = Buffer.from(n)
            const h = Buffer.alloc(30)
            h.writeUInt32LE(0x04034b50, 0); h.writeUInt16LE(20, 4); h.writeUInt16LE(8, 8)
            h.writeUInt32LE(crc32(data) >>> 0, 14); h.writeUInt32LE(packed.length, 18); h.writeUInt32LE(data.length, 22); h.writeUInt16LE(nb.length, 26)
            parts.push(h, nb, packed)
            const ch = Buffer.alloc(46)
            ch.writeUInt32LE(0x02014b50, 0); ch.writeUInt16LE(20, 4); ch.writeUInt16LE(20, 6); ch.writeUInt16LE(8, 10)
            ch.writeUInt32LE(crc32(data) >>> 0, 16); ch.writeUInt32LE(packed.length, 20); ch.writeUInt32LE(data.length, 24); ch.writeUInt16LE(nb.length, 28); ch.writeUInt32LE(off, 42)
            central.push(ch, nb)
            off += 30 + nb.length + packed.length
          }
          const cd = Buffer.concat(central)
          const e = Buffer.alloc(22)
          e.writeUInt32LE(0x06054b50, 0); e.writeUInt16LE(entries.length, 8); e.writeUInt16LE(entries.length, 10); e.writeUInt32LE(cd.length, 12); e.writeUInt32LE(off, 16)
          return Buffer.concat([...parts, cd, e])
        }
        const W = 'http://schemas.openxmlformats.org/'
        const bomb = zipOne([
          ['[Content_Types].xml', `<?xml version="1.0" encoding="UTF-8"?><Types xmlns="${W}package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>`],
          ['_rels/.rels', `<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="${W}package/2006/relationships"><Relationship Id="rId1" Type="${W}officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/></Relationships>`],
          ['word/document.xml', big],
        ])
        // A PDF (1.5, xref stream) whose catalog points at an object kept in an object stream that inflates to 600 MB:
        // qpdf has to unpack and parse it to write the stamped copy. On disk it is well under the 10 MB upload limit.
        const inner = Buffer.alloc(600 * 1024 * 1024, '0 ')
        inner[0] = 0x5b // [
        inner[inner.length - 1] = 0x5d // ]
        const objHead = Buffer.from('5 0 ', 'latin1')
        const objStm = (await import('node:zlib')).deflateSync(Buffer.concat([objHead, inner]), { level: 9 })
        const chunks = []
        const offsets = {}
        let at = 0
        const put = (b) => { const buf = Buffer.isBuffer(b) ? b : Buffer.from(b, 'latin1'); chunks.push(buf); at += buf.length }
        put('%PDF-1.5\n')
        offsets[1] = at; put('1 0 obj\n<< /Type /Catalog /Pages 2 0 R /QA 5 0 R >>\nendobj\n')
        offsets[2] = at; put('2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n')
        offsets[3] = at; put('3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>\nendobj\n')
        offsets[4] = at; put(`4 0 obj\n<< /Type /ObjStm /N 1 /First ${objHead.length} /Length ${objStm.length} /Filter /FlateDecode >>\nstream\n`); put(objStm); put('\nendstream\nendobj\n')
        offsets[6] = at
        const row = (type, f2, f3) => { const r = Buffer.alloc(7); r[0] = type; r.writeUInt32BE(f2, 1); r.writeUInt16BE(f3, 5); return r }
        const xrefData = Buffer.concat([row(0, 0, 0xffff), row(1, offsets[1], 0), row(1, offsets[2], 0), row(1, offsets[3], 0), row(1, offsets[4], 0), row(2, 4, 0), row(1, offsets[6], 0)])
        put(`6 0 obj\n<< /Type /XRef /Size 7 /W [1 4 2] /Root 1 0 R /Length ${xrefData.length} >>\nstream\n`); put(xrefData); put('\nendstream\nendobj\n')
        put(`startxref\n${offsets[6]}\n%%EOF\n`)
        const pdfBomb = Buffer.concat(chunks)
        log.push(`DOCX dựng: ${bomb.length} byte, document.xml giải nén ${big.length} byte. PDF dựng: ${pdfBomb.length} byte, object stream giải nén ${objHead.length + inner.length} byte, được Catalog tham chiếu.`)
        const m = await meetingAt(qa, 'Published', 'tệp dựng')
        const up = await upload(qa, 'secretary', `/api/meetings/${m.id}/documents/upload`, [
          fileOf('[QA] R1 Bom XML.docx', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', bomb),
          fileOf('[QA] R1 Bom luồng.pdf', PDF, pdfBomb),
          fileOf('[QA] R1 Thường.pdf', PDF, makePdf(4, 'QA R1 thuong')),
        ])
        c.check('upload the crafted files', up, 201)
        const byName = Object.fromEntries((up.body?.documents ?? []).map((d) => [d.fileName, d.id]))
        for (const n of ['[QA] R1 Bom XML.docx', '[QA] R1 Bom luồng.pdf']) {
          if (!byName[n]) continue
          const t0 = Date.now()
          let healthy = true
          const probe = (async () => {
            while (Date.now() - t0 < 25_000) {
              const h = await fetch(`${qa.base}/api/health`).catch(() => null)
              if (!h || h.status !== 200) healthy = false
              await wait(1000)
            }
          })()
          const res = await as(qa, 'member').raw(`/api/meetings/${m.id}/documents/${byName[n]}/content?download=true`)
          const secs = (Date.now() - t0) / 1000
          await probe
          let code = ''
          try { code = JSON.parse(res.bytes.toString()).code } catch { code = `(${res.bytes.length} byte)` }
          log.push(`${n}: HTTP ${res.status} ${code} sau ${secs.toFixed(1)} giây; /api/health trong lúc đó luôn 200: ${healthy}.`)
          c.fact(`${n}: not handed over unstamped`, res.status === 422 ? code === 'MSG487' : res.status === 200, `${res.status} ${code}`)
          c.fact(`${n}: within about 30 s`, secs <= 40, `${secs}`)
          c.fact(`${n}: server kept answering`, healthy)
        }
        // Three members at once on a normal PDF.
        const results = await Promise.all(['member', 'chair', 'secretary'].map(async (who) => {
          const t = Date.now()
          const r = await as(qa, who).raw(`/api/meetings/${m.id}/documents/${byName['[QA] R1 Thường.pdf']}/content?download=true`)
          let code = ''
          try { code = r.status === 200 ? '' : JSON.parse(r.bytes.toString()).code } catch { /* binary */ }
          return `${who}: HTTP ${r.status} ${code} ${((Date.now() - t) / 1000).toFixed(1)} s`
        }))
        log.push(...results)
        c.fact('three at once: each stamped or "try again"', results.every((r) => /HTTP 200|MSG160/.test(r)), results.join('; '))
        const h = await fetch(`${qa.base}/api/health`)
        c.fact('health after', h.status === 200)
        await evidence(qa, 'tep-dung-va-tai-dong-thoi', 'TC-SEC-018: tệp dựng và ba người tải cùng lúc', log)
        c.done()
      },
    },
    {
      id: 'TC-SEC-019',
      role: 'admin',
      title: 'Giọng thu hộ không giữ khi không có đồng ý của chính họ; không mẫu nào quá hạn lưu (TC-SEC-019)',
      steps: ['= SYS_WF06_TC07 (hết hiệu lực sau 30 ngày, cảnh báo, hết hạn)', 'Một người có 2 mẫu khác tuổi: lùi một mẫu quá 6 tháng', 'Đọc voice_consents, voice_samples, nhật ký, thông báo'],
      expected: 'Đồng ý thu hộ không xác nhận sau 30 ngày bị rút cùng mẫu (lý do "unconfirmed"); mẫu quá 6 tháng bị xoá, mỗi mẫu một dòng nhật ký, giữ đồng ý; người đó được báo; cảnh báo một lần trước 14 ngày.',
      async run(qa) {
        const c = checker(qa)
        await SYS.SYS_WF06_TC07.run(qa)
        const p = await freshPerson(qa, 'sec019')
        try {
          await collectFor(qa, p)
          qa.expectStatus(await as(qa, p.email).post('/api/me/voice/confirmation', { noticeVersion: (await voiceOf(qa, p)).noticeVersion }), 200)
          await collectFor(qa, p)
          await collectFor(qa, p)
          const ids = (await voiceOf(qa, p)).proxy.samples.map((s) => s.id)
          psql(`UPDATE voice_samples SET created_at = now() - interval '6 months 2 days' WHERE id IN ('${ids[0]}', '${ids[1]}')`)
          psql(`UPDATE voice_samples SET created_at = now() - interval '1 month' WHERE id = '${ids[2]}'`)
          const end = Date.now() + 180_000
          while (Date.now() < end && Number(psql(`SELECT count(*) FROM voice_samples WHERE user_id = '${p.id}'`)) > 1) await wait(5000)
          const left = psql(`SELECT id FROM voice_samples WHERE user_id = '${p.id}'`)
          const consent = psql(`SELECT count(*) FROM voice_consents WHERE user_id = '${p.id}' AND withdrawn_at IS NULL`)
          const rows = (await auditRows(qa, 'voice.sample_deleted')).filter((r) => JSON.stringify(r).includes(p.id) && JSON.stringify(r.details).includes('expired'))
          c.fact('only the young sample is left', left === ids[2], left)
          c.fact('the consent is kept', consent === '1', consent)
          c.fact('one audit row per expired sample', rows.length === 2 && new Set(rows.map((r) => r.objectId)).size === 2, `${rows.length}`)
          const notes = ((await as(qa, p.email).get('/api/notifications?pageSize=50')).body.items ?? []).filter((x) => x.title === 'Giọng mẫu Voice ID đã hết hạn')
          c.fact('told once', notes.length === 1, `${notes.length}`)
          await qa.page.setContent(`<meta charset="utf-8"><pre style="font:13px monospace;padding:24px">voice_samples của ${p.email}: còn ${left}\nvoice_consents đang hiệu lực: ${consent}\nNhật ký voice.sample_deleted (expired): ${rows.length} dòng: ${rows.map((r) => r.objectId).join(', ')}\nThông báo "Giọng mẫu Voice ID đã hết hạn": ${notes.length}</pre>`)
          await qa.shot('mau-het-han-mot-dong-moi-mau')
        } finally {
          await retire(qa, p)
        }
        c.done()
      },
    },
    {
      id: 'TC-SEC-020',
      role: 'admin',
      title: 'Đầu vào AI lưu mã hoá, chỉ Quản trị đọc, không bao giờ cho cuộc họp Mật (TC-SEC-020)',
      steps: ['Đọc meeting_summaries.ai_input bằng psql; nhật ký không chứa lời nhắc', 'Gọi GET /api/audit-log/{id}/ai-input bằng Quản trị, Chủ toạ, Thư ký cho dòng Thường và dòng Mật', '= RBAC_FT28 (dòng Mật không có biểu tượng)'],
      expected: 'ai_input bắt đầu "enc:v1:"; dòng nhật ký không có lời nhắc; Quản trị đọc được dòng Thường, Chủ toạ và Thư ký 403; dòng Mật "secret", không có đầu vào, không có "Hồ sơ đầu vào AI".',
      async run(qa) {
        const c = checker(qa)
        const log = []
        const total = psql(`SELECT count(*) FROM meeting_summaries WHERE ai_input IS NOT NULL AND ai_input <> ''`)
        const plain = psql(`SELECT count(*) FROM meeting_summaries WHERE ai_input IS NOT NULL AND ai_input <> '' AND ai_input NOT LIKE 'enc:v1:%'`)
        const empty = psql(`SELECT count(*) FROM meeting_summaries WHERE ai_input = ''`)
        log.push(`meeting_summaries.ai_input: ${total} giá trị, ${plain} không bắt đầu "enc:v1:" (${empty} dòng rỗng: dự thảo trước khi có cột, ADR-0109).`)
        c.fact('ai_input encrypted', Number(total) > 0 && Number(plain) === 0, `${plain}/${total}`)
        const rows = await auditRows(qa, 'summary.requested')
        const leaks = rows.filter((r) => /MỤC TIÊU|Lời nhắc|system|prompt/i.test(JSON.stringify(r.details ?? '')))
        c.fact('no prompt text in the audit rows', leaks.length === 0, `${leaks.length}`)
        let ready
        let secret
        for (const r of rows.slice(0, 30)) {
          const s = (await as(qa, 'admin').get(`/api/audit-log/${r.id}/ai-input`)).body
          if (!ready && s?.state === 'ready') ready = { r, s }
          if (!secret && s?.state === 'secret') secret = { r, s }
          if (ready && secret) break
        }
        c.fact('a ready Thường entry', !!ready)
        c.fact('a Mật entry answers "secret"', !!secret)
        if (ready) {
          log.push(`Dòng Thường ${ready.r.id}: Quản trị đọc state=ready, ${JSON.stringify(ready.s).length} ký tự.`)
          for (const who of ['chair', 'secretary']) {
            const res = await as(qa, who).get(`/api/audit-log/${ready.r.id}/ai-input`)
            log.push(`  ${who}: HTTP ${res.status}`)
            c.check(`${who} on Thường`, res, 403)
          }
        }
        if (secret) {
          const keys = Object.keys(secret.s).filter((k) => secret.s[k] != null)
          log.push(`Dòng Mật ${secret.r.id}: state=secret, trường có giá trị: ${keys.join(', ')}.`)
          c.fact('no input for Mật', !secret.s.input && !secret.s.calls && !secret.s.sources, keys.join(','))
          for (const who of ['chair', 'secretary']) c.check(`${who} on Mật`, await as(qa, who).get(`/api/audit-log/${secret.r.id}/ai-input`), 403)
        }
        await evidence(qa, 'ai-input-ma-hoa-va-quyen', 'TC-SEC-020: ai_input và quyền đọc', log)
        c.done()
        await UI.RBAC_FT28.run(qa)
      },
    },
  ],
}
