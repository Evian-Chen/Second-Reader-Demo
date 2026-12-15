import { describe, expect, it } from 'vitest'
import { decodeRouteGuid, encodeRouteGuid } from '../routeObfuscation'

const GUID = '3f2504e0-4f89-11d3-9a0c-0305e82c3301'

describe('routeObfuscation', () => {
  it('round-trips a guid', () => {
    expect(decodeRouteGuid(encodeRouteGuid(GUID))).toBe(GUID)
  })

  it('produces a prefixed, url-safe token that does not contain the guid', () => {
    const token = encodeRouteGuid(GUID)
    expect(token.startsWith('x_')).toBe(true)
    expect(token).toMatch(/^x_[A-Za-z0-9_-]+$/)
    expect(token).not.toContain(GUID)
  })

  it('is deterministic', () => {
    expect(encodeRouteGuid(GUID)).toBe(encodeRouteGuid(GUID))
  })

  it('gives different tokens for different guids', () => {
    expect(encodeRouteGuid(GUID)).not.toBe(encodeRouteGuid('3f2504e0-4f89-11d3-9a0c-0305e82c3302'))
  })

  it('leaves an empty value alone', () => {
    expect(encodeRouteGuid('')).toBe('')
    expect(decodeRouteGuid('')).toBeNull()
  })

  it('still accepts legacy raw guid links (lower-cased)', () => {
    expect(decodeRouteGuid(GUID.toUpperCase())).toBe(GUID)
  })

  it('treats values without our prefix as plain ids (legacy / demo ids)', () => {
    expect(decodeRouteGuid('post-1')).toBe('post-1')
  })

  it('falls back to the raw value for a malformed token instead of throwing', () => {
    expect(decodeRouteGuid('x_***not base64***')).toBe('x_***not base64***')
  })
})
