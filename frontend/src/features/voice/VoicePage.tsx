import { useCallback, useEffect, useRef, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { deleteVoiceSample, getMyVoice, getVoiceConfirmation, grantVoiceConsent, withdrawVoiceConsent } from '../../api/voice'
import { Badge } from '../../components/Badge'
import { BlockedButton } from '../../components/BlockedButton'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { Icon } from '../../components/Icon'
import { PageHeader } from '../../components/PageHeader'
import { useToast } from '../../components/toastContext'
import { errorMessage } from '../../lib/errors'
import { formatDate, formatDateTime } from '../../lib/format'
import type { VoiceConfirmation, VoiceProfile } from '../../types/voice'
import { useNotificationRefresh } from '../notifications/useNotificationRefresh'
import { formatDuration } from '../recordings/format'
import { PASSAGES } from './passages'
import { ProxyTab } from './ProxyVoice'
import { SampleExpiry } from './SampleExpiry'
import { useSamplePlayer } from './samplePlayer'
import { VOICE_CONSENT_CHANGED, VoiceConfirmationDialog } from './VoiceConfirmation'
import { ConsentForm, RecordSampleDialog } from './VoiceEnrol'

/**
 * SCRUM-35 — the signed-in person's own Voice ID. A voice used to recognise someone is biometric data
 * (Luật BVDLCN 91/2025/QH15), so the page says plainly what is kept, where it is used and how to take
 * it back before asking, and turning it off erases everything at once.
 */

type State = { kind: 'loading' } | { kind: 'error'; message: string } | { kind: 'loaded'; profile: VoiceProfile }

export function VoicePage() {
  const [state, setState] = useState<State>({ kind: 'loading' })
  const generation = useRef(0)
  // ADR-0060: two sets under one consent. A "đã thu giọng mẫu của bạn" notice opens ?tab=proxy.
  const [params, setParams] = useSearchParams()
  const tab = params.get('tab') === 'proxy' ? 'proxy' : 'self'
  const openTab = (next: 'self' | 'proxy') => setParams(next === 'proxy' ? { tab: 'proxy' } : {}, { replace: true })
  const change = (profile: VoiceProfile) => setState({ kind: 'loaded', profile })

  const load = useCallback(async () => {
    const mine = generation.current
    try {
      const profile = await getMyVoice()
      if (mine === generation.current) setState({ kind: 'loaded', profile })
    } catch (error) {
      if (mine === generation.current) setState({ kind: 'error', message: errorMessage(error) })
    }
  }, [])

  useEffect(() => {
    void Promise.resolve().then(load)
    const loads = generation
    return () => {
      loads.current++
    }
  }, [load])

  // A holder of "Thu giọng mẫu hộ" just recorded a sample for this person (ADR-0071): show it without a reload.
  // ADR-0107: so is a sample the retention job deleted, or a consent that lapsed unconfirmed.
  useNotificationRefresh(
    (notification) =>
      notification.type === 'VoiceSampleCollected' ||
      notification.type === 'VoiceSampleExpired' ||
      notification.type === 'VoiceConsentLapsed',
    () => void load(),
  )
  // The sign-in prompt answered the confirmation question while this page was open.
  useEffect(() => {
    const reload = () => void load()
    window.addEventListener(VOICE_CONSENT_CHANGED, reload)
    return () => window.removeEventListener(VOICE_CONSENT_CHANGED, reload)
  }, [load])

  return (
    <div className="form-page voice-page">
      <PageHeader
        title="Giọng nói của tôi"
        description="Voice ID giúp Thư ký biết ai đang phát biểu trong bản gỡ băng của cuộc họp bạn dự."
      />
      {state.kind === 'loading' && <div className="card voice-card voice-skeleton" aria-busy="true" />}
      {state.kind === 'error' && (
        <div className="alert alert-error" role="alert">
          <p>{state.message}</p>
          <button type="button" className="btn btn-outline btn-sm" onClick={() => void load()}>
            <Icon name="refresh" size={16} />
            Thử lại
          </button>
        </div>
      )}
      {state.kind === 'loaded' && !state.profile.consent && <ConsentCard profile={state.profile} onChange={change} />}
      {state.kind === 'loaded' && state.profile.consent && (
        <>
          {state.profile.consent.awaitsConfirmation && <AwaitingConfirmation profile={state.profile} />}
          {!state.profile.consent.awaitsConfirmation && state.profile.consent.noticeVersion !== state.profile.noticeVersion && (
            <RenewNotice profile={state.profile} onChange={change} />
          )}
          <div className="tabs" role="tablist" aria-label="Bộ giọng mẫu">
            <button
              type="button"
              role="tab"
              aria-selected={tab === 'self'}
              className={`tab${tab === 'self' ? ' tab-active' : ''}`}
              onClick={() => openTab('self')}
            >
              Tự thu
              <span className="tab-count">{state.profile.samples.length}</span>
            </button>
            <button
              type="button"
              role="tab"
              aria-selected={tab === 'proxy'}
              className={`tab${tab === 'proxy' ? ' tab-active' : ''}`}
              onClick={() => openTab('proxy')}
            >
              Người khác thu hộ
              <span className="tab-count">{state.profile.proxy.samples.length}</span>
            </button>
          </div>
          {tab === 'proxy' ? (
            <ProxyTab profile={state.profile} onChange={change} onReload={load} />
          ) : (
            <Enrolled profile={state.profile} onChange={change} onReload={load} />
          )}
        </>
      )}
    </div>
  )
}

function ConsentCard({ profile, onChange }: { profile: VoiceProfile; onChange: (profile: VoiceProfile) => void }) {
  return (
    <section className="card voice-card" aria-labelledby="voice-consent-title">
      <h2 id="voice-consent-title" className="card-title">
        Bật nhận diện giọng nói
      </h2>
      <ConsentForm profile={profile} onGranted={onChange} />
    </section>
  )
}

function Enrolled({
  profile,
  onChange,
  onReload,
}: {
  profile: VoiceProfile
  onChange: (profile: VoiceProfile) => void
  onReload: () => Promise<void>
}) {
  const toast = useToast()
  const [recording, setRecording] = useState(false)
  const [withdrawing, setWithdrawing] = useState(false)
  // UC-56e step 2: a sample is erased for good, so the person confirms first. Holds its number in the list.
  const [erasing, setErasing] = useState<{ id: string; n: number } | null>(null)
  const full = profile.samples.length >= profile.maxSamples
  // ADR-0107: a consent a collector gave is the person's own only once they confirm it.
  const awaiting = profile.consent!.awaitsConfirmation
  const player = useSamplePlayer()

  const remove = async (sampleId: string) => {
    player.stop()
    try {
      const result = await deleteVoiceSample(sampleId)
      toast.show(result.message, 'success')
      onChange(result.data)
    } catch (error) {
      // The dialog shows why; the list is read again in case the sample is already gone.
      await onReload()
      throw error
    }
  }

  return (
    <section className="card voice-card" aria-labelledby="voice-enrolled-title">
      <div className="voice-status">
        <h2 id="voice-enrolled-title" className="card-title">
          Giọng mẫu
        </h2>
        <Badge tone="emerald">Đang bật</Badge>
        <span
          className="field-hint"
          data-tooltip={`Đồng ý lúc ${formatDateTime(profile.consent!.grantedAt)}`}
          tabIndex={0}
        >
          từ {formatDate(profile.consent!.grantedAt)}
        </span>
        <span className="voice-count">
          {profile.samples.length}/{profile.maxSamples}
        </span>
      </div>
      {profile.samples.length < 2 && (
        <p className="alert alert-info">
          {profile.samples.length === 0
            ? 'Chưa có giọng mẫu nào — hãy ghi ít nhất 2 mẫu để hệ thống nhận ra bạn.'
            : 'Ghi thêm một mẫu nữa (ở chỗ khác, giọng tự nhiên) để nhận diện chắc hơn.'}
        </p>
      )}
      {profile.samples.length > 0 && (
        <ol className="voice-samples">
          {profile.samples.map((sample, index) => (
            <li key={sample.id} className="voice-sample">
              <Icon name="mic" size={16} />
              <span className="voice-sample-text">
                <span className="voice-sample-name">Giọng mẫu {index + 1}</span>
                <span className="field-hint">
                  {formatDuration(sample.speechMs)} · {formatDate(sample.createdAt)}
                </span>
              </span>
              <SampleExpiry expiresAt={sample.expiresAt} months={profile.retentionMonths} />
              {sample.playable && (
                <button
                  type="button"
                  className="btn btn-ghost btn-icon"
                  onClick={() =>
                    void player.toggle(sample.id).catch((error) => toast.show(errorMessage(error), 'error'))
                  }
                  aria-label={`${player.playing === sample.id ? 'Dừng' : 'Nghe lại'} giọng mẫu ${index + 1}`}
                  aria-pressed={player.playing === sample.id}
                  data-tooltip={player.playing === sample.id ? 'Dừng' : 'Nghe lại'}
                >
                  <Icon name={player.playing === sample.id ? 'pause' : 'play'} size={16} />
                </button>
              )}
              <button
                type="button"
                className="btn btn-ghost btn-icon"
                onClick={() => setErasing({ id: sample.id, n: index + 1 })}
                aria-label={`Xoá giọng mẫu ${index + 1}`}
                data-tooltip="Xoá giọng mẫu"
              >
                <Icon name="trash" size={16} />
              </button>
            </li>
          ))}
        </ol>
      )}
      <div className="form-actions voice-actions">
        <button type="button" className="btn btn-danger" onClick={() => setWithdrawing(true)}>
          Tắt và xoá giọng mẫu
        </button>
        {/* Blocked rather than disabled: a finger reaches the reason with a tap (BlockedButton). */}
        <BlockedButton
          className="btn btn-primary"
          onClick={() => setRecording(true)}
          blocked={
            awaiting
              ? 'Xác nhận đồng ý trước khi tự ghi'
              : full
                ? `Đã đủ ${profile.maxSamples} giọng mẫu — xoá bớt để ghi lại`
                : null
          }
        >
          <Icon name="mic" size={18} />
          Ghi giọng mẫu
        </BlockedButton>
      </div>

      {recording && (
        <RecordSampleDialog
          passage={PASSAGES[profile.samples.length % PASSAGES.length]}
          onClose={() => setRecording(false)}
          onSaved={async (message) => {
            setRecording(false)
            toast.show(message, 'success')
            await onReload()
          }}
          onStale={onReload}
        />
      )}

      {erasing && (
        <ConfirmDialog
          title="Xoá giọng mẫu?"
          confirmLabel="Xoá"
          pendingLabel="Đang xoá…"
          cancelLabel="Giữ lại"
          tone="danger"
          onClose={() => setErasing(null)}
          onConfirm={() => remove(erasing.id)}
        >
          <p>Giọng mẫu {erasing.n} bị xoá hẳn, không lấy lại được.</p>
        </ConfirmDialog>
      )}

      {withdrawing && (
        <ConfirmDialog
          title="Tắt nhận diện giọng nói?"
          confirmLabel="Tắt và xoá"
          pendingLabel="Đang xoá…"
          cancelLabel="Giữ lại"
          tone="danger"
          onClose={() => setWithdrawing(false)}
          onConfirm={async () => {
            const result = await withdrawVoiceConsent()
            toast.show(result.message, 'success')
            setWithdrawing(false)
            onChange(result.data)
          }}
        >
          <p>
            Toàn bộ {profile.samples.length} giọng mẫu tự thu
            {profile.proxy.samples.length > 0 && ` và ${profile.proxy.samples.length} mẫu thu hộ`}, mọi gợi ý và
            tên máy đã điền từ giọng của bạn bị xoá ngay. Tên Thư ký đã gán giữ nguyên. Bạn có thể bật lại sau.
          </p>
        </ConfirmDialog>
      )}
    </section>
  )
}

/**
 * The notice changed since the person agreed: 1.1 keeps the sample recording for its owner to hear back (ADR-0042), 1.2
 * lets the machine fill in their name on a sure match (ADR-0048), 1.3 lets their meetings' Secretary record samples on
 * the room's mic (ADR-0060), 1.4 lets a holder of "Thu giọng mẫu hộ" record them with no meeting (ADR-0071), 1.5 takes
 * the meeting Secretary out (ADR-0075) and says each take is asked first (ADR-0073), 1.6 says how long a sample is kept and
 * that a consent given on the person's behalf waits for them (ADR-0107), 1.7 that such a consent is used straight away
 * and only deleted if they do not confirm it (ADR-0110). Until they renew, nothing new
 * applies to them; 1.5 only narrows 1.4, so a person on 1.4 can still be recorded by a holder of the capability.
 */
function RenewNotice({ profile, onChange }: { profile: VoiceProfile; onChange: (profile: VoiceProfile) => void }) {
  const toast = useToast()
  const [reading, setReading] = useState(false)
  const agreed = profile.consent!.noticeVersion
  const changes = [
    agreed < '1.1' && 'Giọng mẫu ghi từ nay được lưu cả bản ghi (đã mã hoá) để bạn nghe lại.',
    agreed < '1.2' && 'Máy tự điền tên bạn khi giọng khớp rõ, Thư ký vẫn sửa được.',
    agreed < '1.4' && 'Người được giao quyền "Thu giọng mẫu hộ" thu được giọng mẫu của bạn bất kỳ lúc nào, không cần cuộc họp.',
    agreed < '1.5' && 'Thư ký cuộc họp không còn thu giọng mẫu hộ. Người thu hộ hỏi ý bạn trước mỗi lần thu.',
    agreed < '1.6' &&
      `Mỗi giọng mẫu lưu tối đa ${profile.retentionMonths} tháng rồi tự xoá, có báo trước để thu lại. Đồng ý do người thu hộ ghi thay phải được bạn tự xác nhận trong ${profile.confirmationDays} ngày.`,
    agreed < '1.7' &&
      `Giọng mẫu do người thu hộ đồng ý thay bạn được dùng ngay; quá ${profile.confirmationDays} ngày bạn chưa xác nhận thì bị xoá.`,
  ].filter((change): change is string => Boolean(change))
  // One line on the page; what changed is read in full in the dialog, before agreeing to it.
  return (
    <div className="alert alert-info voice-renew">
      <p>Điều khoản Voice ID đã thay đổi.</p>
      <button type="button" className="btn btn-outline" onClick={() => setReading(true)}>
        Xem và đồng ý
      </button>
      {reading && (
        <ConfirmDialog
          title="Điều khoản Voice ID mới"
          confirmLabel="Đồng ý điều khoản mới"
          pendingLabel="Đang lưu…"
          cancelLabel="Để sau"
          onClose={() => setReading(false)}
          onConfirm={async () => {
            const result = await grantVoiceConsent(profile.noticeVersion)
            toast.show(result.message, 'success')
            onChange(result.data)
          }}
        >
          {/* The dialog's body is one paragraph: the changes are list items drawn from spans. */}
          {changes.map((change) => (
            <span key={change} className="voice-renew-change">
              {change}
            </span>
          ))}
          <span className="voice-renew-keep">Chưa đồng ý thì mọi thứ giữ như cũ.</span>
        </ConfirmDialog>
      )}
    </div>
  )
}

/**
 * ADR-0107 — a collector agreed for this person, who has not confirmed it yet: one line on the page, the notice and the
 * two answers in the dialog. The sign-in prompt asks the same question; this keeps it reachable after "Để sau".
 */
function AwaitingConfirmation({ profile }: { profile: VoiceProfile }) {
  const toast = useToast()
  const [confirmation, setConfirmation] = useState<VoiceConfirmation | null>(null)
  const confirmBy = profile.consent!.confirmBy
  const open = async () => {
    try {
      const result = await getVoiceConfirmation()
      if (result.pending) setConfirmation(result)
    } catch (error) {
      toast.show(errorMessage(error), 'error')
    }
  }
  return (
    <div className="alert alert-info voice-renew">
      <p>
        Người thu hộ đã đồng ý thay bạn{confirmBy && `, chờ bạn xác nhận trước ${formatDate(confirmBy)}`}. Quá hạn chưa
        xác nhận thì giọng mẫu bị xoá.
      </p>
      <button type="button" className="btn btn-outline" onClick={() => void open()}>
        Xem và trả lời
      </button>
      {confirmation && <VoiceConfirmationDialog confirmation={confirmation} onClose={() => setConfirmation(null)} />}
    </div>
  )
}
