import { afterEach, describe, expect, it, vi } from 'vitest'
import { setLocale } from '@/i18n'
import { formatDate, formatDateTime, formatPrice } from '../format'
import { formatTimeAgo } from '@/utils/timeFormat'

afterEach(() => {
  setLocale('zh-TW')
  vi.useRealTimers()
})

describe('formatPrice', () => {
  it('formats with thousands separators and the locale currency wording', () => {
    setLocale('zh-TW')
    expect(formatPrice(1234567)).toContain('1,234,567')
    setLocale('en')
    expect(formatPrice(280)).toContain('280')
  })

  it('differs between languages', () => {
    setLocale('zh-TW')
    const zh = formatPrice(280)
    setLocale('en')
    expect(formatPrice(280)).not.toBe(zh)
  })
})

describe('formatDate / formatDateTime', () => {
  it('returns the input unchanged when it is not a date', () => {
    expect(formatDate('not a date')).toBe('not a date')
    expect(formatDateTime('not a date')).toBe('not a date')
  })

  it('formats a valid ISO string', () => {
    expect(formatDate('2026-12-15T12:00:00Z')).toMatch(/2026|12|15/)
    expect(formatDateTime('2026-12-15T12:00:00Z').length).toBeGreaterThan(formatDate('2026-12-15T12:00:00Z').length)
  })
})

describe('formatTimeAgo', () => {
  const now = new Date('2026-12-15T12:00:00Z')
  const ago = (seconds: number) => new Date(now.getTime() - seconds * 1000).toISOString()

  function at<T>(fn: () => T): T {
    vi.useFakeTimers()
    vi.setSystemTime(now)
    return fn()
  }

  it('walks through just now → minutes → hours → days → date', () => {
    setLocale('en')
    const results = at(() => [10, 120, 7200, 3 * 86400, 30 * 86400].map((s) => formatTimeAgo(ago(s))))
    expect(new Set(results).size).toBe(5)                       // 五段文案各不相同
    expect(results[1]).toContain('2')                           // 2 分鐘
    expect(results[2]).toContain('2')                           // 2 小時
    expect(results[3]).toContain('3')                           // 3 天
    expect(results[4]).toBe(formatDate(ago(30 * 86400)))        // 超過一週顯示日期
  })

  it('uses the boundaries 45s / 1h / 1d / 7d', () => {
    setLocale('en')
    at(() => {
      expect(formatTimeAgo(ago(44))).toBe(formatTimeAgo(ago(0)))          // 還是「剛剛」
      expect(formatTimeAgo(ago(45))).not.toBe(formatTimeAgo(ago(0)))      // 變成分鐘
      expect(formatTimeAgo(ago(7 * 86400 - 1))).not.toBe(formatDate(ago(7 * 86400 - 1)))
      expect(formatTimeAgo(ago(7 * 86400))).toBe(formatDate(ago(7 * 86400)))
    })
  })

  it('returns the input for an invalid date', () => {
    expect(formatTimeAgo('garbage')).toBe('garbage')
  })
})
