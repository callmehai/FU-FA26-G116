import { Icon } from '../../components/Icon'
import { formatBytes } from './documentFile'
import { FileTypeTag } from './DocumentTags'
import { INVALID_FILES, LIMITS_HINT, OVER_LIMIT, type FileUpload } from './useFileUpload'
import type { HiddenContent } from './xlsx'

/** "Có 2 sheet ẩn và dòng, cột ẩn": what an XLSX hides from the viewer. */
function hiddenSummary({ sheets, rowsOrColumns }: HiddenContent) {
  const parts = [sheets > 0 && `${sheets} sheet ẩn`, rowsOrColumns && 'dòng, cột ẩn'].filter(Boolean)
  return `Có ${parts.join(' và ')}`
}

/** The dropzone, the picked files and what is wrong with the pick. Sending is the upload tray's. */
export function FileUploadFields({ upload, roomLeft }: { upload: FileUpload; roomLeft?: number }) {
  const { picked, rejected, dragging, total, overLimit, overQuota } = upload
  const tooBig = rejected.filter((r) => r.tooBig).map((r) => r.name)
  const wrongKind = rejected.filter((r) => !r.tooBig).map((r) => r.name)
  return (
    <>
      <label
        className={`dropzone${dragging ? ' is-dragging' : ''}`}
        onDragOver={(event) => {
          event.preventDefault()
          upload.setDragging(true)
        }}
        onDragLeave={() => upload.setDragging(false)}
        onDrop={upload.onDrop}
      >
        <input
          type="file"
          multiple
          accept=".pdf,.docx,.xlsx,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
          onChange={(event) => {
            upload.add(event.target.files)
            // Picking the same file again after removing it must still fire a change.
            event.target.value = ''
          }}
        />
        <Icon name="upload" size={24} />
        <strong>Kéo tệp vào đây hoặc bấm để chọn</strong>
        <span>{LIMITS_HINT}</span>
      </label>

      {rejected.length > 0 && (
        <div className="alert alert-error" role="alert">
          <p>{INVALID_FILES}</p>
          {tooBig.length > 0 && <p className="alert-hint">Quá 10 MB, không thêm: {tooBig.join(', ')}</p>}
          {wrongKind.length > 0 && (
            <p className="alert-hint">Không phải PDF, DOCX, XLSX hoặc tệp rỗng, không thêm: {wrongKind.join(', ')}</p>
          )}
        </div>
      )}
      {overLimit && (
        <div className="alert alert-error" role="alert">
          <p>{OVER_LIMIT}</p>
          <p className="alert-hint">
            Đang chọn {picked.length} tệp, {formatBytes(total)}.
          </p>
        </div>
      )}
      {!overLimit && overQuota && (
        <div className="alert alert-error" role="alert">
          {/* MSG346's situation and wording, caught before sending up to 100 MB for nothing. */}
          <p>Bộ nhớ tài liệu của hệ thống không đủ chỗ. Hãy báo quản trị viên.</p>
          <p className="alert-hint">
            Đang chọn {formatBytes(total)}, hệ thống còn {formatBytes(Math.max(0, roomLeft ?? 0))}.
          </p>
        </div>
      )}

      {picked.length > 0 && (
        <ul className="upload-list" aria-label="Tệp đã chọn">
          {picked.map((p) => (
            <li key={p.key} className="upload-row">
              <FileTypeTag kind={p.kind} />
              <span className="upload-row-name">
                <strong>{p.file.name}</strong>
                <small>{formatBytes(p.file.size)}</small>
                {p.hidden && (p.hidden.sheets > 0 || p.hidden.rowsOrColumns) && (
                  <small
                    className="upload-row-warning"
                    data-tooltip="Trình xem không hiện phần ẩn, nhưng tệp tải về vẫn chứa đủ. Xoá phần ẩn trước khi tải lên nếu không muốn người khác thấy."
                  >
                    <Icon name="warning" size={14} />
                    {hiddenSummary(p.hidden)}, ai tải về vẫn thấy
                  </small>
                )}
              </span>
              <button
                type="button"
                className="icon-button icon-button-sm"
                aria-label={`Bỏ ${p.file.name}`}
                data-tooltip="Bỏ tệp này"
                onClick={() => upload.setPicked((all) => all.filter((x) => x.key !== p.key))}
              >
                <Icon name="x" size={16} />
              </button>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
