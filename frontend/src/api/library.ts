import type { LibraryDocument, LibraryFolder, LibraryUploadResponse, LibraryView } from '../types/document'
import { api } from './client'
import { filesForm, type Upload, type UploadOptions } from './documents'

/**
 * The personal library (SCRUM-110, SCRUM-111). Contract in docs/03-api/14-kho-tai-lieu-ca-nhan.md.
 *
 * Only the owner reads or changes it: someone else's folder or document answers 404 MSG175, a
 * destination folder that is gone 404 MSG179 — both mean "re-read the library".
 */

type Saved<K extends string, T> = { code: string; message: string } & Record<K, T>
type Done = { code: string; message: string }

/**
 * UC-37: every folder, and the documents at `folderId` (root when null). `q` searches that place only.
 * `meetingId` sets `inMeeting` on the documents whose file is already in that meeting (SCRUM-124).
 */
export function getLibrary(folderId: string | null, q = '', type: '' | 'pdf' | 'docx' | 'xlsx' = '', meetingId?: string) {
  const params = new URLSearchParams()
  if (folderId) params.set('folderId', folderId)
  if (meetingId) params.set('meetingId', meetingId)
  if (q) params.set('q', q)
  if (type) params.set('type', type)
  const query = params.toString()
  return api.get<LibraryView>(`/api/documents${query ? `?${query}` : ''}`)
}

/** UC-39: all files or none; 409 MSG346 when the system's storage is full (ADR-0034), 400 MSG288/MSG164 as for a meeting. */
export function uploadToLibrary(folderId: string | null, files: Upload, options: UploadOptions = {}) {
  return api.upload<LibraryUploadResponse>(
    `/api/documents/upload${folderId ? `?folderId=${encodeURIComponent(folderId)}` : ''}`,
    filesForm(files),
    options,
  )
}

/** The original bytes, always as an attachment: fetch the Blob, never open the URL. */
export const getLibraryContent = (documentId: string, download = false) =>
  api.blob(`/api/documents/${documentId}/content${download ? '?download=true' : ''}`)

/**
 * SCRUM-113 (UC-37a): a deactivated person's library, read by an administrator (`AdminUsers`, 403 otherwise). Every
 * read is audited and refused when it cannot be; an active or unknown account answers 404 MSG175, as does anything of
 * a Secret meeting, even one the administrator may view.
 */
export function getUserLibrary(userId: string, folderId: string | null) {
  return api.get<LibraryView>(
    `/api/users/${userId}/library${folderId ? `?folderId=${encodeURIComponent(folderId)}` : ''}`,
  )
}

/** UC-37a AF-1: 404 MSG175 as above; 503 MSG158 (view) / MSG160 (download) when the file or its audit row fails. */
export const getUserLibraryContent = (userId: string, documentId: string, download = false) =>
  api.blob(`/api/users/${userId}/library/documents/${documentId}/content${download ? '?download=true' : ''}`)

/** UC-40b: the extension must stay (400 MSG347). The copy already in a meeting keeps its name (UC-40b). */
export const renameLibraryDocument = (documentId: string, fileName: string) =>
  api.put<Saved<'document', LibraryDocument>>(`/api/documents/${documentId}/name`, { fileName })

/** UC-40c: `null` moves it to the root. */
export const moveLibraryDocument = (documentId: string, folderId: string | null) =>
  api.put<Saved<'document', LibraryDocument>>(`/api/documents/${documentId}/folder`, { folderId })

/** UC-40a: the library row only; meetings using the file keep reading it (BR-074–BR-076). */
export const deleteLibraryDocument = (documentId: string) => api.delete<Done>(`/api/documents/${documentId}`)

/** UC-41a: names may repeat (UC-41a, UC-41b); five levels at most (409 MSG189). */
export const createFolder = (name: string, parentId: string | null) =>
  api.post<Saved<'folder', LibraryFolder>>('/api/folders', { name, parentId })

/** UC-41b */
export const renameFolder = (folderId: string, name: string) =>
  api.put<Saved<'folder', LibraryFolder>>(`/api/folders/${folderId}/name`, { name })

/** UC-41c: not into itself or below it (409 MSG193); the whole subtree must stay within five levels. */
export const moveFolder = (folderId: string, parentId: string | null) =>
  api.put<Saved<'folder', LibraryFolder>>(`/api/folders/${folderId}/parent`, { parentId })

/** UC-41d: only an empty folder (409 MSG196). */
export const deleteFolder = (folderId: string) => api.delete<Done>(`/api/folders/${folderId}`)
