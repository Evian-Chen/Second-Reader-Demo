import './assets/main.css'

import { createApp } from 'vue'
import { createPinia } from 'pinia'
import { clerkPlugin } from '@clerk/vue'
import { VueQueryPlugin } from '@tanstack/vue-query'

import App from './App.vue'
import router from './router'
import { isPreloading, preloadViews } from './router/preload'
import { queryClient } from './queries/client'
import { i18n } from './i18n'
import { authMode, clerkPublishableKey } from '@/config/auth'
import { isDemoMode } from '@/config/demoMode'

const app = createApp(App)

app.use(createPinia())
app.use(router)
app.use(i18n)
app.use(VueQueryPlugin, { queryClient })

if (authMode === 'clerk' && !isDemoMode) {
  if (!clerkPublishableKey) {
    throw new Error(
      '缺少 VITE_CLERK_PUBLISHABLE_KEY。請在 frontend/.env.local 設定，或設 VITE_AUTH_MODE=dev 使用開發模式登入。'
    )
  }
  app.use(clerkPlugin, { publishableKey: clerkPublishableKey })
}

// 重新部署後，還開著舊版頁面的人會載不到舊的檔案；重新載入一次就會拿到新版
window.addEventListener('vite:preloadError', (event) => {
  if (isPreloading()) return
  const KEY = 'reloaded_for_new_version'
  const last = Number(sessionStorage.getItem(KEY) ?? 0)
  if (Date.now() - last < 60_000) return // 剛重新載入過仍失敗（例如斷線），不要無限重整
  sessionStorage.setItem(KEY, String(Date.now()))
  event.preventDefault()
  window.location.reload()
})

app.mount('#app')

void router.isReady().then(() => preloadViews(router))
