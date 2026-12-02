/// <reference types="vite/client" />
interface ImportMetaEnv {
  readonly VITE_API_BASE_URL: string
  /** 設為 "true" 時離線預覽、不強制登入、不阻擋需登入操作 */
  readonly VITE_DEMO_MODE?: string
  /** "clerk"（預設）使用 Clerk 登入；"dev" 本機開發用手動貼 token */
  readonly VITE_AUTH_MODE?: string
  /** Clerk Dashboard → API keys 的 Publishable key（pk_test_... / pk_live_...） */
  readonly VITE_CLERK_PUBLISHABLE_KEY?: string
}
