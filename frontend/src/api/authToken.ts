import { getToken } from '@clerk/vue'
import { authMode, DEV_TOKEN_STORAGE_KEY } from '@/config/auth'

/** 取得目前要送給後端的 Bearer token；未登入回傳 null。 */
export async function getAuthToken(): Promise<string | null> {
  if (authMode === 'dev') {
    return localStorage.getItem(DEV_TOKEN_STORAGE_KEY) || null
  }
  try {
    // Clerk 會自動快取並在過期前更新 session token
    return await getToken()
  } catch {
    return null
  }
}
