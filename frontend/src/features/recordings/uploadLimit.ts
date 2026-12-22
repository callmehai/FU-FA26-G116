/**
 * The recording upload's size limit (BR-107–BR-115, `Recordings:MaxUploadMegabytes`), as the server's list gives it
 * (`maxUploadBytes`). The server refuses a bigger file with 413 MSG293 while the browser is still sending it and drops
 * the connection, so the browser only sees a network error: the size is checked here before anything is sent, and a
 * dropped connection while sending a file over the limit is read as that same refusal.
 *
 * Imports nothing, so `npm test` (node --test) runs it as it is.
 */

const MB = 1024 * 1024

/** `maxBytes` 0 or less: the limit is not known (an older server), and nothing is refused here. */
export function isTooLarge(size: number, maxBytes: number | undefined): boolean {
  return maxBytes !== undefined && maxBytes > 0 && size > maxBytes
}

/** MSG293's wording, with the server's own limit. */
export function tooLargeMessage(maxBytes: number): string {
  return `Bản ghi vượt quá ${Math.floor(maxBytes / MB)} MB.`
}

/** "tối đa 300 MB", for the upload button's hint. */
export function limitHint(maxBytes: number | undefined): string | null {
  return maxBytes !== undefined && maxBytes > 0 ? `tối đa ${Math.floor(maxBytes / MB)} MB` : null
}

/** The failure of a recording upload as the person should read it. */
export function explainUploadFailure(error: unknown, size: number, maxBytes: number | undefined): unknown {
  // fetch and XMLHttpRequest report a dropped connection as a TypeError (api/client.ts).
  if (error instanceof TypeError && isTooLarge(size, maxBytes)) return new Error(tooLargeMessage(maxBytes!))
  return error
}

/** The containers the server takes (RecordingRules.Extensions), by extension; it also checks each file's first bytes. */
export const AUDIO_EXTENSIONS = ['.mp3', '.m4a', '.aac', '.wav', '.webm', '.ogg']

/** The file picker's filter: the extensions above and the types browsers give them. */
export const AUDIO_ACCEPT = [
  ...AUDIO_EXTENSIONS,
  'audio/mpeg',
  'audio/mp4',
  'audio/x-m4a',
  'audio/aac',
  'audio/wav',
  'audio/x-wav',
  'audio/webm',
  'audio/ogg',
].join(',')

/** RecordingRules.Validate's file name limit. */
const NAME_MAX = 300

/**
 * Why a picked file cannot be uploaded, or null when it can: checked before the consent dialog opens, so the Secretary
 * is not asked to confirm consent for a file the server would refuse (MSG291, MSG292).
 */
export function fileProblem(name: string, size: number): string | null {
  if (size === 0) return 'Tệp ghi âm rỗng.'
  const dot = name.lastIndexOf('.')
  if (dot < 0 || !AUDIO_EXTENSIONS.includes(name.slice(dot).toLowerCase()))
    return 'Định dạng âm thanh không được hỗ trợ. Dùng mp3, m4a, wav, webm hoặc ogg.'
  if (name.length > NAME_MAX) return `Tên tệp dài quá ${NAME_MAX} ký tự. Đổi tên ngắn hơn rồi tải lại.`
  // Control and format characters, as the server refuses them (a right-to-left override shows the name reversed).
  if (/[\p{Cc}\p{Cf}]/u.test(name)) return 'Tên tệp có ký tự ẩn. Đổi tên rồi tải lại.'
  return null
}
