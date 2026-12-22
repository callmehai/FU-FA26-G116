// The password rule the user form and the reset page check before sending, worded like the backend's
// (PasswordRules.cs): 12–128 characters, not only whitespace.
// Run with `npm test` (node --test, which strips the types itself); password.ts imports nothing for that reason.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { MAX_PASSWORD_LENGTH, MIN_PASSWORD_LENGTH, passwordProblem } from '../../src/lib/password.ts'

test('a password of only whitespace is refused, whatever its length', () => {
  assert.equal(passwordProblem(' '.repeat(12)), 'Mật khẩu không được chỉ gồm khoảng trắng.')
  assert.equal(passwordProblem(' \t\n'.repeat(10)), 'Mật khẩu không được chỉ gồm khoảng trắng.')
})

test('empty and short passwords get the minimum-length message', () => {
  assert.equal(passwordProblem(''), 'Mật khẩu phải có ít nhất 12 ký tự.')
  assert.equal(passwordProblem('ngan'), 'Mật khẩu phải có ít nhất 12 ký tự.')
})

test('a password past the maximum is refused', () => {
  assert.equal(passwordProblem('a'.repeat(MAX_PASSWORD_LENGTH + 1)), 'Mật khẩu không được vượt quá 128 ký tự.')
})

test('both ends of the range pass, and inner or outer spaces are kept as part of a real password', () => {
  assert.equal(passwordProblem('a'.repeat(MIN_PASSWORD_LENGTH)), null)
  assert.equal(passwordProblem('a'.repeat(MAX_PASSWORD_LENGTH)), null)
  assert.equal(passwordProblem('  hai  muoi  '), null)
})
