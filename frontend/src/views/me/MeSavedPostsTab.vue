<script setup lang="ts">
import { BookmarkIcon } from '@heroicons/vue/24/outline'
import { useQuery } from '@tanstack/vue-query'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import LoadingState from '@/components/LoadingState.vue'
import PostCard from '@/components/PostCard.vue'
import { useLoadError } from '@/queries/errors'
import { mySavedPosts } from '@/queries/options'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const authStore = useAuthStore()
const query = useQuery(computed(() => mySavedPosts(authStore.isLoggedIn)))
/** 取消收藏就立刻從清單拿掉 */
const list = computed(() => query.data.value?.map((s) => s.post).filter((p) => p.savedByMe !== false))
const error = useLoadError(query, 'posts.me.savedLoadFailed')
</script>


<template>
  <p v-if="error" class="error">{{ error }}</p>
  <LoadingState v-else-if="!list" variant="list" />
  <p v-else-if="!list.length" class="state"><BookmarkIcon class="icon" />{{ t('posts.me.savedEmpty') }}</p>
  <ul v-else class="list">
    <PostCard v-for="post in list" :key="post.id" :post="post" />
  </ul>
</template>
