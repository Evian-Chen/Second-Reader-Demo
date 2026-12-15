<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { formatDateTime } from '@/i18n/format'
import { secondReaderService } from '@/services/secondReaderService'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { useUiStore } from '@/stores/ui'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'

const { t } = useI18n()
const authStore = useAuthStore()
const uiStore = useUiStore()
const demoData = useDemoDataStore()
const { posts: demoPosts } = storeToRefs(demoData)

const list = ref<ReadingPostDto[]>([])
const loading = ref(false)
const error = ref('')

const accountId = computed(() => authStore.userProfile?.accountId || '')

const load = async () => {
  if (!accountId.value) {
    return
  }
  if (isDemoMode) {
    list.value = demoPosts.value.filter((p) => p.accountId === accountId.value)
    return
  }
  loading.value = true
  error.value = ''
  try {
    const { data } = await secondReaderService.getPostsByAccountId(accountId.value)
    list.value = data
  } catch (err) {
    list.value = []
    error.value = errorMessage(err, 'posts.me.loadFailed')
  } finally {
    loading.value = false
  }
}

watch(
  () => [uiStore.postFeedTick, accountId],
  () => {
    void load()
  }
)

watch(
  () => demoPosts.value,
  () => {
    if (isDemoMode) {
      void load()
    }
  },
  { deep: true }
)

onMounted(() => {
  void load()
})
</script>

<template>
  <div>
    <p v-if="error" class="error">{{ error }}</p>
    <p v-else-if="loading && !isDemoMode" class="muted">{{ t('common.state.loading') }}</p>
    <p v-else-if="!list.length" class="empty">{{ t('posts.me.empty') }}</p>
    <ul v-else class="post-list">
      <li v-for="post in list" :key="post.id" class="post-card">
        <h3>{{ post.title }}</h3>
        <p class="excerpt">{{ post.content }}</p>
        <p class="meta">{{ t('posts.me.meta', { rating: post.rating, likes: post.likes, comments: post.commentCount }) }}</p>
        <p class="time">{{ formatDateTime(post.updatedAt) }}</p>
      </li>
    </ul>
  </div>
</template>

<style scoped>
.error { color: var(--danger); }
.muted, .empty { color: var(--text-muted); }
.post-list { list-style: none; padding: 0; margin: 0; display: grid; gap: 0.75rem; }
.post-card { background: var(--surface); border: 1px solid var(--border); border-radius: 12px; padding: 14px; }
.post-card h3 { font-weight: 700; margin-bottom: 8px; }
.excerpt { color: var(--text-2); }
.meta { color: var(--text-muted); font-size: 13px; margin-top: 6px; }
.time { color: var(--text-faint); font-size: 12px; margin-top: 4px; }
</style>
