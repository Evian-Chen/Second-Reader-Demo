import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'

const getAuthToken = vi.fn()
const getMe = vi.fn()

vi.mock('@/api/authToken', () => ({ getAuthToken: () => getAuthToken() }))
vi.mock('@/services/secondReaderService', () => ({ secondReaderService: { getMe: () => getMe() } }))
vi.mock('@/config/demoMode', () => ({ isDemoMode: false }))
vi.mock('@/config/auth', () => ({ authMode: 'dev', DEV_TOKEN_STORAGE_KEY: 'second_reader_token', clerkPublishableKey: '' }))

import { useAuthStore } from '../auth'

const me = (withProfile: boolean) => ({
  data: { accountId: 'alice', email: 'a@x.com', userProfile: withProfile ? { displayName: 'Alice' } : null },
})

/** 新版 Node 內建了需要檔案路徑才能用的實驗性 localStorage，會蓋掉 jsdom 的；測試改用記憶體版本 */
function memoryStorage(): Storage {
  const data = new Map<string, string>()
  return {
    get length() { return data.size },
    clear: () => data.clear(),
    getItem: (k) => data.get(k) ?? null,
    key: (i) => [...data.keys()][i] ?? null,
    removeItem: (k) => void data.delete(k),
    setItem: (k, v) => void data.set(k, String(v)),
  }
}

beforeEach(() => {
  vi.stubGlobal('localStorage', memoryStorage())
  setActivePinia(createPinia())
  getAuthToken.mockReset()
  getMe.mockReset()
})

describe('auth store', () => {
  it('is logged out when there is no token and never calls the API', async () => {
    getAuthToken.mockResolvedValue(null)
    const auth = useAuthStore()

    await auth.checkAuth()

    expect(auth.isLoggedIn).toBe(false)
    expect(auth.userProfile).toBeNull()
    expect(getMe).not.toHaveBeenCalled()
  })

  it('loads the user when a token is accepted by the backend', async () => {
    getAuthToken.mockResolvedValue('tok')
    getMe.mockResolvedValue(me(true))
    const auth = useAuthStore()

    await auth.checkAuth()

    expect(auth.isLoggedIn).toBe(true)
    expect(auth.userProfile?.accountId).toBe('alice')
    expect(auth.isInitialized).toBe(true)
  })

  it('treats a rejected token (401 etc.) as logged out', async () => {
    getAuthToken.mockResolvedValue('expired')
    getMe.mockRejectedValue(new Error('401'))
    const auth = useAuthStore()

    await auth.checkAuth()

    expect(auth.isLoggedIn).toBe(false)
    expect(auth.userProfile).toBeNull()
    expect(auth.isInitialized).toBe(true)           // 即使失敗，路由守衛也不會永遠等下去
  })

  it('asks for first-time profile setup only when logged in without a profile', async () => {
    getAuthToken.mockResolvedValue('tok')
    const auth = useAuthStore()
    expect(auth.needsProfileSetup).toBe(false)       // 還沒登入

    getMe.mockResolvedValue(me(false))
    await auth.checkAuth()
    expect(auth.needsProfileSetup).toBe(true)

    getMe.mockResolvedValue(me(true))
    await auth.checkAuth()
    expect(auth.needsProfileSetup).toBe(false)
  })

  it('stores and trims the dev token, and logout clears it and the local state', async () => {
    getAuthToken.mockResolvedValue('tok')
    getMe.mockResolvedValue(me(true))
    const auth = useAuthStore()

    auth.setDevToken('  user_dev_001  ')
    expect(auth.getDevToken()).toBe('user_dev_001')

    await auth.checkAuth()
    await auth.logout()

    expect(auth.getDevToken()).toBe('')
    expect(auth.isLoggedIn).toBe(false)
    expect(auth.userProfile).toBeNull()
  })

  it('can log in again after a logout', async () => {
    getAuthToken.mockResolvedValue('tok')
    getMe.mockResolvedValue(me(true))
    const auth = useAuthStore()
    await auth.checkAuth()
    await auth.logout()

    await auth.checkAuth()

    expect(auth.isLoggedIn).toBe(true)
  })
})
