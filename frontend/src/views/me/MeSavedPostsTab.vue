<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import type { SavedPostDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { demoSavedPosts } from '@/data/demoMocks'

const { t } = useI18n()
const list = ref<SavedPostDto[]>([])
const loading = ref(false)
const error = ref('')

const load = async () => {
  if (isDemoMode) {
    list.value = [...demoSavedPosts]
    return
  }
  loading.value = true
  error.value = ''
  try {
    const { data } = await secondReaderService.getSavedPosts()
    list.value = data
  } catch (err) {
    list.value = []
    error.value = errorMessage(err, 'posts.me.savedLoadFailed')
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  void load()
})
</script>

<template>
  <div>
    <p v-if="error" class="error">{{ error }}</p>
    <p v-else-if="loading && !isDemoMode" class="muted">{{ t('common.state.loading') }}</p>
    <p v-else-if="!list.length" class="empty">{{ t('posts.me.savedEmpty') }}</p>
    <ul v-else class="list">
      <li v-for="(item, i) in list" :key="`${item.post.id}-${i}`" class="card">
        <p class="author">@{{ item.post.accountId }}</p>
        <h3>{{ item.post.title }}</h3>
        <p class="excerpt">{{ item.post.content }}</p>
        <p class="meta">{{ t('posts.card.stats', { likes: item.post.likes, comments: item.post.commentCount }) }}</p>
      </li>
    </ul>
  </div>
</template>

<style scoped>
.error { color: var(--danger); }
.muted, .empty { color: var(--text-muted); }
.list { list-style: none; padding: 0; margin: 0; display: grid; gap: 0.75rem; }
.card { background: var(--surface); border: 1px solid var(--border); border-radius: 12px; padding: 14px; }
.author { color: var(--text-muted); font-size: 13px; margin-bottom: 4px; }
h3 { font-weight: 700; margin-bottom: 6px; }
.excerpt { color: var(--text-2); font-size: 14px; }
.meta { color: var(--text-faint); font-size: 12px; margin-top: 8px; }
</style>
