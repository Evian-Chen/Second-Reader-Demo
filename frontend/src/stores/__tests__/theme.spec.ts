import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'

function memoryStorage(): Storage {
  const m = new Map<string, string>()
  return {
    get length() { return m.size },
    clear: () => m.clear(),
    getItem: (k) => m.get(k) ?? null,
    key: (i) => [...m.keys()][i] ?? null,
    removeItem: (k) => void m.delete(k),
    setItem: (k, v) => void m.set(k, String(v)),
  }
}

import { THEME_STORAGE_KEY, readStoredTheme, useThemeStore } from '../theme'

beforeEach(() => {
  vi.stubGlobal('localStorage', memoryStorage())
  document.documentElement.removeAttribute('data-theme')
  setActivePinia(createPinia())
})

describe('theme store', () => {
  it('沒選過一律淺色，不跟隨瀏覽器偏好', () => {
    expect(readStoredTheme()).toBe('light')
    expect(useThemeStore().theme).toBe('light')
    expect(document.documentElement.dataset.theme).toBe('light')
  })

  it('切換後寫入 <html data-theme> 與 localStorage', () => {
    const s = useThemeStore()
    s.toggle()
    expect(s.theme).toBe('dark')
    expect(document.documentElement.dataset.theme).toBe('dark')
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark')
    s.toggle()
    expect(document.documentElement.dataset.theme).toBe('light')
  })

  it('重新載入時還原上次的選擇；壞值回到淺色', () => {
    localStorage.setItem(THEME_STORAGE_KEY, 'dark')
    expect(readStoredTheme()).toBe('dark')
    localStorage.setItem(THEME_STORAGE_KEY, 'purple')
    expect(readStoredTheme()).toBe('light')
  })
})
