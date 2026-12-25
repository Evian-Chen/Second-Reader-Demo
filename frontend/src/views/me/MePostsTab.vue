<script setup lang="ts">
import { PencilSquareIcon } from '@heroicons/vue/24/outline'
import { useI18n } from 'vue-i18n'
import LoadingState from '@/components/LoadingState.vue'
import PostCard from '@/components/PostCard.vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { userPosts } from '@/queries/options'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const authStore = useAuthStore()
const { items: list, loading, loadingMore, error, failedMore, sentinel, loadMore } = useInfiniteList(() =>
  userPosts(authStore.userProfile?.accountId ?? '')
)
</script>


<template>
  <p v-if="error && !list.length" class="error">{{ t('posts.me.loadFailed') }}</p>
  <LoadingState v-else-if="loading" variant="list" />
  <p v-else-if="!list.length" class="state"><PencilSquareIcon class="icon" />{{ t('posts.me.empty') }}</p>
  <ul v-else class="list">
    <PostCard v-for="post in list" :key="post.id" :post="post" />
  </ul>
  <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
  <p v-if="loadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
  <button v-else-if="failedMore" type="button" class="btn btn-sm" @click="loadMore">{{ t('common.state.retryLoad') }}</button>
</template>
