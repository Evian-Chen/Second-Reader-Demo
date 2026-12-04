import { createI18n } from 'vue-i18n'
import zhTW from './locales/zh-TW'
import en from './locales/en'

export type AppLocale = 'zh-TW' | 'en'
export const SUPPORTED_LOCALES: AppLocale[] = ['zh-TW', 'en']
const STORAGE_KEY = 'locale'

function detectLocale(): AppLocale {
  try {
    const saved = localStorage.getItem(STORAGE_KEY)
    if (saved === 'zh-TW' || saved === 'en') return saved
  } catch {
    // localStorage 不可用（隱私模式等）就退回瀏覽器語言
  }
  return typeof navigator !== 'undefined' && navigator.language.toLowerCase().startsWith('zh') ? 'zh-TW' : 'en'
}

export const i18n = createI18n({
  legacy: false,
  locale: detectLocale(),
  fallbackLocale: 'zh-TW',
  messages: { 'zh-TW': zhTW, en },
})

/** 目前語系（可在 .ts 檔內使用；元件內請用 useI18n） */
export const currentLocale = (): AppLocale => i18n.global.locale.value as AppLocale

/** 在 .ts 檔內翻譯（元件內請用 useI18n 的 t） */
export const translate = (key: string, named?: Record<string, unknown>): string =>
  named ? i18n.global.t(key, named) : i18n.global.t(key)

/** 切換語言、記住選擇，並同步 <html lang> */
export function setLocale(locale: AppLocale) {
  i18n.global.locale.value = locale
  try {
    localStorage.setItem(STORAGE_KEY, locale)
  } catch {
    // ignore
  }
  if (typeof document !== 'undefined') document.documentElement.lang = locale
}

if (typeof document !== 'undefined') document.documentElement.lang = currentLocale()
