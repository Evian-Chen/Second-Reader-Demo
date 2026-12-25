<script setup lang="ts">
import { ref } from 'vue'
import { SignIn } from '@clerk/vue'
import { useAuthStore } from '@/stores/auth'
import { useRouter } from 'vue-router'
import { authMode } from '@/config/auth'
import { useI18n } from 'vue-i18n'
import ThemeToggle from '@/components/ThemeToggle.vue'

defineOptions({ name: 'LoginView' })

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

    <div v-else class="card login-card stack">
      <h1 class="login-title">SecondReader</h1>

      <label class="field">
        {{ t('auth.login.tokenLabel') }}
        <textarea
          v-model="token"
          class="input"
          rows="5"
          :placeholder="t('auth.login.tokenPlaceholder')"
          @keyup.ctrl.enter="devLogin"
        />
      </label>

      <p v-if="errorMessage" class="banner banner-danger">{{ errorMessage }}</p>

      <button type="button" class="btn btn-primary btn-block" :disabled="isLoading" @click="devLogin">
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
  padding: 10vh var(--space-4) var(--space-4);
  background: var(--surface-2);
}
.login-card {
  width: 100%;
  max-width: 400px;
  padding: var(--space-6);
}
.login-title {
  color: var(--brand);
  text-align: center;
}
/* 與 app header 內的位置一致 */
.login-theme {
  position: fixed;
  top: calc((var(--header-h) - var(--control)) / 2);
  right: var(--space-4);
}
</style>
