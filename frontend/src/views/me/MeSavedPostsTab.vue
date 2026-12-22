<script setup lang="ts">
import { BookmarkIcon } from '@heroicons/vue/24/outline'
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import PostCard from '@/components/PostCard.vue'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'

const { t } = useI18n()
const demoData = useDemoDataStore()
const serverList = ref<ReadingPostDto[]>([])
const loading = ref(false)
const error = ref('')

const list = computed(() => (isDemoMode ? demoData.posts.filter((p) => p.savedByMe) : serverList.value))

/** 取消收藏就從清單拿掉 */
const onUpdate = (next: ReadingPostDto) => {
  serverList.value = serverList.value
    .map((p) => (p.id === next.id ? next : p))
    .filter((p) => p.savedByMe !== false)
}

onMounted(async () => {
  if (isDemoMode) return
  loading.value = true
  try {
    const { data } = await secondReaderService.getSavedPosts()
    serverList.value = data.map((s) => s.post)
  } catch (err) {
    error.value = errorMessage(err, 'posts.me.savedLoadFailed')
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <p v-if="error" class="error">{{ error }}</p>
  <p v-else-if="loading" class="state">{{ t('common.state.loading') }}</p>
  <p v-else-if="!list.length" class="state"><BookmarkIcon class="icon" />{{ t('posts.me.savedEmpty') }}</p>
  <ul v-else class="list">
    <PostCard v-for="post in list" :key="post.id" :post="post" @update="onUpdate" />
  </ul>
</template>
