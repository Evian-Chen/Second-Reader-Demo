<script setup lang="ts">
import { PencilSquareIcon } from '@heroicons/vue/24/outline'
import { computed, onMounted, ref, watch } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { formatDateTime } from '@/i18n/format'
import { secondReaderService } from '@/services/secondReaderService'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'

const { t } = useI18n()
const authStore = useAuthStore()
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
  accountId,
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
  <p v-if="error" class="error">{{ error }}</p>
  <p v-else-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>
  <p v-else-if="!list.length" class="state"><PencilSquareIcon class="icon" />{{ t('posts.me.empty') }}</p>
  <ul v-else class="list">
    <li v-for="post in list" :key="post.id" class="card stack">
      <h3>{{ post.title }}</h3>
      <p class="pre clamp-3">{{ post.content }}</p>
      <p class="muted">{{ t('posts.me.meta', { rating: post.rating, likes: post.likes, comments: post.commentCount }) }}</p>
      <p class="faint">{{ formatDateTime(post.updatedAt) }}</p>
    </li>
  </ul>
</template>
