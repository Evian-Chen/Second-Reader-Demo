<script setup lang="ts">
/**
 * 只在 Clerk 模式下掛載。Clerk 登入 / 登出狀態改變時，重新向後端取得使用者資料，
 * 並在登入完成後離開登入頁。
 */
import { watch } from 'vue'
import { useAuth } from '@clerk/vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'

const { isLoaded, isSignedIn, userId } = useAuth()
const authStore = useAuthStore()
const router = useRouter()
const route = useRoute()

watch(
  [isLoaded, isSignedIn, userId], // userId：直接切換成另一個帳號時也要更新
  async ([loaded, signedIn]) => {
    if (!loaded) return
    await authStore.checkAuth()
    if (signedIn && authStore.isLoggedIn && route.name === 'login') {
      await router.replace({ name: 'books' })
    }
  },
  { immediate: true }
)
</script>

<template><span hidden /></template>
