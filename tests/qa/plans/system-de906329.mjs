// Report 5.3 Round 1 of the system workflow cases written for app 26280b6a and de906329: the account audit trail and
// sign-out (WF-01), a draft from a free slot (WF-02), the "meeting started" email (WF-03), listening to a Mật recording
// and the AI input of a draft (WF-04), the on-behalf Voice ID consent the person confirms, refuses or lets lapse and the
// sample expiry (WF-06), XLSX documents and watermarks (WF-08). Each criterion names its case ID.
//
// Reuses the builders of plans/round-de906329.mjs and, where a workflow step is the same check as a UI case of that round,
// runs that criterion inside its step. Mail goes to the local Mailpit only (the backend's SMTP pointed at :1025).
//
// SYS_WF06_TC07 needs the Voice ID retention job to run often: start the backend with VoiceId__RetentionIntervalMinutes=1.
// Instead of shortening the periods, the run moves the stored dates back (voice_consents.granted_at,
// voice_samples.created_at) so a consent is 31 days old and a sample 6 months old, which is what the job reads.

import { existsSync, readFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import round, {
  as, checker, psql, users, freshPerson, retire, collectFor, voiceOf, meetingAt, recordAndTranscribe, aiDraft, auditRows,
  settled, toast, press, confirmDialog, openMyVoice, landAs, openCollection, openAuditEntry, upload, fileOf, makePdf,
  QUARTER, PDF, XLSX, docMeeting, inviteGuest, verifyGuest, mailpit, mailText, rand, PASSWORD, watermarkLine,
} from './round-de906329.mjs'

const UI = Object.fromEntries(round.criteria.map((c) => [c.id, c]))
const runUi = (qa, id) => UI[id].run(qa)
const AUDIO_DIR = process.env.QA_AUDIO_DIR ?? join(tmpdir(), 'trustcabinet-qa-fe10')
const wait = (ms) => new Promise((r) => setTimeout(r, ms))

/** A fresh Thành viên whose mail Mailpit receives (example.test is not on the undeliverable list). */
async function mailablePerson(qa, tag) {
  const admin = as(qa, 'admin')
  const member = (await admin.get('/api/roles')).body.find((r) => r.name === 'Thành viên')
  const email = `qa-r1-${tag}-${rand()}${rand()}@example.test`
  const res = await admin.post('/api/users', { fullName: qa.name(`R1 ${tag} ${rand()}`), email, password: PASSWORD, roleId: member.id })
  qa.expectStatus(res, 201)
  return { id: res.body.user.id, name: res.body.user.fullName, email, roleId: member.id }
}
async function notificationsOf(qa, who) {
  const n = (await as(qa, who).get('/api/notifications?pageSize=50')).body
  return n.items ?? n
}
async function until(fn, ms, step = 5000) {
  const end = Date.now() + ms
  for (;;) {
    const v = await fn()
    if ((Array.isArray(v) ? v.length > 0 : !!v) || Date.now() > end) return v
    await wait(step)
  }
}

const STATE = {}

export default {
  ticket: 'R1-SYS-de906329',
  title: 'Report 5.3 Round 1: case System mới của app 26280b6a và de906329',
  devices: ['desktop'],
  criteria: [
    {
      id: 'SYS_WF01_TC11',
      role: 'admin',
      title: 'Nhật ký ghi đủ vòng đời tài khoản; đăng xuất rồi Back không vào lại được (SYS_WF01_TC11)',
      steps: ['Quản trị tạo tài khoản, đổi vai trò, vô hiệu hoá, kích hoạt lại, gửi đặt lại mật khẩu', 'Lọc Nhật ký theo tài khoản, mở một dòng', 'Người dùng đăng xuất, bấm Back, mở /mgmt/meetings'],
      expected: 'Nhật ký có 5 sự kiện mới nhất trước, có người làm và giờ; tấm chi tiết có tên trường tiếng Việt; sau đăng xuất, Back và URL trực tiếp đều về trang đăng nhập.',
      async run(qa) {
        const admin = as(qa, 'admin')
        const c = checker(qa)
        const p = await mailablePerson(qa, 'vong-doi')
        const roles = (await admin.get('/api/roles')).body
        const other = roles.find((r) => r.id !== p.roleId && r.name !== 'Quản trị viên') ?? roles.find((r) => r.id !== p.roleId)
        c.check('change role', await admin.put(`/api/users/${p.id}`, { fullName: p.name, email: p.email, roleId: other.id }), 200)
        c.check('deactivate', await admin.put(`/api/users/${p.id}/status`, { isActive: false }), 200)
        c.check('reactivate', await admin.put(`/api/users/${p.id}/status`, { isActive: true }), 200)
        c.check('password reset', await admin.post(`/api/users/${p.id}/password-reset`), 200)
        await qa.goto('/mgmt/admin/audit-log')
        await qa.expect(qa.page.getByRole('heading', { name: 'Nhật ký hệ thống' })).toBeVisible({ timeout: 15_000 })
        await qa.page.getByPlaceholder('Tìm đối tượng…').fill(p.name)
        const rows = qa.page.locator('tbody tr')
        for (const label of ['Tạo tài khoản', 'Sửa tài khoản', 'Vô hiệu hoá tài khoản', 'Kích hoạt lại tài khoản', 'Gửi liên kết đặt lại mật khẩu'])
          await qa.expect(rows.filter({ hasText: label }).first()).toBeVisible({ timeout: 15_000 })
        const order = await rows.locator('td:nth-child(3)').allInnerTexts()
        c.fact('newest first', order.findIndex((t) => t.includes('Gửi liên kết')) < order.findIndex((t) => t.includes('Tạo tài khoản')), order.join(' | '))
        await settled(qa)
        await qa.shot('nhat-ky-tai-khoan')
        await press(qa, rows.filter({ hasText: 'Sửa tài khoản' }).first())
        await qa.expect(qa.page.getByRole('dialog')).toBeVisible()
        await settled(qa)
        await qa.shot('chi-tiet-dong-nhat-ky')
        await qa.page.keyboard.press('Escape')
        // The user signs out, then tries Back and the URL.
        await qa.signIn(p.email)
        await qa.goto('/mgmt/meetings')
        await qa.expect(qa.page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15_000 })
        await press(qa, qa.page.getByLabel(`Tài khoản ${p.name}`))
        await press(qa, qa.page.getByRole('button', { name: 'Đăng xuất' }).first())
        await press(qa, qa.page.getByRole('dialog').getByRole('button', { name: 'Đăng xuất' }))
        await qa.expect(qa.page).toHaveURL(/\/login/, { timeout: 15_000 })
        await qa.shot('da-dang-xuat')
        await qa.page.goBack()
        await qa.page.waitForTimeout(1500)
        await qa.expect(qa.page).toHaveURL(/\/login/)
        await qa.goto('/mgmt/meetings')
        await qa.page.waitForTimeout(1500)
        await qa.expect(qa.page).toHaveURL(/\/login/)
        await qa.shot('back-va-url-ve-dang-nhap')
        await admin.put(`/api/users/${p.id}/status`, { isActive: false })
        c.done()
      },
    },
    {
      id: 'SYS_WF02_TC09',
      role: 'secretary',
      title: 'Tạo cuộc họp nháp từ khung giờ rảnh (SYS_WF02_TC09)',
      steps: ['Tìm giờ họp: thêm Chủ toạ và Thành viên, bấm "Tìm giờ"', 'Chọn một giờ, "Tạo nháp"', 'Đặt tên, Chủ toạ làm "Chủ toạ", "Tạo nháp"', 'Mở bản nháp'],
      expected: 'Giờ rảnh nhóm theo ngày, mỗi giờ nói ai Rảnh/Bận; hộp "Tạo cuộc họp nháp" có "Giờ theo khung đã chọn"; toast MSG29; bản nháp đúng giờ, Chủ toạ, Thư ký, Thành viên.',
      async run(qa) {
        const u = await users(qa)
        const c = checker(qa)
        await qa.goto('/calendar/find')
        const box = qa.page.getByLabel('Tìm người dự')
        await qa.expect(box).toBeVisible({ timeout: 15_000 })
        for (const person of [u.chair, u.member]) {
          await box.fill(person.email)
          await qa.page.getByRole('listbox', { name: 'Người có thể mời' }).getByRole('option').filter({ hasText: person.name }).first().click()
          await qa.expect(qa.page.getByRole('list', { name: 'Người dự đã chọn' })).toContainText(person.name)
        }
        await press(qa, qa.page.getByRole('button', { name: 'Tìm giờ', exact: true }))
        const chip = qa.page.locator('.find-chip').first()
        await qa.expect(chip).toBeVisible({ timeout: 30_000 })
        await press(qa, chip)
        await qa.expect(qa.page.getByRole('list', { name: 'Ai rảnh ở khung này' })).toBeVisible()
        await settled(qa)
        await qa.shot('khung-gio-ranh')
        const when = await qa.page.locator('.find-detail-head b').innerText()
        await press(qa, qa.page.locator('.find-detail-head').getByRole('button', { name: 'Tạo nháp' }))
        const dlg = qa.page.getByRole('dialog').last()
        await qa.expect(dlg.getByText('Giờ theo khung đã chọn')).toBeVisible()
        const title = qa.name(`R1 Họp từ khung giờ rảnh ${rand()}`)
        await dlg.locator('[data-field="title"] input').fill(title)
        const roleOf = dlg.getByRole('button', { name: new RegExp(`Vai trò của ${u.chair.name}`) }).or(dlg.getByLabel(`Vai trò của ${u.chair.name}`)).first()
        await press(qa, roleOf)
        await press(qa, qa.page.getByRole('option', { name: /Chủ toạ/ }).first())
        await settled(qa)
        await qa.shot('hop-tao-nhap')
        await press(qa, dlg.getByRole('button', { name: 'Tạo nháp' }))
        await qa.expect(qa.page.locator('.toast-stack')).toContainText(/tạo|nháp/i, { timeout: 15_000 })
        const list = (await as(qa, 'secretary').get(`/api/meetings?q=${encodeURIComponent(title)}&pageSize=50`)).body
        const m = (list.items ?? list).find((x) => x.title === title)
        c.fact('the draft exists', !!m && m.status === 'Draft', JSON.stringify(m ?? list).slice(0, 300))
        if (m) {
          const full = (await as(qa, 'secretary').get(`/api/meetings/${m.id}`)).body
          const parts = (await as(qa, 'secretary').get(`/api/meetings/${m.id}/participants?pageSize=100`)).body
          const rowsOf = parts.items ?? parts.participants ?? parts.rows ?? []
          const roleOfUser = (id) => rowsOf.find((x) => x.userId === id)?.role
          c.fact('Chủ toạ', roleOfUser(u.chair.id) === 'Chair', JSON.stringify(parts).slice(0, 300))
          c.fact('Thư ký', roleOfUser(u.secretary.id) === 'Secretary')
          c.fact('Thành viên', roleOfUser(u.member.id) === 'Member')
          qa.note(`Khung đã chọn: ${when}; bản nháp ${full.plannedStartTime ?? full.meeting?.plannedStartTime}`)
          await qa.goto(`/mgmt/meetings/${m.id}`)
          await qa.expect(qa.page.getByRole('heading', { name: title })).toBeVisible({ timeout: 15_000 })
          await settled(qa)
          await qa.shot('ban-nhap-tu-khung-gio')
        }
        c.done()
      },
    },
    {
      id: 'SYS_WF03_TC08',
      role: 'secretary',
      title: 'Bắt đầu họp gửi email "Cuộc họp đã bắt đầu" cho từng thành viên một lần (SYS_WF03_TC08)',
      steps: ['Tạo cuộc họp có Thành viên B, C (email nhận được), công bố, Chủ toạ bắt đầu', 'Mở Mailpit'],
      expected: 'B và C mỗi người đúng một email "Cuộc họp đã bắt đầu: <tên>", chào đúng tên, có giờ bắt đầu, địa điểm và nút "Xem cuộc họp".',
      async run(qa) {
        const c = checker(qa)
        const b = await mailablePerson(qa, 'thanh-vien-b')
        const cc = await mailablePerson(qa, 'thanh-vien-c')
        const m = await meetingAt(qa, 'InProgress', 'bắt đầu gửi email', 'Normal', [b, cc])
        const subject = `Cuộc họp đã bắt đầu: ${m.title}`
        for (const p of [b, cc]) {
          const hits = await until(async () => (await mailpit(p.email)).filter((x) => x.subject === subject), 120_000)
          c.fact(`${p.name}: one start email`, hits.length === 1, `${hits.length} email(s)`)
          if (!hits.length) continue
          const text = await mailText(hits[0].id)
          c.fact(`${p.name}: greeted by name`, text.includes(p.name), text.slice(0, 200))
          c.fact(`${p.name}: place`, text.includes('Phòng họp QA'))
          c.fact(`${p.name}: "Xem cuộc họp"`, text.includes('Xem cuộc họp'))
          c.fact(`${p.name}: links the meeting`, text.includes(`/mgmt/meetings/${m.id}`))
          // The runner blocks other origins: show the mail as Mailpit returned it.
          await qa.page.setContent(`<meta charset="utf-8"><body style="font:15px sans-serif;padding:24px"><h3>To: ${p.email}</h3><h2>${hits[0].subject}</h2><pre style="white-space:pre-wrap">${text.replace(/</g, '&lt;')}</pre></body>`)
          await qa.shot(`email-bat-dau-${p === b ? 'b' : 'c'}`)
        }
        await wait(10_000)
        for (const p of [b, cc]) c.fact(`${p.name}: still one`, (await mailpit(p.email)).filter((x) => x.subject === subject).length === 1)
        for (const p of [b, cc]) await as(qa, 'admin').put(`/api/users/${p.id}/status`, { isActive: false })
        c.done()
      },
    },
    {
      id: 'SYS_WF04_TC10',
      role: 'member',
      title: 'Nghe bản ghi cuộc họp Mật được ghi nhật ký mỗi người một lần (SYS_WF04_TC10)',
      steps: ['= REC_FT10 trên cuộc họp Mật đã kết thúc và một cuộc họp Thường'],
      expected: 'Cả hai phát được; đúng một dòng cho Thành viên, một cho Chủ toạ; cuộc họp Thường không có dòng.',
      run: (qa) => runUi(qa, 'REC_FT10'),
    },
    {
      id: 'SYS_WF04_TC11',
      role: 'admin',
      title: 'Hồ sơ đầu vào AI của dự thảo; Thư ký gọi API thì 403 (SYS_WF04_TC11)',
      steps: ['= RBAC_FT27', 'Lần gọi cuối là "Viết mục I và III"', 'Thư ký gọi GET /api/audit-log/<id>/ai-input'],
      expected: 'Dòng ghi Thư ký; tấm có cuộc họp, chương trình, lời thoại, tài liệu, biểu quyết và từng lần gọi; lần cuối "Viết mục I và III"; Thư ký nhận 403.',
      async run(qa) {
        await runUi(qa, 'RBAC_FT27')
        const sheet = qa.page.getByRole('dialog', { name: 'Hồ sơ đầu vào AI' })
        await qa.expect(sheet.locator('summary').last()).toContainText('Viết mục I và III')
        const row = (await auditRows(qa, 'summary.requested'))[0]
        const res = await as(qa, 'secretary').get(`/api/audit-log/${row.id}/ai-input`)
        qa.expect(res.status, 'Secretary reads the AI input').toBe(403)
        qa.note(`Thư ký gọi /api/audit-log/${row.id}/ai-input: HTTP ${res.status}`)
      },
    },
    {
      id: 'SYS_WF06_TC05',
      role: 'admin',
      title: 'Quản trị đồng ý thay người chưa dùng Voice ID khi thu hộ (SYS_WF06_TC05)',
      steps: ['= TRANS_FT65 (hộp thu, điều khoản, thu, thông báo)', 'Nhật ký: "Đồng ý Voice ID" do Quản trị làm thay', 'Người đó mở "Giọng nói của tôi"'],
      expected: 'Đồng ý chờ người đó xác nhận; nhật ký có "Đồng ý Voice ID" người làm là Quản trị; thông báo hỏi xác nhận trước 30 ngày; mẫu ở "Người khác thu hộ".',
      async run(qa) {
        const u = await users(qa)
        const c = checker(qa)
        const p = await freshPerson(qa, 'sys-tc05')
        STATE.tc05 = p
        let dialog = await openCollection(qa, p)
        await qa.expect(dialog.getByText('Người này chưa dùng Voice ID. Khi thu, đọc điều khoản cho họ và xác nhận họ đồng ý.')).toBeVisible()
        await qa.expect(dialog.getByRole('button', { name: 'Thu', exact: true })).toBeVisible()
        await qa.shot('chua-dung-voice-id')
        await qa.page.keyboard.press('Escape')
        await collectFor(qa, p)
        dialog = await openCollection(qa, p)
        await qa.expect(dialog.getByText('Chờ người này tự xác nhận đồng ý; giọng mẫu đã được dùng, quá hạn chưa xác nhận thì bị xoá.')).toBeVisible()
        await qa.shot('cho-xac-nhan')
        const granted = (await auditRows(qa, 'voice.consent_granted')).filter((r) => JSON.stringify(r).includes(p.id))
        c.fact('"Đồng ý Voice ID" made by the Administrator', granted.length === 1 && granted[0].actor?.id === u.admin.id, JSON.stringify(granted[0] ?? null).slice(0, 300))
        const note = (await notificationsOf(qa, p.email)).map((x) => x.body ?? '').join('\n')
        c.fact('asks to confirm before a date', /trước ngày \d{2}\/\d{2}\/\d{4}/.test(note) && note.includes('Giọng mẫu được dùng ngay'), note.slice(0, 300))
        const v = await voiceOf(qa, p)
        c.fact('Voice ID on, waiting', v.consent?.awaitsConfirmation === true)
        c.fact('the sample under "Người khác thu hộ"', v.proxy.samples.length === 1)
        await landAs(qa, p, '/mgmt/my-voice')
        await press(qa, confirmDialog(qa).getByRole('button', { name: 'Để sau' }))
        await openMyVoice(qa)
        await settled(qa)
        await qa.shot('giong-noi-cua-toi-cho-xac-nhan')
        c.done()
      },
    },
    {
      id: 'SYS_WF06_TC06',
      role: 'admin',
      title: 'Người được thu hộ xác nhận; người thứ hai từ chối (SYS_WF06_TC06)',
      steps: ['Người của TC05 đăng nhập, "Xác nhận đồng ý"', 'Quản trị thu hộ người thứ hai; người đó "Từ chối và xoá"', 'Quản trị xem nhật ký và hộp thu hộ của người thứ hai'],
      expected: 'Hộp xác nhận nêu Quản trị, số mẫu, hạn 30 ngày; xác nhận giữ mẫu; từ chối xoá mẫu; nhật ký có xác nhận và rút; không thu được người thứ hai nữa.',
      async run(qa) {
        const u = await users(qa)
        const c = checker(qa)
        const p1 = STATE.tc05 ?? (await freshPerson(qa, 'sys-tc06a'))
        if (!STATE.tc05) await collectFor(qa, p1)
        try {
          const d1 = await landAs(qa, p1, '/')
          await qa.expect(d1).toBeVisible({ timeout: 15_000 })
          await qa.expect(d1.getByText(`${u.admin.name} đã thu 1 giọng mẫu của bạn`, { exact: false })).toBeVisible()
          await qa.shot('hop-xac-nhan')
          await press(qa, d1.getByRole('button', { name: 'Xác nhận đồng ý' }))
          await qa.expect(toast(qa, 'Đã xác nhận đồng ý Voice ID. Giọng mẫu của bạn được dùng để nhận ra bạn.')).toBeVisible({ timeout: 15_000 })
          const v1 = await voiceOf(qa, p1)
          c.fact('p1 confirmed, sample kept', !v1.consent?.awaitsConfirmation && v1.proxy.samples.length === 1)
          const p2 = await freshPerson(qa, 'sys-tc06b')
          try {
            await collectFor(qa, p2)
            const d2 = await landAs(qa, p2, '/')
            await qa.expect(d2).toBeVisible({ timeout: 15_000 })
            await press(qa, d2.getByRole('button', { name: 'Từ chối và xoá' }))
            await qa.expect(toast(qa, 'Đã từ chối Voice ID và xoá toàn bộ giọng mẫu người khác thu hộ bạn.')).toBeVisible({ timeout: 15_000 })
            await qa.shot('tu-choi')
            const v2 = await voiceOf(qa, p2)
            c.fact('p2 off, no sample', v2.consent === null && v2.samples.length + v2.proxy.samples.length === 0)
            const confirmed = (await auditRows(qa, 'voice.consent_confirmed')).filter((r) => JSON.stringify(r).includes(p1.id))
            const withdrawn = (await auditRows(qa, 'voice.consent_withdrawn')).filter((r) => JSON.stringify(r).includes(p2.id))
            c.fact('confirmation logged, naming the collector', confirmed.length === 1 && JSON.stringify(confirmed[0]).includes(u.admin.id), JSON.stringify(confirmed[0] ?? null).slice(0, 300))
            c.fact('refusal logged', withdrawn.length >= 1)
            await qa.signIn('admin')
            await openAuditEntry(qa, 'Xác nhận đồng ý Voice ID thu hộ', '')
            await settled(qa)
            await qa.shot('nhat-ky-xac-nhan')
            await qa.page.keyboard.press('Escape')
            const dialog = await openCollection(qa, p2)
            await qa.expect(dialog.getByText('Người này cần tự đồng ý điều khoản Voice ID mới ở trang Giọng nói của tôi.')).toBeVisible()
            await qa.expect(dialog.getByRole('button', { name: 'Thu', exact: true })).toHaveCount(0)
            await qa.shot('khong-thu-duoc-nguoi-thu-hai')
          } finally {
            await retire(qa, p2)
          }
        } finally {
          await retire(qa, p1)
        }
        c.done()
      },
    },
    {
      id: 'SYS_WF06_TC07',
      role: 'admin',
      title: 'Đồng ý thu hộ không xác nhận thì hết hiệu lực; giọng mẫu hết hạn (SYS_WF06_TC07)',
      steps: [
        'Thu hộ người dự một cuộc họp, không trả lời; chuyển chữ bản ghi có giọng người đó',
        'Lùi ngày đồng ý 31 ngày, chờ job; đọc lời thoại, thông báo, nhật ký',
        'Người đã xác nhận: lùi ngày mẫu tới còn 10 ngày, rồi quá 6 tháng; đọc thông báo và "Giọng nói của tôi"',
      ],
      expected: 'Mẫu lưu, đồng ý chờ; lời của người đó mang tên họ ngay; quá hạn thì mẫu và tên máy gán bị xoá, thông báo "Giọng mẫu thu hộ đã bị xoá" mở /mgmt/my-voice, nhật ký lý do "unconfirmed"; một thông báo "sắp hết hạn", rồi "đã hết hạn", mẫu mất, Voice ID vẫn bật.',
      async run(qa) {
        const c = checker(qa)
        const enrol = join(AUDIO_DIR, 'enrol2x2.wav')
        if (!existsSync(enrol)) qa.inconclusive(`Thiếu ${enrol} (ghép enrol2.wav của plans/fe-10.mjs hai lần bằng ffmpeg).`)
        const p = await freshPerson(qa, 'sys-tc07a')
        const p2 = await freshPerson(qa, 'sys-tc07b')
        try {
          // The person's on-behalf sample: the pitched-down reading, the second voice of meeting.wav.
          const form = new FormData()
          form.append('file', new File([readFileSync(enrol)], 'thu-ho.wav', { type: 'audio/wav' }))
          form.append('personAgreed', 'true')
          const added = await as(qa, 'admin').form(`/api/users/${p.id}/voice-collection/samples`, form)
          qa.expectStatus(added, 201)
          c.fact('consent waits', (await voiceOf(qa, p)).consent?.awaitsConfirmation === true)
          const m = await meetingAt(qa, 'Ended', 'Voice ID thu hộ', 'Normal', [p])
          const recordingId = await recordAndTranscribe(qa, m.id, 'qa-r1-voice-thu-ho.wav')
          const rec = recordingId ?? (await as(qa, 'secretary').get(`/api/meetings/${m.id}/recordings`)).body.items?.[0]?.id
          const t = (await as(qa, 'secretary').get(`/api/recordings/${rec}/transcript`)).body
          const named = t.speakers.find((s) => s.assignedUserId === p.id || s.suggestedUserId === p.id)
          qa.note(`Người nói sau chuyển chữ: ${JSON.stringify(t.speakers.map((s) => [s.label, s.assignedName, s.autoAssigned, s.suggestedName]))}`)
          c.fact('the person is named or suggested at once (ADR-0110)', !!named, JSON.stringify(t.speakers).slice(0, 400))
          // Lapse: the consent is 31 days old; the job runs every minute.
          psql(`UPDATE voice_consents SET granted_at = now() - interval '31 days' WHERE user_id = '${p.id}' AND withdrawn_at IS NULL`)
          const gone = await until(async () => (await voiceOf(qa, p)).consent === null, 180_000)
          c.fact('the consent lapsed', !!gone)
          const v = await voiceOf(qa, p)
          c.fact('no sample left', v.samples.length + v.proxy.samples.length === 0)
          const t2 = (await as(qa, 'secretary').get(`/api/recordings/${rec}/transcript`)).body
          c.fact('no machine-filled name or suggestion of the person', t2.speakers.every((s) => s.suggestedUserId !== p.id && !(s.assignedUserId === p.id && s.autoAssigned)))
          const lapsed = (await notificationsOf(qa, p.email)).find((x) => x.title === 'Giọng mẫu thu hộ đã bị xoá')
          c.fact('notification "Giọng mẫu thu hộ đã bị xoá"', !!lapsed, JSON.stringify((await notificationsOf(qa, p.email)).map((x) => x.title)))
          const ended = (await auditRows(qa, 'voice.consent_withdrawn')).filter((r) => JSON.stringify(r).includes(p.id))
          c.fact('logged with reason "unconfirmed"', ended.some((r) => JSON.stringify(r.details ?? '').includes('unconfirmed')), JSON.stringify(ended[0] ?? null).slice(0, 300))
          await qa.signIn(p.email)
          await qa.goto('/mgmt/my-voice')
          await qa.page.getByRole('button', { name: /Thông báo/ }).first().click().catch(() => undefined)
          const item = qa.page.getByText('Giọng mẫu thu hộ đã bị xoá').first()
          if (await item.isVisible().catch(() => false)) {
            await qa.shot('thong-bao-het-hieu-luc')
            await item.click()
            await qa.expect(qa.page).toHaveURL(/\/mgmt\/my-voice/)
          }
          await openMyVoice(qa)
          await settled(qa)
          await qa.shot('giong-noi-sau-het-hieu-luc')
          // Expiry: a confirmed person's sample reaches 10 days before 6 months, then 6 months and a day.
          await collectFor(qa, p2)
          qa.expectStatus(await as(qa, p2.email).post('/api/me/voice/confirmation', { noticeVersion: (await voiceOf(qa, p2)).noticeVersion }), 200)
          psql(`UPDATE voice_samples SET created_at = now() - interval '6 months' + interval '10 days' WHERE user_id = '${p2.id}'`)
          const warned = await until(async () => (await notificationsOf(qa, p2.email)).filter((x) => x.title === 'Giọng mẫu Voice ID sắp hết hạn').length, 180_000)
          c.fact('one "sắp hết hạn"', warned === 1, `${warned}`)
          await wait(70_000)
          c.fact('still one warning after another run', (await notificationsOf(qa, p2.email)).filter((x) => x.title === 'Giọng mẫu Voice ID sắp hết hạn').length === 1)
          psql(`UPDATE voice_samples SET created_at = now() - interval '6 months 1 day' WHERE user_id = '${p2.id}'`)
          const expired = await until(async () => (await notificationsOf(qa, p2.email)).some((x) => x.title === 'Giọng mẫu Voice ID đã hết hạn'), 180_000)
          c.fact('"đã hết hạn"', !!expired)
          const v2 = await voiceOf(qa, p2)
          c.fact('sample gone, Voice ID still on', v2.samples.length + v2.proxy.samples.length === 0 && v2.consent !== null, JSON.stringify(v2.consent))
          await qa.signIn(p2.email)
          await openMyVoice(qa)
          await settled(qa)
          await qa.shot('giong-noi-sau-het-han')
        } finally {
          await retire(qa, p)
          await retire(qa, p2)
        }
        c.done()
      },
    },
    {
      id: 'SYS_WF08_TC05',
      role: 'secretary',
      title: 'Sổ XLSX: kho riêng, gắn vào cuộc họp từ "Kho", Thành viên xem từng sheet (SYS_WF08_TC05)',
      steps: ['Tải "Số liệu quý 3.xlsx" vào kho riêng', 'Gắn vào cuộc họp đã công bố từ "Từ kho của tôi"', 'Thành viên mở ở tab Tài liệu, đổi sheet'],
      expected: 'Có nhãn XLSX, lọc được; vào nhóm tài liệu chung; trình xem có lưới mỗi sheet một tab.',
      async run(qa) {
        const name = `[QA] R1 Số liệu quý 3 ${rand()}.xlsx`
        const up = await upload(qa, 'secretary', '/api/documents/upload', [fileOf(name, XLSX, QUARTER)])
        qa.expectStatus(up, 201)
        await qa.goto('/mgmt/documents?type=xlsx')
        await qa.expect(qa.page.locator('table.library-table tbody tr').filter({ hasText: name.replace('.xlsx', '') })).toBeVisible({ timeout: 15_000 })
        await qa.shot('kho-loc-xlsx')
        const m = await meetingAt(qa, 'Published', 'XLSX từ kho')
        await qa.goto(`/mgmt/meetings/${m.id}?tab=documents`)
        await press(qa, qa.page.getByRole('button', { name: 'Thêm tài liệu chung' }))
        const dlg = qa.page.getByRole('dialog').last()
        await press(qa, dlg.getByRole('radio', { name: /Từ kho của tôi|Kho/ }).or(dlg.getByRole('button', { name: /Từ kho của tôi/ })).first())
        await dlg.getByRole('checkbox', { name: new RegExp(name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')) }).or(dlg.locator('li').filter({ hasText: name }).getByRole('checkbox')).first().check()
        await qa.shot('chon-tu-kho')
        await press(qa, dlg.getByRole('button', { name: /^Thêm \d* ?tài liệu/ }))
        await qa.expect(qa.page.locator('.documents-card').getByText(name)).toBeVisible({ timeout: 20_000 })
        await qa.shot('vao-nhom-chung')
        const docs = (await as(qa, 'member').get(`/api/meetings/${m.id}/documents`)).body
        const doc = docs.general.find((d) => d.fileName === name)
        qa.expect(doc, 'the workbook in the general group').toBeTruthy()
        await qa.signIn('member')
        await qa.goto(`/mgmt/meetings/${m.id}/documents/${doc.id}`)
        const tabs = qa.page.getByRole('tablist', { name: 'Trang tính' })
        await qa.expect(tabs).toBeVisible({ timeout: 20_000 })
        await press(qa, tabs.getByRole('tab', { name: 'Chi tiết' }))
        await qa.expect(qa.page.locator('table.xlsx-table').getByText('Thiết bị')).toBeVisible()
        await settled(qa)
        await qa.shot('thanh-vien-xem-sheet')
      },
    },
    {
      id: 'SYS_WF08_TC06',
      role: 'member',
      title: 'Bản tải về PDF, DOCX, XLSX mang watermark người tải; khách mang tên được mời (SYS_WF08_TC06)',
      steps: ['= DOC_FT50 (watermark trên màn hình)', '= DOC_FT51 (DOCX, XLSX tải về) và tải PDF', '= DOC_FT53 (khách mời)'],
      expected: 'Mỗi bản tải về giữ tên tệp và mang dòng watermark; bản của khách mang tên và email được mời; trình xem hiện cùng dòng.',
      async run(qa) {
        await runUi(qa, 'DOC_FT50')
        await runUi(qa, 'DOC_FT51')
        // The PDF of the same meeting: a stamped copy, original name, same page count.
        const viewer = qa.page
        const meeting = await docMeeting(qa)
        const docs = (await as(qa, 'member').get(`/api/meetings/${meeting.id}/documents`)).body.general
        const pdf = docs.find((d) => d.fileName.endsWith('Báo cáo.pdf'))
        await qa.goto(`/mgmt/meetings/${meeting.id}/documents/${pdf.id}`)
        const btn = viewer.getByRole('button', { name: /Tải về/ }).first()
        await qa.expect(btn).toBeVisible({ timeout: 20_000 })
        const [download] = await Promise.all([viewer.waitForEvent('download'), press(qa, btn)])
        qa.expect(download.suggestedFilename()).toBe(pdf.fileName)
        const bytes = readFileSync(await download.path())
        qa.expect(bytes.subarray(0, 5).toString('latin1')).toBe('%PDF-')
        qa.expect(bytes.equals(makePdf(2, 'QA R1 bao cao')), 'the PDF download is the unstamped original').toBe(false)
        await qa.shot('tai-ve-pdf')
        await runUi(qa, 'DOC_FT53')
      },
    },
    {
      id: 'SYS_WF08_TC07',
      role: 'member',
      title: 'Cuộc họp Nội bộ: Thành viên tải được và có nhật ký; khách chỉ xem (SYS_WF08_TC07)',
      steps: ['Thành viên tải PDF của cuộc họp Nội bộ', 'Khách mời mở PDF, thử "Tải về"', 'Quản trị lọc "Tải về tài liệu cuộc họp Nội bộ"'],
      expected: 'Thành viên lưu bản có watermark; khách xem được, tải về bị chặn MSG485; một dòng cho lần tải của Thành viên kèm cuộc họp, tên tệp, dòng watermark; xem không ghi dòng.',
      async run(qa) {
        const u = await users(qa)
        const c = checker(qa)
        const m = await meetingAt(qa, 'Published', 'tài liệu Nội bộ', 'Internal')
        const up = await upload(qa, 'secretary', `/api/meetings/${m.id}/documents/upload`, [fileOf('[QA] R1 Nội bộ.pdf', PDF, makePdf(2, 'QA R1 noi bo'))])
        qa.expectStatus(up, 201)
        const doc = up.body.documents[0]
        await qa.goto(`/mgmt/meetings/${m.id}/documents/${doc.id}`)
        const btn = qa.page.getByRole('button', { name: /Tải về/ }).first()
        await qa.expect(btn).toBeVisible({ timeout: 20_000 })
        const [download] = await Promise.all([qa.page.waitForEvent('download'), press(qa, btn)])
        c.fact('stamped copy', !readFileSync(await download.path()).equals(makePdf(2, 'QA R1 noi bo')))
        await qa.shot('thanh-vien-tai-noi-bo')
        const rows = (await auditRows(qa, 'document.downloaded')).filter((r) => JSON.stringify(r).includes(doc.id) || JSON.stringify(r).includes(m.id))
        c.fact('one row for the Member download', rows.length === 1 && rows[0].actor?.id === u.member.id, `${rows.length}`)
        const d = JSON.stringify(rows[0]?.details ?? '')
        c.fact('details carry the file and the watermark line', d.includes('Nội bộ.pdf') && d.includes(u.member.email), d.slice(0, 300))
        // The guest: views, cannot download.
        const tag = rand()
        const guest = { name: `[QA] R1 Khách Nội bộ ${tag}`, email: `qa-r1-khach-nb-${tag}@example.test` }
        const link = await inviteGuest(qa, m.id, guest.name, guest.email)
        await qa.goto('/login')
        await qa.page.evaluate(() => { localStorage.clear(); sessionStorage.clear() })
        const invitationId = await verifyGuest(qa, link, guest.email, guest.name)
        await qa.goto(`/guest/${invitationId}/documents/${doc.id}`)
        await qa.expect(qa.page.locator('.viewer-watermark')).toBeVisible({ timeout: 20_000 })
        const gbtn = qa.page.getByRole('button', { name: /Tải về/ })
        if (await gbtn.count()) {
          await press(qa, gbtn.first())
          await qa.expect(toast(qa, 'Khách mời chỉ được xem trực tuyến, không được tải tài liệu của cuộc họp Nội bộ.')).toBeVisible({ timeout: 15_000 })
        } else {
          qa.note('Trình xem của khách không có "Tải về" (chỉ xem trực tuyến).')
        }
        await settled(qa)
        await qa.shot('khach-chi-xem')
        const after = (await auditRows(qa, 'document.downloaded')).filter((r) => JSON.stringify(r).includes(doc.id) || JSON.stringify(r).includes(m.id))
        c.fact('viewing wrote no download row', after.length === 1, `${after.length}`)
        await qa.signIn('admin')
        await openAuditEntry(qa, 'Tải về tài liệu cuộc họp Nội bộ', '')
        await settled(qa)
        await qa.shot('nhat-ky-tai-noi-bo')
        c.done()
      },
    },
    {
      id: 'SYS_WF08_TC08',
      role: 'member',
      title: 'Cuộc họp Mật: xem tệp lưu dưới lớp watermark của trình xem, mỗi lần xem một dòng nhật ký (SYS_WF08_TC08)',
      steps: ['= DOC_FT52', 'Mở lại PDF; Quản trị lọc "Xem tài liệu cuộc họp Mật"'],
      expected: 'Trang như tệp lưu, có lớp chữ của Thành viên, không có "Tải về"; một dòng mỗi lần xem, không kèm dòng watermark (ADR-0111).',
      async run(qa) {
        const u = await users(qa)
        await runUi(qa, 'DOC_FT52')
        await qa.expect(qa.page.getByRole('button', { name: /Tải về/ })).toHaveCount(0)
        const count = async () => (await auditRows(qa, 'document.viewed')).filter((r) => r.actor?.id === u.member.id).length
        const before = await count()
        await qa.page.reload()
        await qa.expect(qa.page.getByText('Chỉ xem trực tuyến').first()).toBeVisible({ timeout: 20_000 })
        await qa.page.waitForTimeout(2000)
        const after = await count()
        qa.note(`Dòng "Xem tài liệu cuộc họp Mật" của Thành viên: ${before} → ${after}`)
        qa.expect(after, 'a second view writes a row').toBeGreaterThan(before)
        qa.expect((await auditRows(qa, 'document.viewed'))[0].details?.watermark ?? null, 'no stamped line').toBeNull()
      },
    },
  ],
}
