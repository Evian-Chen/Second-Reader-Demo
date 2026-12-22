<script setup lang="ts">
import { MagnifyingGlassIcon, NewspaperIcon } from '@heroicons/vue/24/outline'
import PostCard from '@/components/PostCard.vue'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { notify } from '@/utils/toast'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { useRouter } from 'vue-router'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'

const { t } = useI18n()
const serverPosts = ref<ReadingPostDto[]>([])

const PAGE_SIZE = 20
const loading = ref(false)
const loadingMore = ref(false)
const hasMore = ref(true)
const nextPage = ref(1)
let feedToken = 0  // 重新整理時作廢尚未回來的舊請求
const sentinel = ref<HTMLElement | null>(null)
let observer: IntersectionObserver | null = null
const error = ref('')
const searchQuery = ref('')

const authStore = useAuthStore()
const router = useRouter()
const demoData = useDemoDataStore()
const { posts: demoPosts } = storeToRefs(demoData)

const displayPosts = computed(() => (isDemoMode ? demoPosts.value : serverPosts.value))
const submitSearch = () => {
  const q = searchQuery.value.trim()
  if (q) void router.push({ name: 'search', query: { q, tab: 'posts' } })
}
const replacePost = (next: ReadingPostDto) => {
  const i = serverPosts.value.findIndex((p) => p.id === next.id)
  if (i >= 0) serverPosts.value[i] = next
}

/** 從第一頁重新載入 */
const fetchPosts = async () => {
  if (isDemoMode) {
    return
  }
  const token = ++feedToken
  loading.value = true
  loadingMore.value = false
  error.value = ''
  try {
    const { data } = await secondReaderService.getPosts(1, PAGE_SIZE)
    if (token !== feedToken) return
    serverPosts.value = data
    nextPage.value = 2
    hasMore.value = data.length === PAGE_SIZE
  } catch (err) {
    if (token !== feedToken) return
    error.value = errorMessage(err, 'posts.feed.loadFailed')
    hasMore.value = false
  } finally {
    if (token === feedToken) loading.value = false
  }
  // 第一頁沒填滿畫面時，繼續往下載
  await nextTick()
  void maybeLoadMore()
}

/** 載入下一頁並接在尾端（以 id 去重，避免新貼文使分頁位移造成重複） */
const loadMore = async () => {
  if (isDemoMode || loading.value || loadingMore.value || !hasMore.value) return
  const token = feedToken
  loadingMore.value = true
  try {
    const { data } = await secondReaderService.getPosts(nextPage.value, PAGE_SIZE)
    if (token !== feedToken) return
    const seen = new Set(serverPosts.value.map((p) => p.id))
    serverPosts.value = [...serverPosts.value, ...data.filter((p) => !seen.has(p.id))]
    nextPage.value += 1
    hasMore.value = data.length === PAGE_SIZE
  } catch (err) {
    if (token !== feedToken) return
    notify.error(errorMessage(err, 'posts.feed.loadMoreFailed'))
    hasMore.value = false  // 停止自動重試；使用者可按「載入更多」
    loadMoreFailed.value = true
  } finally {
    if (token === feedToken) loadingMore.value = false
  }
}

const loadMoreFailed = ref(false)
const retryLoadMore = () => {
  loadMoreFailed.value = false
  hasMore.value = true
  void loadMore()
}

const maybeLoadMore = async () => {
  const el = sentinel.value
  if (!el || !hasMore.value) return
  if (el.getBoundingClientRect().top < window.innerHeight + 200) await loadMore()
}

const openCompose = () => {
  if (!isDemoMode && !authStore.isLoggedIn) {
    void router.push('/login')
    return
  }
  void router.push('/posts/new')
}

onMounted(() => {
  void fetchPosts()
  if (!isDemoMode) {
    observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting)) void loadMore()
      },
      { rootMargin: '200px' }
    )
  }
})

// sentinel 在載入中會被 v-else 的列表換掉，所以每次出現都要重新觀察
watch(sentinel, (el, old) => {
  if (old) observer?.unobserve(old)
  if (el) observer?.observe(el)
})

onBeforeUnmount(() => {
  observer?.disconnect()
  observer = null
})
</script>

<template>
  <div class="page">
    <header>
      <h1>{{ t('posts.feed.title') }}</h1>
      <p class="muted">{{ t('posts.feed.tagline') }}</p>
    </header>

    <div v-if="!isDemoMode && !authStore.isLoggedIn" class="banner">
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
      <div class="avatar">{{ (authStore.userProfile?.accountId || '?').slice(0, 1).toUpperCase() }}</div>
      <span class="muted">{{ t('posts.feed.composerPlaceholder') }}</span>
    </button>

    <p v-if="error" class="error">{{ error }}</p>
    <p v-else-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>

    <ul v-else class="list">
      <PostCard v-for="post in displayPosts" :key="post.id" :post="post" @update="replacePost" />
    </ul>

    <template v-if="!isDemoMode && !loading && !error">
      <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
      <p v-if="loadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
      <button v-else-if="loadMoreFailed" type="button" class="btn btn-sm" @click="retryLoadMore">
        {{ t('common.state.retryLoad') }}
      </button>
      <p v-else-if="!hasMore && displayPosts.length > 0" class="state">{{ t('common.state.end') }}</p>
    </template>

    <p v-if="!loading && !error && displayPosts.length === 0" class="state"><NewspaperIcon class="icon" />{{ t('posts.feed.empty') }}</p>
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
