import './assets/main.css'

import { createApp } from 'vue'
import { createPinia } from 'pinia'
import { clerkPlugin } from '@clerk/vue'

import App from './App.vue'
import router from './router'
import { i18n } from './i18n'
import { authMode, clerkPublishableKey } from '@/config/auth'
import { isDemoMode } from '@/config/demoMode'

const app = createApp(App)

app.use(createPinia())
app.use(router)
app.use(i18n)

if (authMode === 'clerk' && !isDemoMode) {
  if (!clerkPublishableKey) {
    throw new Error(
      '缺少 VITE_CLERK_PUBLISHABLE_KEY。請在 frontend/.env.local 設定，或設 VITE_AUTH_MODE=dev 使用開發模式登入。'
    )
  }
  app.use(clerkPlugin, { publishableKey: clerkPublishableKey })
}

app.mount('#app')
