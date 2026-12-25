import { describe, expect, it } from 'vitest'
import zhTW from '../locales/zh-TW'
import en from '../locales/en'
import { KNOWN_NOTIFICATION_TYPES } from '@/utils/notifications'

function keys(obj: Record<string, unknown>, prefix = ''): string[] {
  return Object.entries(obj).flatMap(([k, v]) =>
    v && typeof v === 'object' ? keys(v as Record<string, unknown>, `${prefix}${k}.`) : [`${prefix}${k}`]
  )
}

/** 取出字串裡的 {name} 佔位符（排序後比較，確保兩種語言用同一組參數） */
function placeholders(s: string): string[] {
  return [...s.matchAll(/\{(\w+)\}/g)].map((m) => m[1]!).sort()
}

function get(obj: Record<string, unknown>, path: string): string {
  return path.split('.').reduce<unknown>((o, k) => (o as Record<string, unknown>)[k], obj) as string
}

describe('locales', () => {
  it('zh-TW and en have exactly the same keys', () => {
    expect(keys(en).sort()).toEqual(keys(zhTW).sort())
  })

  it('every key uses the same placeholders in both locales', () => {
    for (const k of keys(zhTW)) {
      // 英文可用「單數 | 複數」，每一種都要有同樣的參數
      for (const form of get(en, k).split(' | ')) expect(placeholders(form), k).toEqual(placeholders(get(zhTW, k)))
    }
  })

  it('no message is empty', () => {
    for (const k of keys(zhTW)) expect(get(zhTW, k).trim(), `zh-TW ${k}`).not.toBe('')
    for (const k of keys(en)) expect(get(en, k).trim(), `en ${k}`).not.toBe('')
  })

  it('every notification type has a message in both locales', () => {
    for (const type of KNOWN_NOTIFICATION_TYPES) {
      expect(zhTW.notification.types).toHaveProperty(type)
      expect(en.notification.types).toHaveProperty(type)
    }
  })

  it('every backend error code has a message in both locales', async () => {
    const fs = await import('node:fs')
    const path = await import('node:path')
    const src = fs.readFileSync(path.resolve(__dirname, '../../../../backend/Exceptions/ErrorCodes.cs'), 'utf-8')
    const codes = [...src.matchAll(/const string \w+ = "([A-Z_]+)";/g)].map((m) => m[1]!)
    expect(codes.length).toBeGreaterThan(40)
    for (const code of codes) {
      expect(zhTW.errors, code).toHaveProperty(code)
      expect(en.errors, code).toHaveProperty(code)
    }
  })
})
