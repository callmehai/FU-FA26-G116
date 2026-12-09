// Report 5.5 Acceptance Test — UAT-01 to UAT-08 (scripts/test_reports/manual_cases.py, the UAT block).
// Runs on the shared test server (--base https://app.trustcabinet.workspace-hub.space) with disposable data only:
// every account it makes is on @trustcabinet.local (never mailed) and named "UAT <date> …", every meeting is titled
// "UAT <date> …", and the seed accounts are never changed (the seed admin only acts as the administrator).
//
// The criteria run in order and share records through a state file in tests/qa/out/UAT/, so one criterion can be
// re-run with --only after the others. The server has no Mailpit, so the email steps (UAT-04 invitation, UAT-07
// reset) need a real inbox: set UAT_MAILBOX=name@gmail.com and they use plus-addresses on it (name+<key>inv@…),
// read by hand. Without it those accounts stay on @trustcabinet.local, which the server never mails.

import { chromium } from '@playwright/test'
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'
import {
  PASSWORD,
  bell,
  client,
  dialog,
  expectStatusChip,
  noRawCodes,
  noSidewaysScroll,
  notifRows,
  openBell,
  person,
  secondBrowser,
  settled,
  shotOf,
  closeSeconds,
  toast,
  unread,
} from './sys-lib.mjs'

const here = dirname(fileURLToPath(import.meta.url))
const STATE_FILE = join(here, '..', 'out', 'UAT', 'state.json')
const TAG = process.env.UAT_TAG ?? 'UAT 09/12'
const KEY = process.env.UAT_KEY ?? 'uat0912'
const [MAIL_USER, MAIL_DOMAIN] = (process.env.UAT_MAILBOX ?? '').split('@')
const mailbox = (tag) => (MAIL_DOMAIN ? `${MAIL_USER}+${KEY}${tag}@${MAIL_DOMAIN}` : `${KEY}-${tag}@trustcabinet.local`)
const saved = existsSync(STATE_FILE) ? JSON.parse(readFileSync(STATE_FILE, 'utf8')) : {}
const state = saved
const save = () => {
  mkdirSync(dirname(STATE_FILE), { recursive: true })
  writeFileSync(STATE_FILE, JSON.stringify(state, null, 2))
}
const run = (state.run ??= Date.now().toString(36).slice(-4))

/** Disposable accounts the scenarios act as (created by SETUP, reused on a re-run). */
const USERS = {
  org: { email: `${KEY}-org@trustcabinet.local`, fullName: `${TAG} Người tổ chức`, role: 'Thành viên' },
  appr: { email: `${KEY}-appr@trustcabinet.local`, fullName: `${TAG} Người duyệt`, role: 'Phê duyệt viên' },
  part: { email: `${KEY}-part@trustcabinet.local`, fullName: `${TAG} Người dự họp`, role: 'Thành viên' },
  sec: { email: `${KEY}-sec@trustcabinet.local`, fullName: `${TAG} Thư ký`, role: 'Thành viên' },
  inv: { email: mailbox('inv'), fullName: `${TAG} Người nhận thư mời`, role: 'Thành viên' },
  rst: { email: mailbox('rst'), fullName: `${TAG} Đặt lại mật khẩu`, role: 'Thành viên' },
  out: { email: `${KEY}-out@trustcabinet.local`, fullName: `${TAG} Người ngoài`, role: 'Thành viên' },
  reset: { email: `${KEY}-reset@trustcabinet.local`, fullName: `${TAG} Quên mật khẩu`, role: 'Thành viên' },
}
const TITLE_A = `${TAG} Họp chuẩn bị ${Date.now().toString(36).slice(-4)}`
const TITLE_B = `${TAG} Họp bị từ chối ${run}`
const REASON = 'UAT: cần bổ sung tài liệu trước khi duyệt.'

const head = (page) => page.locator('.record-head')
const vnTime = (isoText) => new Date(Date.parse(isoText) + 7 * 3_600_000).toISOString().slice(11, 16)
const dayAhead = (n) => new Date(Date.now() + n * 86_400_000 + 7 * 3_600_000).toISOString().slice(0, 10)
const userRow = (page, email) => page.locator('tbody tr').filter({ has: page.locator('.cell-sub', { hasText: email }) })
const roleRow = (page, name) => page.locator('tbody tr').filter({ has: page.locator('td.cell-title', { hasText: name }) })
const notFound = (page) => page.getByRole('heading', { name: 'Không tìm thấy trang' })

async function pause(ms) {
  await new Promise((r) => setTimeout(r, ms))
}

async function signInOnScreen(page, email, password = PASSWORD) {
  await page.goto('/login')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Mật khẩu', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Đăng nhập bằng mật khẩu' }).click()
}

async function openMeeting(qa, page, id, title) {
  await page.goto(`/mgmt/meetings/${id}`)
  await page.waitForLoadState('networkidle', { timeout: 10_000 }).catch(() => undefined)
  await qa.expect(page.getByRole('heading', { level: 1, name: title })).toBeVisible({ timeout: 15_000 })
}

async function need(qa, key) {
  qa.expect(state[key], `${key} missing: run the earlier criteria first`).toBeTruthy()
}


/** The text of the Calendar list row holding `title` (re-located on each try: the list re-renders as it loads). */
async function calendarRowText(qa, p, title) {
  await p.goto('/calendar')
  await p.getByRole('button', { name: 'Danh sách', exact: true }).click()
  const item = () => p.locator('main').getByText(title).first()
  const shown = await item().waitFor({ timeout: 6000 }).then(() => true, () => false)
  if (!shown) await p.getByRole('button', { name: /sau$/ }).first().click()
  await qa.expect(item()).toBeVisible({ timeout: 10_000 })
  await p.waitForLoadState('networkidle').catch(() => undefined)
  let text = ''
  for (let i = 0; i < 5 && !text; i++) {
    text = await item()
      .evaluate((el) => {
        el.scrollIntoView({ block: 'center' })
        let n = el
        for (let k = 0; k < 6 && n.parentElement; k++) {
          n = n.parentElement
          if (/\d{2}:\d{2}/.test(n.innerText)) return n.innerText
        }
        return ''
      })
      .catch(() => '')
    if (!text) await pause(500)
  }
  return text
}

export default {
  ticket: 'UAT',
  title: 'Report 5.5 Acceptance Test UAT-01..UAT-08',
  devices: ['desktop'],
  criteria: [
    {
      id: 'SETUP',
      role: 'admin',
      title: 'Disposable accounts for the scenarios exist (API, precondition)',
      async run(qa) {
        const admin = await qa.api('admin')
        const roles = (await admin.get('/api/roles')).body
        const list = roles.items ?? roles
        state.users ??= {}
        for (const [k, u] of Object.entries(USERS)) {
          const found = (await admin.get(`/api/users?q=${encodeURIComponent(u.email)}&pageSize=10`)).body
          let row = (found.items ?? found).find((x) => x.email === u.email)
          if (!row) {
            const roleId = list.find((r) => r.name === u.role).id
            const res = await admin.post('/api/users', { fullName: u.fullName, email: u.email, password: PASSWORD, roleId })
            qa.expectStatus(res, 201)
            row = res.body.user
          }
          state.users[k] = { id: row.id, email: u.email, name: u.fullName }
        }
        save()
        qa.note(`Accounts: ${Object.values(state.users).map((u) => u.email).join(', ')}`)
      },
    },
    {
      id: 'UAT-01',
      role: 'admin',
      title: 'Administer user access: create user and role, assign capabilities, deactivate/reactivate, final administrator protected',
      async run(qa) {
        const attempt = Date.now().toString(36).slice(-4)
        const email = `${KEY}-new-${attempt}@trustcabinet.local`
        const fullName = `${TAG} Người dùng mới ${attempt}`
        const roleName = `${TAG} Vai trò kiểm thử ${attempt}`
        // 1. Create the account on the screen.
        await qa.goto(`/mgmt/admin/users?pageSize=100&q=${encodeURIComponent(KEY)}`)
        await qa.expect(qa.page.getByRole('heading', { name: 'Người dùng', exact: true })).toBeVisible()
        await qa.page.getByRole('button', { name: 'Tạo tài khoản' }).click()
        const form = dialog(qa.page, 'Tạo tài khoản')
        await form.getByLabel('Họ tên').fill(fullName)
        await form.getByRole('textbox', { name: /^Email/ }).fill(email)
        await form.getByLabel('Mật khẩu', { exact: true }).fill(PASSWORD)
        await settled(qa.page)
        await qa.shot('form-tao-tai-khoan')
        const created = qa.page.waitForResponse((r) => r.url().endsWith('/api/users') && r.request().method() === 'POST')
        await form.getByRole('button', { name: 'Tạo tài khoản' }).click()
        const res = await created
        qa.expect(res.status()).toBe(201)
        const userId = (await res.json()).user.id
        state.newUser = { id: userId, email, fullName }
        ;(state.created ??= []).push({ kind: 'user', id: userId, email, fullName })
        save()
        await qa.expect(toast(qa.page, 'Tạo tài khoản thành công.')).toBeVisible()
        await qa.shot('tai-khoan-moi')
        // 2. Create a role on the screen and give it one capability on the matrix.
        await qa.goto('/mgmt/admin/roles')
        await qa.page.getByRole('button', { name: 'Tạo vai trò' }).click()
        const rf = dialog(qa.page, 'Tạo vai trò')
        await rf.getByLabel('Tên vai trò').fill(roleName)
        await rf.getByLabel('Mô tả').fill('Vai trò tạm cho kiểm thử chấp nhận')
        await rf.getByRole('button', { name: 'Tạo vai trò' }).click()
        await qa.expect(toast(qa.page, 'Tạo vai trò thành công.')).toBeVisible()
        const admin = await qa.api('admin')
        const roles = (await admin.get('/api/roles')).body
        state.newRoleId = (roles.items ?? roles).find((r) => r.name === roleName).id
        ;(state.created ??= []).push({ kind: 'role', id: state.newRoleId, name: roleName })
        save()
        await qa.page.getByRole('tab', { name: /Ma trận phân quyền/ }).click()
        const box = qa.page.getByRole('checkbox', { name: `${roleName} — Tạo cuộc họp` })
        await box.scrollIntoViewIfNeeded()
        await box.check()
        await roleRow(qa.page, roleName).getByRole('button', { name: 'Lưu' }).click()
        await qa.expect(toast(qa.page, 'Cập nhật phân quyền thành công.')).toBeVisible()
        await settled(qa.page)
        await qa.shot('ma-tran-cap-tao-cuoc-hop')
        // 3. Assign the role to the account.
        await qa.goto(`/mgmt/admin/users?pageSize=100&q=${encodeURIComponent(email)}`)
        await userRow(qa.page, email).getByRole('button', { name: `Sửa tài khoản ${fullName}` }).click()
        const edit = dialog(qa.page, 'Sửa tài khoản')
        await edit.getByRole('button', { name: /^Vai trò:/ }).click()
        await qa.page.getByRole('listbox', { name: 'Vai trò' }).getByRole('option', { name: roleName, exact: true }).click()
        await edit.getByRole('button', { name: 'Lưu thay đổi' }).click()
        await qa.expect(toast(qa.page, 'Cập nhật tài khoản thành công.')).toBeVisible()
        await qa.expect(userRow(qa.page, email).getByText(roleName).filter({ visible: true })).toBeVisible()
        await qa.shot('gan-vai-tro')
        // 4. The user can do the permitted work and nothing more.
        const user = await secondBrowser(qa, email, { signIn: false })
        try {
          await signInOnScreen(user, email)
          await qa.expect(user).toHaveURL(/\/calendar/, { timeout: 15_000 })
          await user.goto('/mgmt/meetings')
          await qa.expect(user.getByRole('link', { name: 'Tạo cuộc họp' }).first()).toBeVisible()
          await settled(user)
          await shotOf(qa, user, 'nguoi-dung-co-nut-tao-cuoc-hop', 'user')
          await user.goto('/mgmt/admin/users')
          await qa.expect(notFound(user)).toBeVisible()
          await shotOf(qa, user, 'nguoi-dung-khong-vao-duoc-quan-tri', 'user')
          // 5. Deactivate: the open session ends and sign-in is refused.
          await qa.goto(`/mgmt/admin/users?pageSize=100&q=${encodeURIComponent(email)}`)
          await userRow(qa.page, email).getByRole('button', { name: `Vô hiệu hoá tài khoản ${fullName}` }).click()
          await dialog(qa.page, 'Vô hiệu hoá tài khoản').getByRole('button', { name: 'Vô hiệu hoá', exact: true }).click()
          await qa.expect(toast(qa.page, 'Đổi trạng thái tài khoản thành công.')).toBeVisible()
          await qa.expect(userRow(qa.page, email).getByText('Đã vô hiệu hoá').filter({ visible: true })).toBeVisible()
          await qa.shot('da-vo-hieu-hoa')
          await user.goto('/mgmt/meetings')
          await qa.expect(user).toHaveURL(/\/login/, { timeout: 15_000 })
          await signInOnScreen(user, email)
          await qa.expect(user.getByRole('alert').first()).toContainText('Tài khoản không khả dụng')
          await shotOf(qa, user, 'dang-nhap-bi-tu-choi', 'user')
          // 6. Reactivate: sign-in works again.
          await userRow(qa.page, email).getByRole('button', { name: `Kích hoạt lại tài khoản ${fullName}` }).click()
          await dialog(qa.page, 'Kích hoạt lại tài khoản').getByRole('button', { name: 'Kích hoạt lại', exact: true }).click()
          await qa.expect(toast(qa.page, 'Đổi trạng thái tài khoản thành công.')).toBeVisible()
          await qa.shot('da-kich-hoat-lai')
          await signInOnScreen(user, email)
          // Signed in again it returns to the page the expired session was on (/mgmt/meetings), not to /login.
          await qa.expect(user).not.toHaveURL(/\/login/, { timeout: 15_000 })
          await qa.expect(user.getByRole('navigation', { name: 'Điều hướng chính' })).toBeVisible()
          await settled(user)
          await shotOf(qa, user, 'dang-nhap-lai-duoc', 'user')
        } finally {
          await closeSeconds(qa)
        }
        // 7. Administrator protection: the admin cannot deactivate their own account (UI offers no button, API refuses).
        const me = (await admin.get('/api/auth/me')).body
        await qa.goto(`/mgmt/admin/users?pageSize=100&q=${encodeURIComponent(me.email)}`)
        const selfRow = userRow(qa.page, me.email)
        await qa.expect(selfRow).toBeVisible()
        const selfButton = await selfRow.getByRole('button', { name: /^Vô hiệu hoá tài khoản/ }).count()
        await qa.shot('dong-cua-chinh-quan-tri')
        const self = await admin.put(`/api/users/${me.id}/status`, { isActive: false })
        qa.note(`Self-deactivation: button shown=${selfButton > 0}; PUT status → ${self.status} ${self.body?.code ?? ''}`)
        qa.expect(self.status, 'the administrator deactivated their own account').not.toBe(200)
        const still = (await admin.get('/api/auth/me')).body
        qa.expect(still.capabilities).toContain('AdminUsers')
        await noRawCodes(qa)
      },
    },
    {
      id: 'UAT-02',
      role: USERS.org.email,
      title: 'Prepare a meeting: create a Draft with schedule, location and content, edit it, find and reopen it',
      async run(qa) {
        const part = await person(qa, USERS.part.email)
        // Create through the form, opened on a day two days ahead.
        await qa.goto(`/mgmt/meetings?create=${dayAhead(2)}`)
        const form = dialog(qa.page, 'Tạo cuộc họp')
        await form.getByPlaceholder('Ví dụ: Giao ban tuần 40').fill(TITLE_A)
        await form.getByPlaceholder('Mục đích, nội dung chính dự kiến bàn…').fill('Rà soát kế hoạch quý I năm 2027 và phân công chuẩn bị tài liệu.')
        await form.locator('#meeting-start').fill('09:00')
        await form.locator('#meeting-start').press('Tab')
        await form.locator('#meeting-end').fill('10:00')
        await form.locator('#meeting-end').press('Tab')
        await form.getByPlaceholder('Ví dụ: Phòng họp A — Tầng 4').fill('Phòng họp UAT — Tầng 2')
        const search = form.getByRole('combobox', { name: 'Tìm người dự họp' })
        await search.click()
        await search.fill(part.email.split('@')[0])
        await qa.page.getByRole('option').filter({ hasText: part.email }).click()
        await form.getByPlaceholder('Ví dụ: Giao ban tuần 40').click()
        await settled(qa.page)
        await qa.shot('form-tao-cuoc-hop', { fullPage: true })
        await form.getByRole('button', { name: 'Tạo cuộc họp' }).click()
        await qa.expect(qa.page).toHaveURL(/\/mgmt\/meetings\/[0-9a-f-]{36}$/, { timeout: 15_000 })
        await qa.expect(toast(qa.page, 'Tạo cuộc họp thành công.')).toBeVisible()
        state.a = { id: qa.page.url().split('/').pop(), title: TITLE_A }
        save()
        await expectStatusChip(qa, qa.page, 'Nháp')
        await settled(qa.page)
        await qa.shot('chi-tiet-ban-nhap')
        // Edit: new end time and room.
        await head(qa.page).getByRole('link', { name: 'Chỉnh sửa' }).click()
        const edit = dialog(qa.page, 'Chỉnh sửa cuộc họp')
        await edit.locator('#meeting-end').fill('10:30')
        await edit.locator('#meeting-end').press('Tab')
        await edit.getByPlaceholder('Ví dụ: Phòng họp A — Tầng 4').fill('Phòng họp UAT — Tầng 3')
        await edit.getByRole('button', { name: 'Lưu thay đổi' }).click()
        await qa.expect(toast(qa.page, 'Cập nhật cuộc họp thành công.')).toBeVisible()
        await qa.shot('da-sua')
        // Find it in the list and reopen it; what was saved is still there.
        await qa.goto('/mgmt/meetings?status=all')
        const box = qa.page.getByRole('searchbox').or(qa.page.getByPlaceholder(/Tìm/)).first()
        await box.fill(TITLE_A)
        // The search box writes ?q= into the URL after a pause; a click before that is undone by it (noted as a defect).
        await qa.expect(qa.page).toHaveURL(/[?&]q=/, { timeout: 10_000 })
        await qa.page.waitForLoadState('networkidle').catch(() => undefined)
        const link = qa.page.locator('main').getByRole('link', { name: TITLE_A }).first()
        await qa.expect(link).toBeVisible({ timeout: 15_000 })
        await settled(qa.page)
        await qa.shot('tim-thay-trong-danh-sach')
        await link.click()
        await qa.expect(qa.page).toHaveURL(new RegExp(state.a.id), { timeout: 15_000 })
        await qa.expect(qa.page.getByRole('heading', { level: 1, name: TITLE_A })).toBeVisible({ timeout: 15_000 })
        await qa.page.reload()
        await qa.expect(qa.page.getByRole('heading', { level: 1, name: TITLE_A })).toBeVisible()
        await qa.expect(qa.page.locator('.record-facts').getByText('Phòng họp UAT — Tầng 3')).toBeVisible()
        await settled(qa.page)
        await qa.shot('mo-lai-sau-tai-lai', { fullPage: true })
        const m = (await (await client(qa, USERS.org.email)).get(`/api/meetings/${state.a.id}`)).body
        qa.note(`Saved: ${vnTime(m.plannedStartTime)}-${vnTime(m.plannedEndTime)} ${m.plannedStartTime.slice(0, 10)}, ${m.location}, "${m.description}"`)
        qa.expect(`${vnTime(m.plannedStartTime)}-${vnTime(m.plannedEndTime)}`).toBe('09:00-10:30')
        qa.expect(m.location).toBe('Phòng họp UAT — Tầng 3')
        qa.expect(m.description).toContain('Rà soát kế hoạch quý I')
        await noRawCodes(qa)
        await noSidewaysScroll(qa)
      },
    },
    {
      id: 'UAT-03',
      role: USERS.org.email,
      title: 'Review meeting requests: submit, approve one, reject another with a reason, both parties see the outcome',
      async run(qa) {
        await need(qa, 'a')
        const appr = await person(qa, USERS.appr.email)
        const part = await person(qa, USERS.part.email)
        const org = await client(qa, USERS.org.email)
        // Meeting B (precondition, API): a Draft by the same organizer, submitted to the same approver.
        if (!state.b) {
          const start = Date.parse(`${dayAhead(3)}T09:00:00+07:00`)
          const created = await org.post('/api/meetings', {
            title: TITLE_B,
            plannedStartTime: new Date(start).toISOString(),
            plannedEndTime: new Date(start + 3_600_000).toISOString(),
            mode: 'InPerson',
            location: 'Phòng họp UAT — Tầng 2',
            onlineLink: null,
            sensitivity: 'Normal',
            description: 'Cuộc họp kiểm thử chấp nhận sẽ bị từ chối.',
            participants: [{ userId: (await person(qa, USERS.org.email)).id, role: 'Chair' }, { userId: part.id, role: 'Member' }],
          })
          qa.expectStatus(created, 201)
          state.b = { id: created.body.meeting.id, title: TITLE_B }
          save()
          qa.expectStatus(await org.post(`/api/meetings/${state.b.id}/transitions`, { action: 'SubmitForApproval', assignedApproverId: appr.id }), 200)
        }
        // Submit meeting A on the screen.
        await openMeeting(qa, qa.page, state.a.id, state.a.title)
        await qa.page.getByRole('button', { name: 'Gửi duyệt', exact: true }).click()
        const sf = dialog(qa.page, 'Gửi duyệt cuộc họp')
        await sf.getByRole('button', { name: 'Chọn người duyệt' }).click()
        await qa.page.getByRole('option', { name: new RegExp(appr.name) }).click()
        await qa.shot('chon-nguoi-duyet')
        await sf.getByRole('button', { name: 'Gửi duyệt' }).click()
        await qa.expect(toast(qa.page, 'Đã gửi cuộc họp để duyệt.')).toBeVisible()
        await expectStatusChip(qa, qa.page, 'Chờ duyệt')
        await settled(qa.page)
        await qa.shot('da-gui-duyet')
        // Approver: approves A, rejects B with a reason.
        const ap = await secondBrowser(qa, USERS.appr.email)
        try {
          await ap.goto('/mgmt/meetings')
          await openBell(qa, ap)
          await qa.expect(notifRows(ap).filter({ hasText: state.a.title }).first()).toBeVisible({ timeout: 15_000 })
          await shotOf(qa, ap, 'nguoi-duyet-nhan-thong-bao', 'approver')
          await openMeeting(qa, ap, state.a.id, state.a.title)
          await ap.getByRole('button', { name: 'Duyệt', exact: true }).click()
          await dialog(ap, 'Duyệt cuộc họp').getByRole('button', { name: 'Duyệt', exact: true }).click()
          await qa.expect(toast(ap, 'Đã duyệt cuộc họp.')).toBeVisible()
          await qa.expect(ap.locator('.record-title').getByText('Đã duyệt', { exact: true })).toBeVisible()
          await settled(ap)
          await shotOf(qa, ap, 'da-duyet-a', 'approver')
          await openMeeting(qa, ap, state.b.id, state.b.title)
          await ap.getByRole('button', { name: 'Từ chối' }).click()
          const rf = dialog(ap, 'Từ chối cuộc họp')
          await rf.getByRole('textbox').fill(REASON)
          await shotOf(qa, ap, 'nhap-ly-do-tu-choi', 'approver')
          await rf.getByRole('button', { name: 'Từ chối' }).click()
          await qa.expect(toast(ap, 'Đã từ chối cuộc họp.')).toBeVisible()
          await qa.expect(ap.locator('.record-title').getByText('Bị từ chối', { exact: true })).toBeVisible()
          await settled(ap)
          await shotOf(qa, ap, 'da-tu-choi-b', 'approver')
        } finally {
          await closeSeconds(qa)
        }
        // Organizer: sees both outcomes and the reason, from the bell.
        await qa.goto('/mgmt/meetings')
        await openBell(qa, qa.page)
        await qa.expect(notifRows(qa.page).filter({ hasText: state.b.title }).first()).toBeVisible({ timeout: 15_000 })
        await qa.expect(notifRows(qa.page).filter({ hasText: state.a.title }).first()).toBeVisible()
        await qa.shot('nguoi-to-chuc-nhan-hai-ket-qua')
        await notifRows(qa.page).filter({ hasText: state.b.title }).first().click()
        await qa.expect(qa.page.getByRole('region', { name: 'Cuộc họp bị từ chối' }).getByText(REASON)).toBeVisible()
        await settled(qa.page)
        await qa.shot('ly-do-tu-choi', { fullPage: true })
        // History names the reviewer.
        const hb = (await org.get(`/api/meetings/${state.b.id}/history`)).body.items
        const ha = (await org.get(`/api/meetings/${state.a.id}/history`)).body.items
        const rej = hb.find((x) => x.resultingStatus === 'Rejected')
        const apr = ha.find((x) => x.resultingStatus === 'Approved')
        qa.note(`History A: ${ha.map((x) => `${x.resultingStatus} by ${x.actorName}`).join(' → ')} | B: ${hb.map((x) => `${x.resultingStatus} by ${x.actorName}`).join(' → ')}`)
        qa.expect(apr?.actorName).toBe(appr.name)
        qa.expect(rej?.actorName).toBe(appr.name)
        qa.expect(JSON.stringify(rej)).toContain(REASON)
        await openMeeting(qa, qa.page, state.a.id, state.a.title)
        await expectStatusChip(qa, qa.page, 'Đã duyệt')
        await qa.expect(qa.page.locator('main').getByText(appr.name).first()).toBeVisible()
        await settled(qa.page)
        await qa.shot('lich-su-co-nguoi-duyet', { fullPage: true })
        await noRawCodes(qa)
      },
    },
    {
      id: 'UAT-04',
      role: USERS.org.email,
      title: 'Receive correct invitation: publish; participant reads the notification, details and Calendar; ICS email',
      async run(qa) {
        await need(qa, 'a')
        // Precondition: publishing needs a Secretary (MSG137, seen on the first run). The organizer adds one on the
        // Thành phần tham dự tab.
        const sec = await person(qa, USERS.sec.email)
        const roster = (await (await client(qa, USERS.org.email)).get(`/api/meetings/${state.a.id}`)).body
        if (!(roster.secretaries ?? []).some((x) => x.userId === sec.id)) {
          await qa.goto(`/mgmt/meetings/${state.a.id}?tab=attendees`)
          const att = qa.page.getByRole('region', { name: 'Thành phần tham dự' })
          await qa.expect(att.locator('tbody tr').first()).toBeVisible()
          await att.getByRole('button', { name: 'Thêm người dự họp' }).click()
          const add = dialog(qa.page, 'Thêm thành phần tham dự')
          await add.getByLabel('Người dự họp').fill(sec.email)
          await add.locator('label.pick-row').filter({ hasText: sec.email }).getByRole('checkbox').click()
          await add.getByRole('radio', { name: 'Thư ký' }).check()
          await qa.shot('them-thu-ky')
          await add.getByRole('button', { name: 'Thêm 1 người' }).click()
          await qa.expect(toast(qa.page, 'Thêm thành phần tham dự thành công.')).toBeVisible()
          await qa.expect(att.locator('tbody tr').filter({ hasText: sec.name })).toContainText('Thư ký')
          await settled(qa.page)
          await qa.shot('da-them-thu-ky')
        }
        await openMeeting(qa, qa.page, state.a.id, state.a.title)
        if (!state.publishedAt) {
          await qa.page.getByRole('button', { name: 'Công bố', exact: true }).click()
          await dialog(qa.page, 'Công bố cuộc họp').getByRole('button', { name: 'Công bố', exact: true }).click()
          await qa.expect(toast(qa.page, 'Đã công bố cuộc họp.')).toBeVisible()
          state.publishedAt = new Date().toISOString()
          save()
        } else qa.note(`Published earlier in this UAT run at ${state.publishedAt}`)
        await expectStatusChip(qa, qa.page, 'Đã công bố')
        await settled(qa.page)
        await qa.shot('da-cong-bo')
        const m = (await (await client(qa, USERS.org.email)).get(`/api/meetings/${state.a.id}`)).body
        const time = `${vnTime(m.plannedStartTime)}`
        const p = await secondBrowser(qa, USERS.part.email)
        try {
          await p.goto('/calendar')
          await openBell(qa, p)
          const row = notifRows(p).filter({ hasText: state.a.title }).first()
          await qa.expect(row).toBeVisible({ timeout: 15_000 })
          await shotOf(qa, p, 'thong-bao-loi-moi', 'participant')
          await row.click()
          await qa.expect(p).toHaveURL(new RegExp(state.a.id))
          await qa.expect(p.getByRole('heading', { level: 1, name: state.a.title })).toBeVisible()
          const facts = p.locator('.record-facts')
          await qa.expect(facts.getByText('Phòng họp UAT — Tầng 3')).toBeVisible()
          await qa.expect(facts).toContainText(time)
          await settled(p)
          await shotOf(qa, p, 'chi-tiet-tu-thong-bao', 'participant')
          const rowText = await calendarRowText(qa, p, state.a.title)
          qa.note(`Calendar row: ${rowText.replace(/\s+/g, ' ').slice(0, 160)}`)
          qa.expect(rowText).toContain(time)
          await settled(p)
          await shotOf(qa, p, 'lich-co-cuoc-hop', 'participant')
          const notes = (await (await client(qa, USERS.part.email)).get('/api/notifications?pageSize=50')).body.items
          qa.note(`Participant notifications for A: ${notes.filter((n) => n.meetingId === state.a.id).map((n) => n.type).join(', ')}`)
        } finally {
          await closeSeconds(qa)
        }
        qa.inconclusive(
          'Notification, details and Calendar agree (time, room, title). The invitation email with its ICS file cannot be read: the server has no SMTP sandbox and its outbox is not reachable from the tester; accounts on @trustcabinet.local are never mailed.',
        )
      },
    },
    {
      id: 'UAT-05',
      role: USERS.org.email,
      title: 'Understand schedule change: reschedule; participant finds the new time through the notification and Calendar',
      async run(qa) {
        await need(qa, 'a')
        await openMeeting(qa, qa.page, state.a.id, state.a.title)
        await head(qa.page).getByRole('link', { name: 'Dời lịch' }).click()
        const form = dialog(qa.page, 'Dời lịch cuộc họp')
        await form.locator('#meeting-start').fill('14:00')
        await form.locator('#meeting-start').press('Tab')
        await form.locator('#meeting-end').fill('15:30')
        await form.locator('#meeting-end').press('Tab')
        await settled(qa.page)
        await qa.shot('form-doi-lich', { fullPage: true })
        await form.getByRole('button', { name: 'Lưu và thông báo' }).click()
        await qa.expect(toast(qa.page, 'Đã dời lịch cuộc họp. Người được mời sẽ nhận thông báo.')).toBeVisible()
        await settled(qa.page)
        await qa.shot('da-doi-lich')
        const m = (await (await client(qa, USERS.org.email)).get(`/api/meetings/${state.a.id}`)).body
        qa.expect(`${vnTime(m.plannedStartTime)}-${vnTime(m.plannedEndTime)}`).toBe('14:00-15:30')
        const p = await secondBrowser(qa, USERS.part.email)
        try {
          await p.goto('/calendar')
          await openBell(qa, p)
          const rows = notifRows(p).filter({ hasText: state.a.title })
          await qa.expect(rows.first()).toBeVisible({ timeout: 15_000 })
          const top = (await rows.first().innerText()).replace(/\s+/g, ' ')
          qa.note(`Newest notification for A: ${top}`)
          await shotOf(qa, p, 'thong-bao-doi-lich', 'participant')
          await rows.first().click()
          await qa.expect(p.getByRole('heading', { level: 1, name: state.a.title })).toBeVisible()
          const facts = p.locator('.record-facts')
          await qa.expect(facts).toContainText('14:00')
          const factsText = await facts.innerText()
          qa.note(`Detail facts: ${factsText.replace(/\s+/g, ' ').slice(0, 200)}`)
          qa.expect(factsText, 'the old start time is still shown on the detail').not.toContain('09:00')
          await settled(p)
          await shotOf(qa, p, 'chi-tiet-gio-moi', 'participant')
          const rowText = await calendarRowText(qa, p, state.a.title)
          qa.note(`Calendar row: ${rowText.replace(/\s+/g, ' ').slice(0, 160)}`)
          qa.expect(rowText).toContain('14:00')
          qa.expect(rowText).not.toContain('09:00')
          await settled(p)
          await shotOf(qa, p, 'lich-gio-moi', 'participant')
          const notes = (await (await client(qa, USERS.part.email)).get('/api/notifications?pageSize=50')).body.items
          qa.expect(notes.some((n) => n.meetingId === state.a.id && n.type === 'MeetingRescheduled'), 'no MeetingRescheduled notification').toBe(true)
        } finally {
          await closeSeconds(qa)
        }
      },
    },
    {
      id: 'UAT-06',
      role: USERS.part.email,
      title: 'Protect meeting information: participant sees the meeting, an outsider cannot find or open it, nor can the administrator',
      async run(qa) {
        await need(qa, 'a')
        await openMeeting(qa, qa.page, state.a.id, state.a.title)
        await settled(qa.page)
        await qa.shot('nguoi-du-hop-xem-duoc', { fullPage: true })
        const out = await secondBrowser(qa, USERS.out.email)
        try {
          await out.goto(`/mgmt/meetings?status=all&q=${encodeURIComponent(TAG)}`)
          await qa.expect(out.getByRole('heading', { name: 'Danh sách cuộc họp' })).toBeVisible()
          await out.waitForLoadState('networkidle').catch(() => undefined)
          await qa.expect(out.locator('main').getByText(state.a.title)).toHaveCount(0)
          await settled(out)
          await shotOf(qa, out, 'nguoi-ngoai-tim-khong-thay', 'outsider')
          await out.goto(`/mgmt/meetings/${state.a.id}`)
          await qa.expect(notFound(out)).toBeVisible({ timeout: 15_000 })
          await qa.expect(out.getByText(state.a.title)).toHaveCount(0)
          await shotOf(qa, out, 'nguoi-ngoai-mo-url', 'outsider')
        } finally {
          await closeSeconds(qa)
        }
        const o = await client(qa, USERS.out.email)
        const real = await o.get(`/api/meetings/${state.a.id}`)
        const unknown = await o.get('/api/meetings/01a0ce78-0000-7000-8000-000000000000')
        const docs = await o.get(`/api/meetings/${state.a.id}/documents`)
        const agenda = await o.get(`/api/meetings/${state.a.id}/agenda`)
        const listed = (await o.get(`/api/meetings?q=${encodeURIComponent(state.a.title)}&pageSize=50`)).body
        const adminRes = await (await qa.api('admin')).get(`/api/meetings/${state.a.id}`)
        qa.note(
          `Outsider API: meeting ${real.status}, unknown id ${unknown.status}, documents ${docs.status}, agenda ${agenda.status}, list hits ${listed.totalCount ?? listed.items?.length}; administrator (not invited) ${adminRes.status}`,
        )
        qa.expect(real.status).toBe(404)
        qa.expect(JSON.stringify(real.body)).toBe(JSON.stringify(unknown.body))
        qa.expect(docs.status).toBe(404)
        qa.expect(agenda.status).toBe(404)
        qa.expect(listed.totalCount ?? listed.items.length).toBe(0)
        qa.expect(adminRes.status).toBe(404)
        const admin = await secondBrowser(qa, 'quantri@trustcabinet.local')
        try {
          await admin.goto(`/mgmt/meetings/${state.a.id}`)
          await qa.expect(notFound(admin)).toBeVisible({ timeout: 15_000 })
          await shotOf(qa, admin, 'quan-tri-mo-url', 'admin')
        } finally {
          await closeSeconds(qa)
        }
      },
    },
    {
      id: 'UAT-07',
      role: 'admin',
      title: 'Reset forgotten password: request a reset, read the email, change the password, sign in; consumed link refused',
      async run(qa) {
        const u = state.users.reset
        await qa.goto(`/mgmt/admin/users?q=${encodeURIComponent(u.email)}`)
        const send = qa.page.getByRole('button', { name: `Gửi liên kết đặt lại mật khẩu cho ${u.name}` })
        await qa.expect(send).toBeVisible()
        await send.click()
        const d = dialog(qa.page, 'Đặt lại mật khẩu')
        await qa.expect(d).toContainText(u.email)
        await qa.shot('hoi-gui-lien-ket')
        const sent = qa.page.waitForResponse((r) => r.url().includes('/password-reset') && r.request().method() === 'POST')
        await d.getByRole('button', { name: 'Gửi liên kết', exact: true }).click()
        const res = await sent
        const code = (await res.json()).code
        qa.note(`POST password-reset → ${res.status()} ${code}`)
        if (res.status() === 503 && code === 'MSG15') {
          // By design (PasswordResetEmailSender): an address on Email:UndeliverableDomains is never mailed, so the
          // request answers MSG15. A disposable account cannot receive the link here; a real mailbox is needed.
          await qa.expect(dialog(qa.page, 'Đặt lại mật khẩu').getByText('Không gửi được email đặt lại mật khẩu')).toBeVisible()
          await qa.shot('khong-gui-duoc-email')
          qa.inconclusive(
            'The server refuses to send the reset email to a disposable @trustcabinet.local account (503 MSG15, by design: that domain is never mailed) and has no SMTP sandbox, so reading the email, changing the password from the link, signing in again and the reuse check could not be run.',
          )
        }
        await qa.expect(toast(qa.page, 'Đã gửi email đặt lại mật khẩu.')).toBeVisible()
        await qa.shot('da-gui-email')
        // The user's side without the email: the reset page refuses a made-up link.
        const page = await secondBrowser(qa, 'anon', { signIn: false })
        try {
          await page.goto('/reset-password#token=uat-not-a-real-token')
          await page.waitForLoadState('networkidle').catch(() => undefined)
          await shotOf(qa, page, 'trang-dat-lai-khong-co-email', 'user')
        } finally {
          await closeSeconds(qa)
        }
        qa.inconclusive(
          'The reset request is accepted and the user is told an email was sent, but the email cannot be read on the test server (no SMTP sandbox, outbox not reachable; @trustcabinet.local is never mailed), so changing the password from the link, signing in with it and the reuse check were not run.',
        )
      },
    },
    {
      id: 'UAT-08',
      role: 'anon',
      title: 'Use supported browsers: sign in, find a meeting, open Calendar, read notifications (installed Google Chrome, 3 screen sizes)',
      async run(qa) {
        await need(qa, 'a')
        const sizes = [
          { name: '1920x1080', viewport: { width: 1920, height: 1080 } },
          { name: '1366x768', viewport: { width: 1366, height: 768 } },
          { name: '390x844', viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true },
        ]
        const results = []
        for (const channel of ['chrome', 'msedge']) {
          let browser
          try {
            browser = await chromium.launch({ channel })
          } catch (e) {
            results.push(`${channel}: not installed (${String(e.message).split('\n')[0].slice(0, 80)})`)
            continue
          }
          const version = browser.version()
          for (const s of sizes) {
            const ctx = await browser.newContext({
              baseURL: qa.base,
              locale: 'vi-VN',
              timezoneId: 'Asia/Ho_Chi_Minh',
              deviceScaleFactor: 2,
              viewport: s.viewport,
              ...(s.isMobile ? { isMobile: true, hasTouch: true } : {}),
            })
            const page = await ctx.newPage()
            const errors = []
            page.on('pageerror', (e) => errors.push(e.message))
            try {
              await signInOnScreen(page, USERS.part.email)
              await qa.expect(page).toHaveURL(/\/calendar/, { timeout: 15_000 })
              await page.waitForLoadState('networkidle').catch(() => undefined)
              await settled(page)
              await qa.shot(`${channel}-${version}-${s.name}-lich`, { page, who: 'participant' })
              await page.goto(`/mgmt/meetings?status=all&q=${encodeURIComponent(state.a.title)}`)
              await qa.expect(page.locator('main').getByText(state.a.title).first()).toBeVisible({ timeout: 15_000 })
              await settled(page)
              await qa.shot(`${channel}-${s.name}-tim-cuoc-hop`, { page, who: 'participant' })
              await page.locator('main').getByText(state.a.title).first().click()
              await qa.expect(page.getByRole('heading', { level: 1, name: state.a.title })).toBeVisible()
              await openBell(qa, page)
              await qa.expect(notifRows(page).first()).toBeVisible()
              await settled(page)
              await qa.shot(`${channel}-${s.name}-thong-bao`, { page, who: 'participant' })
              const sideways = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth)
              qa.expect(sideways, `${channel} ${s.name} scrolls sideways`).toBeLessThanOrEqual(0)
              qa.expect(errors, `${channel} ${s.name} page errors`).toEqual([])
              results.push(`${channel} ${version} ${s.name}: signed in, found meeting, calendar, notifications OK`)
            } finally {
              await ctx.close()
            }
            await pause(13_000) // the server allows 5 sign-ins a minute per email
          }
          await browser.close()
        }
        qa.note(results.join(' | '))
      },
    },
    {
      id: 'UAT-04M',
      role: USERS.org.email,
      title: 'Receive correct invitation by email: a meeting with a participant on a real Gmail inbox is published (the mail is read in Gmail)',
      async run(qa) {
        const org = await client(qa, USERS.org.email)
        const [o, sec, inv, appr] = [
          await person(qa, USERS.org.email),
          await person(qa, USERS.sec.email),
          await person(qa, USERS.inv.email),
          await person(qa, USERS.appr.email),
        ]
        if (!state.m) {
          const start = Date.parse(`${dayAhead(4)}T08:30:00+07:00`)
          const created = await org.post('/api/meetings', {
            title: `${TAG} Họp gửi thư mời ${Date.now().toString(36).slice(-4)}`,
            plannedStartTime: new Date(start).toISOString(),
            plannedEndTime: new Date(start + 90 * 60_000).toISOString(),
            mode: 'InPerson',
            location: 'Phòng họp UAT — Tầng 5',
            onlineLink: null,
            sensitivity: 'Normal',
            description: 'Kiểm thử chấp nhận: thư mời và tệp ICS.',
            participants: [
              { userId: o.id, role: 'Chair' },
              { userId: sec.id, role: 'Secretary' },
              { userId: inv.id, role: 'Member' },
            ],
          })
          qa.expectStatus(created, 201)
          state.m = { id: created.body.meeting.id, title: created.body.meeting.title }
          save()
          qa.expectStatus(await org.post(`/api/meetings/${state.m.id}/transitions`, { action: 'SubmitForApproval', assignedApproverId: appr.id }), 200)
          qa.expectStatus(await (await client(qa, USERS.appr.email)).post(`/api/meetings/${state.m.id}/transitions`, { action: 'Approve' }), 200)
        }
        await openMeeting(qa, qa.page, state.m.id, state.m.title)
        await qa.page.getByRole('button', { name: 'Công bố', exact: true }).click()
        await dialog(qa.page, 'Công bố cuộc họp').getByRole('button', { name: 'Công bố', exact: true }).click()
        await qa.expect(toast(qa.page, 'Đã công bố cuộc họp.')).toBeVisible()
        await expectStatusChip(qa, qa.page, 'Đã công bố')
        state.mPublishedAt = new Date().toISOString()
        save()
        await settled(qa.page)
        await qa.shot('da-cong-bo', { fullPage: true })
        const m = (await org.get(`/api/meetings/${state.m.id}`)).body
        qa.note(`Published ${state.m.title} (${state.m.id}) at ${state.mPublishedAt}: ${m.plannedStartTime} – ${m.plannedEndTime}, ${m.location}; invitee ${USERS.inv.email}`)
      },
    },
    {
      id: 'UAT-07A',
      role: 'admin',
      title: 'Reset forgotten password, step 1: the administrator sends a reset link to an account with a real Gmail inbox',
      async run(qa) {
        const u = USERS.rst
        await qa.goto(`/mgmt/admin/users?q=${encodeURIComponent(u.email)}`)
        const send = qa.page.getByRole('button', { name: `Gửi liên kết đặt lại mật khẩu cho ${u.fullName}` })
        await qa.expect(send).toBeVisible()
        await send.click()
        const d = dialog(qa.page, 'Đặt lại mật khẩu')
        await qa.expect(d).toContainText(u.email)
        await qa.shot('hoi-gui-lien-ket')
        const sent = qa.page.waitForResponse((r) => r.url().includes('/password-reset') && r.request().method() === 'POST')
        await d.getByRole('button', { name: 'Gửi liên kết', exact: true }).click()
        const res = await sent
        const code = (await res.json()).code
        state.rstSentAt = new Date().toISOString()
        save()
        qa.note(`POST password-reset → ${res.status()} ${code} at ${state.rstSentAt}`)
        await qa.expect(toast(qa.page, 'Đã gửi email đặt lại mật khẩu.')).toBeVisible()
        await qa.shot('da-gui-email')
      },
    },
    {
      id: 'UAT-07B',
      role: 'anon',
      title: 'Reset forgotten password, step 2: the link read from Gmail sets a new password once; sign-in works; the used link is refused',
      async run(qa) {
        const link = process.env.UAT_RESET_LINK
        qa.expect(link, 'UAT_RESET_LINK (the link copied from the Gmail message) is not set').toBeTruthy()
        const u = USERS.rst
        const NEW = `UAT mật khẩu mới ${Date.now().toString(36).slice(-4)} 2026!`
        await qa.page.goto(link)
        await qa.expect(qa.page.getByRole('heading', { level: 1, name: 'Đặt lại mật khẩu' })).toBeVisible()
        await qa.page.getByLabel('Mật khẩu mới', { exact: true }).fill(NEW)
        await qa.page.getByLabel('Nhập lại mật khẩu mới').fill(NEW)
        await qa.shot('nhap-mat-khau-moi')
        const reset = qa.page.waitForResponse((r) => r.url().endsWith('/api/auth/password-reset') && r.request().method() === 'POST')
        await qa.page.getByRole('button', { name: 'Đặt mật khẩu mới', exact: true }).click()
        const first = await reset
        const firstCode = (await first.json()).code
        await qa.expect(toast(qa.page, 'Đặt lại mật khẩu thành công. Vui lòng đăng nhập bằng mật khẩu mới.')).toBeVisible()
        await qa.shot('dat-lai-thanh-cong')
        // Sign in on the screen with the new password.
        await signInOnScreen(qa.page, u.email, NEW)
        await qa.expect(qa.page).not.toHaveURL(/\/login/, { timeout: 15_000 })
        await qa.expect(qa.page.getByRole('navigation', { name: 'Điều hướng chính' })).toBeVisible()
        await settled(qa.page)
        await qa.shot('dang-nhap-bang-mat-khau-moi')
        const oldLogin = await (await qa.api('anon')).post('/api/auth/login', { email: u.email, password: PASSWORD })
        // The same link again, in a fresh browser.
        const again = await secondBrowser(qa, 'anon', { signIn: false })
        try {
          await again.goto(link)
          await again.getByLabel('Mật khẩu mới', { exact: true }).fill(`${NEW}x`)
          await again.getByLabel('Nhập lại mật khẩu mới').fill(`${NEW}x`)
          const second = again.waitForResponse((r) => r.url().endsWith('/api/auth/password-reset') && r.request().method() === 'POST')
          await again.getByRole('button', { name: 'Đặt mật khẩu mới', exact: true }).click()
          const reused = await second
          const reusedCode = (await reused.json()).code
          await qa.expect(again.getByRole('alert').first()).toBeVisible()
          await settled(again)
          await shotOf(qa, again, 'lien-ket-dung-lai-bi-tu-choi', 'anon')
          qa.note(`First use ${first.status()} ${firstCode}; old password sign-in ${oldLogin.status}; reused link ${reused.status()} ${reusedCode}`)
          qa.expect(first.status()).toBe(200)
          qa.expect(oldLogin.status, 'the old password still signs in').not.toBe(200)
          qa.expect(reused.status()).toBe(400)
          qa.expect(reusedCode).toBe('MSG93')
        } finally {
          await closeSeconds(qa)
        }
      },
    },
    {
      // LOCAL ONLY: run with --base http://localhost:5173 against a fresh Development database whose single
      // AdminUsers holder is quantri@. The shared server has several real administrators, who are not to be demoted.
      id: 'UAT-01L',
      role: 'admin',
      title: 'Local single-admin instance: the last administrator cannot be removed by the matrix or by a role change',
      async run(qa) {
        qa.expect(qa.page.context()._options?.baseURL ?? '', 'run UAT-01L on the local instance only').not.toContain('workspace-hub')
        const admin = await qa.api('admin')
        const me = (await admin.get('/api/auth/me')).body
        const users = (await admin.get('/api/users?pageSize=100')).body
        const holders = (users.items ?? users).filter((u) => u.isActive && u.roleName === 'Quản trị viên')
        qa.note(`Active accounts in role Quản trị viên: ${holders.map((u) => u.email).join(', ')}`)
        qa.expect(holders.map((u) => u.email)).toEqual([me.email])
        // 1. Role matrix: take "Quản trị người dùng" away from Quản trị viên.
        await qa.goto('/mgmt/admin/roles')
        await qa.page.getByRole('tab', { name: /Ma trận phân quyền/ }).click()
        const box = qa.page.getByRole('checkbox', { name: 'Quản trị viên — Quản trị người dùng' })
        await box.scrollIntoViewIfNeeded()
        await qa.expect(box).toBeChecked()
        await box.uncheck()
        await settled(qa.page)
        await qa.shot('bo-quyen-quan-tri-truoc-khi-luu')
        const put = qa.page.waitForResponse((r) => r.url().endsWith('/api/roles/capabilities') && r.request().method() === 'PUT')
        await roleRow(qa.page, 'Quản trị viên').getByRole('button', { name: 'Lưu' }).click()
        const res = await put
        const body = await res.json().catch(() => ({}))
        qa.note(`Matrix save → ${res.status()} ${body.code ?? ''}: ${JSON.stringify(body.errors ?? body.message ?? '')}`)
        qa.expect(res.status()).toBe(400)
        await settled(qa.page)
        await qa.shot('ma-tran-bi-tu-choi')
        // 2. Change his own account to Thành viên.
        await qa.goto(`/mgmt/admin/users?pageSize=100&q=${encodeURIComponent(me.email)}`)
        await userRow(qa.page, me.email).getByRole('button', { name: /^Sửa tài khoản/ }).click()
        const edit = dialog(qa.page, 'Sửa tài khoản')
        await edit.getByRole('button', { name: /^Vai trò:/ }).click()
        await qa.page.getByRole('listbox', { name: 'Vai trò' }).getByRole('option', { name: 'Thành viên', exact: true }).click()
        await settled(qa.page)
        await qa.shot('doi-vai-tro-chinh-minh')
        const upd = qa.page.waitForResponse((r) => r.url().includes(`/api/users/${me.id}`) && r.request().method() === 'PUT')
        await edit.getByRole('button', { name: 'Lưu thay đổi' }).click()
        const ur = await upd
        const ub = await ur.json().catch(() => ({}))
        qa.note(`Own role → Thành viên: ${ur.status()} ${ub.code ?? ''} ${ub.message ?? ''}`)
        qa.expect(ur.status()).toBe(409)
        await settled(qa.page)
        await qa.shot('doi-vai-tro-bi-tu-choi')
        // 3. Self-deactivation through the API (the screen offers no button).
        const self = await admin.put(`/api/users/${me.id}/status`, { isActive: false })
        qa.note(`Self-deactivation → ${self.status} ${self.body?.code ?? ''}`)
        qa.expect(self.status).toBe(409)
        // 4. Nothing changed: still an administrator with AdminUsers, matrix cell still ticked after reload.
        const after = (await admin.get('/api/auth/me')).body
        qa.expect(after.roleName).toBe('Quản trị viên')
        qa.expect(after.capabilities).toContain('AdminUsers')
        await qa.goto('/mgmt/admin/roles')
        await qa.page.getByRole('tab', { name: /Ma trận phân quyền/ }).click()
        const again = qa.page.getByRole('checkbox', { name: 'Quản trị viên — Quản trị người dùng' })
        await again.scrollIntoViewIfNeeded()
        await qa.expect(again).toBeChecked()
        await settled(qa.page)
        await qa.shot('ma-tran-sau-khi-tai-lai')
        await noRawCodes(qa)
      },
    },
    {
      id: 'CLEANUP',
      role: 'admin',
      title: 'Cleanup: the UAT-01 account back to Thành viên and deactivated, its role deleted',
      async run(qa) {
        const admin = await qa.api('admin')
        const roles = (await admin.get('/api/roles')).body
        const member = (roles.items ?? roles).find((r) => r.name === 'Thành viên')
        for (const c of (state.created ?? []).filter((x) => x.kind === 'user' && x.email.startsWith(`${KEY}-new-`))) {
          const put = await admin.put(`/api/users/${c.id}`, { fullName: c.fullName, email: c.email, roleId: member.id })
          const st = await admin.put(`/api/users/${c.id}/status`, { isActive: false })
          qa.note(`${c.email}: role → ${put.status}, deactivate → ${st.status}`)
        }
        for (const c of (state.created ?? []).filter((x) => x.kind === 'role' && x.name.startsWith(TAG))) {
          const del = await admin.delete(`/api/roles/${c.id}`)
          qa.note(`role ${c.name}: delete → ${del.status}`)
        }
      },
    },
  ],
}
