<script setup lang="ts">
import UserAvatar from '@/components/UserAvatar.vue'
import { MagnifyingGlassIcon, NewspaperIcon } from '@heroicons/vue/24/outline'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import LoadingState from '@/components/LoadingState.vue'
import PostCard from '@/components/PostCard.vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { isDemoMode } from '@/config/demoMode'
import { useLoadError } from '@/queries/errors'
import { postFeed } from '@/queries/options'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const authStore = useAuthStore()
const router = useRouter()

const feed = useInfiniteList(postFeed)
const { items: posts, loading, loadingMore, hasMore, failedMore, sentinel, loadMore } = feed
const error = useLoadError(feed, 'posts.feed.loadFailed')

const searchQuery = ref('')
const submitSearch = () => {
  const q = searchQuery.value.trim()
  if (q) void router.push({ name: 'search', query: { q, tab: 'posts' } })
}

const openCompose = () => {
  void router.push('/posts/new') // 未登入由路由守衛導向登入頁
}
</script>


<template>
  <div class="page">
    <header>
      <h1>{{ t('posts.feed.title') }}</h1>
      <p class="muted">{{ t('posts.feed.tagline') }}</p>
    </header>

    <div v-if="!isDemoMode && authStore.isInitialized && !authStore.isLoggedIn" class="banner">
      {{ t('posts.feed.guestBanner') }}
    </div>
    <p v-else-if="isDemoMode" class="banner banner-success">{{ t('posts.feed.demoBanner') }}</p>

    <form class="search-box" role="search" @submit.prevent="submitSearch">
      <MagnifyingGlassIcon class="icon-sm" />
      <input
        v-model="searchQuery"
        type="search"
        class="input input-pill"
        :placeholder="t('posts.feed.searchPlaceholder')"
        :aria-label="t('posts.feed.searchLabel')"
        maxlength="50"
      />
    </form>

    <button type="button" class="card card-link row composer" @click="openCompose">
      <UserAvatar :name="authStore.userProfile?.accountId ?? ''" :image-id="authStore.userProfile?.avatarImageId" />
      <span class="muted">{{ t('posts.feed.composerPlaceholder') }}</span>
    </button>

    <p v-if="error" class="error">{{ error }}</p>
    <LoadingState v-else-if="loading" variant="list" />

    <ul v-else class="list">
      <PostCard v-for="post in posts" :key="post.id" :post="post" />
    </ul>

    <template v-if="!loading && !error">
      <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
      <p v-if="loadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
      <button v-else-if="failedMore" type="button" class="btn btn-sm" @click="loadMore">
        {{ t('common.state.retryLoad') }}
      </button>
      <p v-else-if="!hasMore && posts.length > 0" class="state">{{ t('common.state.end') }}</p>
    </template>

    <p v-if="!loading && !error && posts.length === 0" class="state"><NewspaperIcon class="icon" />{{ t('posts.feed.empty') }}</p>
  </div>
</template>

<style scoped>
.composer {
  flex-wrap: nowrap;
  width: 100%;
  text-align: left;
  font: inherit;
}
</style>
