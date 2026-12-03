import { describe, expect, it } from 'vitest'
import zhTW from '../locales/zh-TW'
import en from '../locales/en'
import { KNOWN_NOTIFICATION_TYPES } from '@/utils/notifications'

function keys(obj: Record<string, unknown>, prefix = ''): string[] {
  return Object.entries(obj).flatMap(([k, v]) =>
    v && typeof v === 'object' ? keys(v as Record<string, unknown>, `${prefix}${k}.`) : [`${prefix}${k}`]
  )
}

describe('locales', () => {
  it('zh-TW and en have exactly the same keys', () => {
    expect(keys(en).sort()).toEqual(keys(zhTW).sort())
  })

  it('every notification type has a message in both locales', () => {
    for (const type of KNOWN_NOTIFICATION_TYPES) {
      expect(zhTW.notification.types).toHaveProperty(type)
      expect(en.notification.types).toHaveProperty(type)
    }
  })
})
