<script setup lang="ts">
import { ref } from 'vue'
import { SignIn } from '@clerk/vue'
import { useAuthStore } from '@/stores/auth'
import { useRouter } from 'vue-router'
import { authMode } from '@/config/auth'
import { useI18n } from 'vue-i18n'
import ThemeToggle from '@/components/ThemeToggle.vue'

const authStore = useAuthStore()
const router = useRouter()
const { t } = useI18n()

// ---- dev 模式（VITE_AUTH_MODE=dev）：貼上任意字串當 Bearer token，需後端 Auth:UseDevFakeAuth=true ----
const token = ref(authStore.getDevToken())
const isLoading = ref(false)
const errorMessage = ref('')

const devLogin = async () => {
  if (!token.value.trim()) return alert(t('auth.login.tokenRequired'))

  isLoading.value = true
  errorMessage.value = ''
  try {
    authStore.setDevToken(token.value)
    await authStore.checkAuth()
    if (!authStore.isLoggedIn) {
      errorMessage.value = t('auth.login.tokenInvalid')
      return
    }
    await router.push('/books')
  } catch {
    errorMessage.value = t('auth.login.apiUnreachable')
  } finally {
    isLoading.value = false
  }
}
</script>

<template>
  <div class="login-page">
    <div class="login-theme"><ThemeToggle /></div>
    <!-- Clerk：Google 與其他登入方式在 Clerk Dashboard 設定；登入成功後由 ClerkAuthSync 同步到 store 並導向 -->
    <SignIn v-if="authMode === 'clerk'" routing="hash" fallback-redirect-url="/books" force-redirect-url="/books" />

    <div v-else class="login-card">
      <div class="login-header">
        <h2>SecondReader</h2>
      </div>

      <div class="form-group">
        <label>{{ t('auth.login.tokenLabel') }}</label>
        <textarea
          v-model="token"
          :placeholder="t('auth.login.tokenPlaceholder')"
          @keyup.ctrl.enter="devLogin"
        />
      </div>

      <div v-if="errorMessage" class="error-msg">
        {{ errorMessage }}
      </div>

      <button :disabled="isLoading" @click="devLogin">
        {{ isLoading ? t('auth.login.verifying') : t('auth.login.continue') }}
      </button>
    </div>
  </div>
</template>

<style scoped>
.login-page {
  display: flex;
  justify-content: center;
  align-items: flex-start;
  min-height: 100vh;
  padding-top: 10vh;
  background-color: var(--surface-2);
}

.login-card {
  width: 100%;
  max-width: 400px;
  background: var(--surface);
  padding: 2.5rem;
  border-radius: 16px;
}

.login-header {
  text-align: center;
  margin-bottom: 2rem;
}

.logo-emoji {
  font-size: 3rem;
  display: block;
  margin-bottom: 0.5rem;
}

h2 {
  color: var(--brand);
  font-weight: 700;
  margin: 0;
}

.form-group {
  margin-bottom: 1.25rem;
}

.error-msg {
  background-color: var(--danger-bg);
  color: var(--danger);
  padding: 0.75rem;
  border-radius: 8px;
  font-size: 0.875rem;
  margin-bottom: 1rem;
  border: 1px solid var(--danger-border);
  text-align: center;
}

label {
  display: block;
  font-size: 0.875rem;
  font-weight: 500;
  color: var(--text-muted);
  margin-bottom: 0.5rem;
}

textarea {
  width: 100%;
  padding: 0.75rem 1rem;
  border: 1px solid var(--border);
  border-radius: 8px;
  font-size: 1rem;
  transition: all 0.2s;
  min-height: 9rem;
  resize: vertical;
  font-family: inherit;
}

.login-card button {
  width: 100%;
  background: var(--brand);
  color: var(--on-brand);
  border: none;
  padding: 0.75rem;
  font-size: 1rem;
  font-weight: 600;
  border-radius: 8px;
  cursor: pointer;
  margin-top: 1rem;
  transition: opacity 0.2s;
}

.login-card button:hover:not(:disabled) {
  opacity: 0.9;
}

.login-card button:disabled {
  background: var(--surface-3);
  cursor: not-allowed;
}
</style>

.login-theme {
  position: fixed;
  top: 16px;
  right: 16px;
}
