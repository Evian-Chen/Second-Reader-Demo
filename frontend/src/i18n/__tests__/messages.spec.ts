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
    const wrong = flatten(i18n.global.getLocaleMessage(locale)).flatMap(([key, message]) => message.split(' | ').flatMap((source, form, forms) => {
      const names = [...source.matchAll(/\{(\w+)\}/g)].map((m) => m[1]!)
      // 「單數 | 複數」由數字 n 決定，其他情況 | 仍是錯誤
      const plural = forms.length === 2 && names.includes('n')
      const params = Object.fromEntries(names.map((n) => [n, n === 'n' && plural ? form + 1 : `<${n}>`]))
      const expected = source.replace(/\{'(.)'\}/g, '$1').replace(/\{(\w+)\}/g, (_, n: string) => String(params[n]))
      try {
        const shown = translate(key, params)
        return shown === expected ? [] : [`${key}: ${shown}`]
      } catch (err) {
        return [`${key}: ${(err as Error).message}`]
      }
    }))
    expect(wrong).toEqual([])
  })

  it('英文依數量使用單數或複數，0 用複數', () => {
    setLocale('en')
    const followers = (n: number) => translate('profile.stats.followers', { n })
    expect([0, 1, 2].map(followers)).toEqual(['0 followers', '1 follower', '2 followers'])
  })
})
