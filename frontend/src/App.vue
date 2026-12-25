<script setup lang="ts">
import { RouterView, useRouter } from 'vue-router'
import { onMounted, onUnmounted, ref } from 'vue'
import { useAuthStore } from './stores/auth.ts'
import { authMode } from '@/config/auth'
import { isDemoMode } from '@/config/demoMode'
import { UNAUTHORIZED_EVENT } from '@/api/axiosInstance'
import ClerkAuthSync from '@/components/auth/ClerkAuthSync.vue'
import ServerWakingNotice from '@/components/ServerWakingNotice.vue'

const authStore = useAuthStore()
const router = useRouter()

// 第一次導覽完成前（可能在等登入狀態）顯示載入動畫
const routeReady = ref(false)
void router.isReady().finally(() => (routeReady.value = true))

// token 失效或過期：清除登入狀態並回到登入頁
const onUnauthorized = async () => {
  if (isDemoMode || !authStore.isLoggedIn) return
  await authStore.logout()
  void router.push('/login')
}

onMounted(async () => {
  window.addEventListener(UNAUTHORIZED_EVENT, onUnauthorized)
  // Clerk 模式由 ClerkAuthSync 在 Clerk 載入完成後呼叫 checkAuth
  if (authMode === 'dev' || isDemoMode) await authStore.checkAuth()
})

onUnmounted(() => window.removeEventListener(UNAUTHORIZED_EVENT, onUnauthorized))
</script>

<template>
  <ClerkAuthSync v-if="authMode === 'clerk' && !isDemoMode" />
  <ServerWakingNotice />
  <div v-if="!routeReady" class="loading-wrapper">
    <div class="loader"></div>
  </div>
  <RouterView v-else />
</template>

<style scoped>
body,
html,
#app {
  margin: 0;
  padding: 0;
  width: 100%;
}

.loading-wrapper {
  display: flex;
  justify-content: center;
  align-items: center;
  height: 100vh;
  width: 100vw;
}
.loader {
  position: relative;
  width: 120px;
  height: 90px;
  margin: 0 auto;
}

.loader:before {
  content: "";
  position: absolute;
  bottom: 30px;
  left: 50px;
  height: 30px;
  width: 30px;
  border-radius: 50%;
  background: var(--brand-2);
  animation: loading-bounce 0.5s ease-in-out infinite alternate;
}

.loader:after {
  content: "";
  position: absolute;
  right: 0;
  top: 0;
  height: 7px;
  width: 45px;
  border-radius: 4px;
  box-shadow: 0 5px 0 var(--surface-3), -35px 50px 0 var(--surface-3), -70px 95px 0 var(--surface-3);
  animation: loading-step 1s ease-in-out infinite;
}

@keyframes loading-bounce {
  0% {
    transform: scale(1, 0.7);
  }

  40% {
    transform: scale(0.8, 1.2);
  }

  60% {
    transform: scale(1, 1);
  }

  100% {
    bottom: 140px;
  }
}

@keyframes loading-step {
  0% {
    box-shadow: 0 10px 0 rgba(0, 0, 0, 0),
    0 10px 0 var(--surface-3),
    -35px 50px 0 var(--surface-3),
    -70px 90px 0 var(--surface-3);
  }

  100% {
    box-shadow: 0 10px 0 var(--surface-3),
    -35px 50px 0 var(--surface-3),
    -70px 90px 0 var(--surface-3),
    -70px 90px 0 rgba(0, 0, 0, 0);
  }
}

</style>
