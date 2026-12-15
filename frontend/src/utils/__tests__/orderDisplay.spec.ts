import { afterEach, describe, expect, it } from 'vitest'
import { setLocale } from '@/i18n'
import {
  bookConditionLabel,
  deliveryMethodLabel,
  deliveryMethodOptions,
  orderItemStatusLabel,
  orderStatusLabel,
  payMethodLabel,
  payMethodOptions,
} from '../orderDisplay'

afterEach(() => setLocale('zh-TW'))

describe('orderDisplay', () => {
  it('translates known codes', () => {
    setLocale('en')
    expect(payMethodLabel('Cash')).not.toBe('Cash'.toLowerCase())
    expect(orderItemStatusLabel('Pending')).not.toMatch(/^orders\./)
    expect(orderStatusLabel('Completed')).not.toMatch(/^orders\./)
  })

  it('shows the raw code for something it does not know', () => {
    expect(payMethodLabel('Bitcoin')).toBe('Bitcoin')
    expect(deliveryMethodLabel('Drone')).toBe('Drone')
    expect(orderItemStatusLabel('Teleported')).toBe('Teleported')
    expect(orderStatusLabel('Lost')).toBe('Lost')
  })

  it('shows a dash for an empty book condition', () => {
    expect(bookConditionLabel('')).toBe('—')
    expect(bookConditionLabel('Good')).not.toBe('Good'.toLowerCase())
  })

  it('option labels follow the language that is active when they are read', () => {
    setLocale('zh-TW')
    const zh = payMethodOptions.map((o) => o.label)
    setLocale('en')
    const en = payMethodOptions.map((o) => o.label)

    expect(zh).not.toEqual(en)
    expect(payMethodOptions.map((o) => o.value)).toEqual(['Cash', 'BankTransfer', 'Other'])
    expect(deliveryMethodOptions.map((o) => o.value)).toEqual(['FaceToFace', 'Mail', 'ConvenienceStore', 'Other'])
  })

  it('has a label in every language for every option', () => {
    for (const locale of ['zh-TW', 'en'] as const) {
      setLocale(locale)
      for (const o of [...payMethodOptions, ...deliveryMethodOptions]) {
        expect(o.label, `${locale} ${o.value}`).not.toMatch(/^orders\./)
        expect(o.label.trim()).not.toBe('')
      }
    }
  })
})
