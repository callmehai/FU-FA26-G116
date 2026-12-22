// A meeting's online link becomes an href, so only http and https pass (validation audit 22/12/2026).
// Run with `npm test`.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { isWebLink } from '../../src/lib/webLink.ts'

test('http and https addresses are links', () => {
  assert.equal(isWebLink('https://meet.google.com/abc-defg-hij'), true)
  assert.equal(isWebLink('http://192.168.1.10:8080/room'), true)
  assert.equal(isWebLink('  https://zoom.us/j/123  '), true)
  assert.equal(isWebLink('HTTPS://EXAMPLE.COM'), true)
})

test('script, data and other schemes are not', () => {
  assert.equal(isWebLink('javascript:alert(1)'), false)
  assert.equal(isWebLink(' JavaScript:alert(document.cookie)'), false)
  assert.equal(isWebLink('data:text/html,<script>alert(1)</script>'), false)
  assert.equal(isWebLink('vbscript:msgbox(1)'), false)
  assert.equal(isWebLink('ftp://example.com/file'), false)
})

test('relative, bare and empty values are not', () => {
  assert.equal(isWebLink('meet.google.com/abc'), false)
  assert.equal(isWebLink('//meet.google.com/abc'), false)
  assert.equal(isWebLink('/room/1'), false)
  assert.equal(isWebLink(''), false)
  assert.equal(isWebLink('   '), false)
  assert.equal(isWebLink(null), false)
  assert.equal(isWebLink(undefined), false)
})
