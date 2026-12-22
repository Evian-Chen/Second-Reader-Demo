<script setup lang="ts">
import FollowList from '@/components/FollowList.vue'
import { useAuthStore } from '@/stores/auth'

defineProps<{ kind: 'followers' | 'following' }>()
const authStore = useAuthStore()
</script>

<template>
  <FollowList :account-id="authStore.userProfile?.accountId ?? ''" :kind="kind" />
</template>
