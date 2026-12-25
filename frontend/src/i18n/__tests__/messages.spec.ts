import { afterEach, describe, expect, it } from 'vitest'
import { i18n, setLocale, SUPPORTED_LOCALES, translate } from '@/i18n'

function flatten(node: unknown, prefix = ''): [string, string][] {
  if (typeof node === 'string') return [[prefix, node]]
  return Object.entries(node as Record<string, unknown>).flatMap(([k, v]) => flatten(v, prefix ? `${prefix}.${k}` : k))
}

/** vue-i18n 把 @ 與 | 當成語法；沒跳脫時會整段畫不出來或只顯示一部分 */
describe('every message can actually be displayed', () => {
  afterEach(() => setLocale('zh-TW'))

  it.each(SUPPORTED_LOCALES)('%s', (locale) => {
    setLocale(locale)
    const wrong = flatten(i18n.global.getLocaleMessage(locale)).flatMap(([key, source]) => {
      const names = [...source.matchAll(/\{(\w+)\}/g)].map((m) => m[1]!)
      const params = Object.fromEntries(names.map((n) => [n, `<${n}>`]))
      const expected = source.replace(/\{'(.)'\}/g, '$1').replace(/\{(\w+)\}/g, '<$1>')
      try {
        const shown = translate(key, params)
        return shown === expected ? [] : [`${key}: ${shown}`]
      } catch (err) {
        return [`${key}: ${(err as Error).message}`]
      }
    })
    expect(wrong).toEqual([])
  })
})
