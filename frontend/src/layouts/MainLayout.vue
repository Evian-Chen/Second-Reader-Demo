<script setup lang="ts">
import { ref } from 'vue'
import TheNavbar from '@/components/layout/TheNavbar.vue'
import EditProfileModal from '@/components/modals/EditProfileModal.vue'
import { useAuthStore } from '@/stores/auth'

const authStore = useAuthStore()
// 第一次登入尚未建立個人資料時自動跳出設定視窗（可先關閉，之後在「我的」頁面也能設定）
const profilePromptDismissed = ref(false)
</script>

<template>
  <div class="layout-wrapper">
    <TheNavbar />
    <EditProfileModal
      :open="authStore.needsProfileSetup && !profilePromptDismissed"
      @close="profilePromptDismissed = true"
    />
    <main class="layout-content">
      <div class="page-shell">
        <router-view />
      </div>
    </main>
  </div>
</template>

<style scoped>
.layout-wrapper {
  display: flex;
  flex-direction: column;
  min-height: 100vh;
  width: 100%;
}
.layout-content {
  flex: 1;
  width: 100%;
  background-color: var(--bg);
  padding: 0 0 0 var(--rail-w);
}
.page-shell {
  padding: var(--space-5) var(--space-5) var(--space-6);
}
@media (max-width: 768px) {
  .page-shell {
    padding: var(--space-4) var(--space-4) var(--space-6);
  }
}
</style>
