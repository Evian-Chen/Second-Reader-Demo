<script setup lang="ts">
import { ArrowLeftIcon } from '@heroicons/vue/24/outline'
import { useQuery } from '@tanstack/vue-query'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import LoadingState from '@/components/LoadingState.vue'
import CommentSection from '@/components/post/CommentSection.vue'
import PostArticle from '@/components/post/PostArticle.vue'
import { useLoadError } from '@/queries/errors'
import { postDetail } from '@/queries/options'
import { decodeRouteGuid } from '@/utils/routeObfuscation'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()

const postId = computed(() => decodeRouteGuid(String(route.params.postId ?? '')) ?? '')
const query = useQuery(computed(() => postDetail(postId.value)))
const post = query.data
const loadError = useLoadError(query, 'posts.detail.loadFailed')
const error = computed(() => {
  if (!postId.value) return t('posts.detail.notFound')
  return post.value === null ? t('posts.detail.missing') : loadError.value
})
</script>


<template>
  <div class="page">
    <button type="button" class="btn btn-text back" @click="router.back()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>

    <p v-if="error" class="error">{{ error }}</p>
    <template v-else>
      <LoadingState v-if="!post" variant="list" />
      <PostArticle v-else :post="post" />
      <!-- 與貼文同時開始載入，貼文出現後才顯示 -->
      <CommentSection v-show="post" :key="postId" :post-id="postId" :count="post?.commentCount ?? 0" />
    </template>
  </div>
</template>
