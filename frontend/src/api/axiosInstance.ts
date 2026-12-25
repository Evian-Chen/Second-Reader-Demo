import axios, { type AxiosError } from 'axios'
import type { ErrorResponseDTO } from '@/api/types/ErrorResponseDTO.ts'
import { getAuthToken } from '@/api/authToken'
import { useServerStatusStore } from '@/stores/serverStatus'

declare module 'axios' {
  interface InternalAxiosRequestConfig {
    /** 結束「等待回應」計時（見 stores/serverStatus） */
    stopTracking?: () => void
  }
}

/** 後端回 401（token 無效或過期）時由 App.vue 接手登出並導向登入頁。 */
export const UNAUTHORIZED_EVENT = 'second-reader:unauthorized'

const api = axios.create({
  // 正式站為空字串：走同網域的 /api，由 Vercel 轉送到後端（見 vercel.json），不需要跨網域預檢
  baseURL: import.meta.env.VITE_API_BASE_URL,
  headers: {
    'Content-Type': 'application/json',
  },
})

api.interceptors.request.use(async (config) => {
  if (config.data instanceof FormData) {
    // 讓瀏覽器帶上 multipart boundary，勿沿用預設的 application/json
    delete (config.headers as { 'Content-Type'?: string })['Content-Type']
  }
  const token = await getAuthToken()
  if (token) {
    config.headers.Authorization = `Bearer ${token}`
  }
  // 上傳照片辨識本來就比較久，不當成伺服器喚醒
  if (!(config.data instanceof FormData)) config.stopTracking = useServerStatusStore().track()
  return config
})

api.interceptors.response.use(
  (response) => {
    response.config.stopTracking?.()
    return response
  },
  (error: AxiosError<ErrorResponseDTO>) => {
    error.config?.stopTracking?.()
    if (error.response?.status === 401 && error.config?.headers?.Authorization) {
      window.dispatchEvent(new Event(UNAUTHORIZED_EVENT))
    }
    return Promise.reject(error)
  }
)

export default api
