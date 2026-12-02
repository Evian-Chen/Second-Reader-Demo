/**
 * 驗證模式：
 * - clerk（預設）：使用 Clerk 登入（支援 Google），向後端送出 Clerk session token。
 * - dev：本機開發用，手動貼上任意字串當作 Bearer token（需後端 Auth:UseDevFakeAuth=true）。
 */
export const authMode: 'clerk' | 'dev' = import.meta.env.VITE_AUTH_MODE === 'dev' ? 'dev' : 'clerk'

export const clerkPublishableKey: string = import.meta.env.VITE_CLERK_PUBLISHABLE_KEY ?? ''

export const DEV_TOKEN_STORAGE_KEY = 'second_reader_token'
