import { Icon } from '../../components/Icon'
import type { FileKind } from './documentFile'

/**
 * The file-type icon in front of a name: a page with a folded corner and a band naming the type, red for PDF,
 * blue for DOCX and green for XLSX, as readers know them. The band is drawn, so the type is also its label.
 */
export function FileTypeTag({ kind, size = 32 }: { kind: FileKind; size?: number }) {
  const label = kind.toUpperCase()
  const pdf = kind === 'pdf'
  return (
    <svg
      className={`file-icon file-icon-${kind}`}
      viewBox="0 0 24 28"
      width={(size * 24) / 28}
      height={size}
      role="img"
      aria-label={label}
    >
      <path
        className="file-icon-page"
        d="M5.5 .75h10l6.75 6.75v17.75a2 2 0 0 1-2 2H5.5a2 2 0 0 1-2-2V2.75a2 2 0 0 1 2-2Z"
      />
      <path className="file-icon-fold" d="M15.5 .75V5.5a2 2 0 0 0 2 2h4.75" />
      <rect className="file-icon-band" x=".5" y="13.5" width={pdf ? 18 : 21.5} height="9.5" rx="2" />
      <text className="file-icon-text" x={pdf ? 9.5 : 11.25} y="20.75" textAnchor="middle" fontSize={pdf ? 7 : 6.25}>
        {label}
      </text>
    </svg>
  )
}

/**
 * BR-081: a Secret meeting's documents are read in the browser only, and so are an Internal meeting's for a guest
 * (ADR-0089). A guest is not told the sensitivity, so their tooltip does not name it.
 */
export function OnlineOnly({ guest = false }: { guest?: boolean }) {
  const tooltip = guest
    ? 'Khách mời chỉ xem tài liệu trực tuyến, không tải về'
    : 'Cuộc họp Mật: tài liệu chỉ xem trực tuyến, không tải về'
  return (
    <span className="online-only" data-tooltip={tooltip}>
      <Icon name="lock" size={14} />
      Chỉ xem trực tuyến
    </span>
  )
}
