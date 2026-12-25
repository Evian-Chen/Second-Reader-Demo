import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { secondReaderService } from '@/services/secondReaderService'
import type { UserDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { authMode, DEV_TOKEN_STORAGE_KEY } from '@/config/auth'
import { getAuthToken } from '@/api/authToken'
import { demoUser } from '@/data/demoMocks'
import { setCacheOwner } from '@/queries/client'

type ClerkGlobal = { signOut?: () => Promise<void> }

export const useAuthStore = defineStore('auth', () => {
  const isLoggedIn = ref(false)
  const userProfile = ref<UserDto | null>(null)
  const isInitialized = ref(false)

  /** 已登入、但還沒完成首次個人資料設定（此時可選擇是否更改系統產生的 AccountId） */
  const needsProfileSetup = computed(
    () => !isDemoMode && isLoggedIn.value && !!userProfile.value && !userProfile.value.userProfile
  )

  /** dev 模式：手動貼上的 Bearer token */
  function setDevToken(newToken: string) {
    localStorage.setItem(DEV_TOKEN_STORAGE_KEY, newToken.trim())
  }

  function getDevToken() {
    return localStorage.getItem(DEV_TOKEN_STORAGE_KEY) || ''
  }

  let inflight: { token: string; promise: Promise<UserDto> } | null = null

  /** 啟動時路由守衛與 Clerk 同步會同時確認登入狀態：同一個 token 只送一次 /api/me */
  function fetchMe(token: string) {
    if (inflight?.token !== token) {
      const promise = secondReaderService.getMe().then((res) => res.data)
      const current = { token, promise }
      inflight = current
      const clear = () => {
        if (inflight === current) inflight = null
      }
      promise.then(clear, clear)
    }
    return inflight!.promise
  }

  /** 等到第一次登入狀態確認完成。公開頁面不會等它，需要知道「是否登入」的操作先呼叫這個。 */
  async function ready() {
    if (!isInitialized.value) await checkAuth()
    return isLoggedIn.value
  }

  /** 向後端確認目前登入狀態並取得使用者資料。登入、登出、token 失效後都可重複呼叫。 */
  async function checkAuth() {
    if (isDemoMode) {
      userProfile.value = { ...demoUser }
      isLoggedIn.value = true
      isInitialized.value = true
      return
    }

    try {
      const token = await getAuthToken()
      if (!token) {
        isLoggedIn.value = false
        userProfile.value = null
        return
      }
      userProfile.value = await fetchMe(token)
      isLoggedIn.value = true
    } catch {
      userProfile.value = null
      isLoggedIn.value = false
    } finally {
      isInitialized.value = true
      setCacheOwner(userProfile.value?.accountId ?? null)
    }
  }

  async function logout() {
    if (authMode === 'dev') {
      localStorage.removeItem(DEV_TOKEN_STORAGE_KEY)
    } else {
      const clerk = (window as unknown as { Clerk?: ClerkGlobal }).Clerk
      try {
        await clerk?.signOut?.()
      } catch {
        // 即使 Clerk 登出失敗，本地狀態仍然清除
      }
    }
    isLoggedIn.value = false
    userProfile.value = null
    setCacheOwner(null)
  }

  return {
    isLoggedIn,
    userProfile,
    isInitialized,
    needsProfileSetup,
    setDevToken,
    getDevToken,
    checkAuth,
    ready,
    logout,
  }
})
