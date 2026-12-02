import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { secondReaderService } from '@/services/secondReaderService'
import type { UserDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { authMode, DEV_TOKEN_STORAGE_KEY } from '@/config/auth'
import { getAuthToken } from '@/api/authToken'
import { demoUser } from '@/data/demoMocks'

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
      const res = await secondReaderService.getMe()
      userProfile.value = res.data
      isLoggedIn.value = true
    } catch {
      userProfile.value = null
      isLoggedIn.value = false
    } finally {
      isInitialized.value = true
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
  }

  return {
    isLoggedIn,
    userProfile,
    isInitialized,
    needsProfileSetup,
    setDevToken,
    getDevToken,
    checkAuth,
    logout,
  }
})
