<script setup lang="ts">
import { ArrowLeftIcon } from '@heroicons/vue/24/outline'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import type { ReadingPostDto } from '@/api/types/secondReader'
import CommentSection from '@/components/post/CommentSection.vue'
import PostArticle from '@/components/post/PostArticle.vue'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { useDemoDataStore } from '@/stores/demoData'
import { decodeRouteGuid } from '@/utils/routeObfuscation'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const demoData = useDemoDataStore()

const postId = computed(() => decodeRouteGuid(String(route.params.postId ?? '')) ?? '')
const post = ref<ReadingPostDto | null>(null)
const error = ref('')

const fetchPost = async (id: string) => {
  if (isDemoMode) return demoData.posts.find((p) => p.id === id) ?? null
  return (await secondReaderService.getPostById(id)).data
}

const load = async (id: string) => {
  post.value = null
  error.value = ''
  if (!id) {
    error.value = t('posts.detail.notFound')
    return
  }
  try {
    const data = await fetchPost(id)
    if (id !== postId.value) return
    post.value = data
    if (!data) error.value = t('posts.detail.missing')
  } catch (err) {
    if (id === postId.value) error.value = errorMessage(err, 'posts.detail.loadFailed')
  }
}

/** 留言變動後更新計數；失敗時保留目前畫面 */
const refresh = async () => {
  const id = postId.value
  try {
    const data = await fetchPost(id)
    if (data && id === postId.value) post.value = data
  } catch {
    // 計數只是輔助資訊
  }
}

watch(postId, load, { immediate: true })
</script>

<template>
  <div class="page">
    <button type="button" class="btn btn-text back" @click="router.back()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>

    <p v-if="error" class="error">{{ error }}</p>
    <template v-else>
      <p v-if="!post" class="state">{{ t('common.state.loading') }}</p>
      <PostArticle v-else :post="post" @update="post = $event" />
      <!-- 與貼文同時開始載入，貼文出現後才顯示 -->
      <CommentSection v-show="post" :key="postId" :post-id="postId" :count="post?.commentCount ?? 0" @changed="refresh" />
    </template>
  </div>
</template>
