<script setup lang="ts">
import { PencilSquareIcon } from '@heroicons/vue/24/outline'
import { computed, watch } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import PostCard from '@/components/PostCard.vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { secondReaderService } from '@/services/secondReaderService'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'

const { t } = useI18n()
const authStore = useAuthStore()
const demoData = useDemoDataStore()
const { posts: demoPosts } = storeToRefs(demoData)

const accountId = computed(() => authStore.userProfile?.accountId || '')

const { items, loading, loadingMore, error, failedMore, sentinel, reset, retry } =
  useInfiniteList<ReadingPostDto>(async (page, pageSize) => {
    if (!accountId.value || isDemoMode) return []
    return (await secondReaderService.getPostsByAccountId(accountId.value, page, pageSize)).data
  })

const list = computed(() =>
  isDemoMode ? demoPosts.value.filter((p) => p.accountId === accountId.value) : items.value
)
const replacePost = (next: ReadingPostDto) => {
  const i = items.value.findIndex((p) => p.id === next.id)
  if (i >= 0) items.value[i] = next
}

watch(accountId, () => void reset(), { immediate: true })
</script>

<template>
  <p v-if="error" class="error">{{ t('posts.me.loadFailed') }}</p>
  <p v-else-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>
  <p v-else-if="!list.length" class="state"><PencilSquareIcon class="icon" />{{ t('posts.me.empty') }}</p>
  <ul v-else class="list">
    <PostCard v-for="post in list" :key="post.id" :post="post" @update="replacePost" />
  </ul>
  <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
  <p v-if="loadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
  <button v-else-if="failedMore" type="button" class="btn btn-sm" @click="retry">{{ t('common.state.retryLoad') }}</button>
</template>
