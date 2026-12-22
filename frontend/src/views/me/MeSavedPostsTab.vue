<script setup lang="ts">
import { BookmarkIcon } from '@heroicons/vue/24/outline'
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
  <p v-if="error" class="error">{{ error }}</p>
  <p v-else-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>
  <p v-else-if="!list.length" class="state"><BookmarkIcon class="icon" />{{ t('posts.me.savedEmpty') }}</p>
  <ul v-else class="list">
    <li v-for="(item, i) in list" :key="`${item.post.id}-${i}`" class="card stack">
      <p class="faint">@{{ item.post.accountId }}</p>
      <h3>{{ item.post.title }}</h3>
      <p class="pre clamp-3">{{ item.post.content }}</p>
      <p class="muted">{{ t('posts.card.stats', { likes: item.post.likes, comments: item.post.commentCount }) }}</p>
    </li>
  </ul>
</template>
