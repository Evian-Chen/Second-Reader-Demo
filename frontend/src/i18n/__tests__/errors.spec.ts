import { afterEach, describe, expect, it } from 'vitest'
import { setLocale } from '@/i18n'
import { errorMessage } from '../errors'

const apiError = (code?: string) => ({ response: { data: { error: 'English dev message', code } }, request: {} })

describe('errorMessage', () => {
  afterEach(() => setLocale('zh-TW'))

  it('translates a known backend error code in the current language', () => {
    setLocale('en')
    const en = errorMessage(apiError('CART_BOOK_RESERVED_BY_OTHERS'))
    setLocale('zh-TW')
    const zh = errorMessage(apiError('CART_BOOK_RESERVED_BY_OTHERS'))

    expect(en).not.toBe(zh)
    expect(en).not.toMatch(/^errors\./)
    expect(zh).not.toMatch(/^errors\./)
  })

  it('never shows the backend english message to the user', () => {
    expect(errorMessage(apiError('CART_EMPTY'))).not.toContain('English dev message')
    expect(errorMessage(apiError(undefined))).not.toContain('English dev message')
  })

  it('reports a network problem when there was no response', () => {
    setLocale('en')
    const network = errorMessage({ request: {} })
    expect(network).toBe(errorMessage({ request: {} }, 'cart.checkoutFailed'))   // 斷線時不使用備援文案
    expect(network).not.toBe(errorMessage(new Error('boom')))
  })

  it('uses the caller fallback when the code is unknown', () => {
    const msg = errorMessage(apiError('NOT_A_REAL_CODE'), 'cart.checkoutFailed')
    expect(msg).not.toMatch(/^cart\./)
    expect(msg).not.toBe(errorMessage(apiError('NOT_A_REAL_CODE')))   // 不同於通用 UNKNOWN
  })

  it('falls back to the generic message for anything else', () => {
    const generic = errorMessage(new Error('boom'))
    expect(generic).not.toMatch(/^errors\./)
    expect(errorMessage(null)).toBe(generic)
    expect(errorMessage(undefined, 'does.not.exist')).toBe(generic)
  })
})
