import axios, { type AxiosError } from 'axios'
import type { ErrorResponseDTO } from '@/api/types/ErrorResponseDTO.ts'
import { getAuthToken } from '@/api/authToken'

/** 後端回 401（token 無效或過期）時由 App.vue 接手登出並導向登入頁。 */
export const UNAUTHORIZED_EVENT = 'second-reader:unauthorized'

const api = axios.create({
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
  return config
})

api.interceptors.response.use(
  (response) => response,
  (error: AxiosError<ErrorResponseDTO>) => {
    if (error.response?.status === 401 && error.config?.headers?.Authorization) {
      window.dispatchEvent(new Event(UNAUTHORIZED_EVENT))
    }
    return Promise.reject(error)
  }
)

export default api
