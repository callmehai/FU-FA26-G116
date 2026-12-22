/**
 * No 0/O, 1/l/I: an administrator reads this password out or retypes it for someone, and those
 * pairs are where that goes wrong. 56 symbols × 16 characters is about 93 bits — length is what the
 * backend asks for (12 minimum), not character classes.
 */
const ALPHABET = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789'
const DEFAULT_LENGTH = 16

/**
 * A random password from the browser's CSPRNG. Bytes that would bias the result towards the start
 * of the alphabet (256 is not a multiple of 56) are thrown away rather than folded in with `%`.
 */
export function generatePassword(length = DEFAULT_LENGTH) {
  const limit = 256 - (256 % ALPHABET.length)
  const chars: string[] = []
  const bytes = new Uint8Array(length * 2)

  while (chars.length < length) {
    crypto.getRandomValues(bytes)
    for (const byte of bytes) {
      if (byte < limit) chars.push(ALPHABET[byte % ALPHABET.length])
      if (chars.length === length) break
    }
  }
  return chars.join('')
}

/**
 * The backend's password rule (PasswordRules.cs), checked here only to save a round trip — the backend checks
 * again and answers with the same words. 128 at most because every sign-in hashes the password slowly; the
 * input's maxLength stops typing past it, and this catches what a paste or autofill slips in.
 */
export const MIN_PASSWORD_LENGTH = 12
export const MAX_PASSWORD_LENGTH = 128

/** Null when the password may be set; otherwise the message for its field, worded like the backend's. */
export function passwordProblem(password: string): string | null {
  if (password.length > 0 && !password.trim()) return 'Mật khẩu không được chỉ gồm khoảng trắng.'
  if (password.length < MIN_PASSWORD_LENGTH) return `Mật khẩu phải có ít nhất ${MIN_PASSWORD_LENGTH} ký tự.`
  if (password.length > MAX_PASSWORD_LENGTH) return `Mật khẩu không được vượt quá ${MAX_PASSWORD_LENGTH} ký tự.`
  return null
}
