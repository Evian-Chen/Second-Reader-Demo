<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { notify } from '@/utils/toast'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { useRouter } from 'vue-router'
import { useUiStore } from '@/stores/ui'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'
import { demoPublicProfiles } from '@/data/demoMocks'
import { formatTimeAgo } from '@/utils/timeFormat'
import { encodeRouteGuid } from '@/utils/routeObfuscation'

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
const uiStore = useUiStore()
const demoData = useDemoDataStore()
const { posts: demoPosts } = storeToRefs(demoData)

const canAct = computed(() => isDemoMode || authStore.isLoggedIn)
const displayPosts = computed(() => (isDemoMode ? demoPosts.value : serverPosts.value))

const filteredPosts = computed(() => {
  const q = searchQuery.value.trim().toLowerCase()
  if (!q) return displayPosts.value
  return displayPosts.value.filter(
    (p) =>
      p.title.toLowerCase().includes(q) ||
      p.content.toLowerCase().includes(q) ||
      p.accountId.toLowerCase().includes(q)
  )
})

function displayAuthorName(accountId: string) {
  if (isDemoMode) return demoPublicProfiles[accountId]?.displayName || accountId
  return accountId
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

const like = async (e: Event, postId: string, delta: 1 | -1) => {
  e.stopPropagation()
  if (isDemoMode) {
    demoData.bumpPostLike(postId, delta)
    return
  }
  try {
    // 用後端回傳的最新貼文就地更新，不重載列表（否則已捲動載入的頁面會被重置）
    const { data } = await secondReaderService.likePost(postId, delta)
    const i = serverPosts.value.findIndex((p) => p.id === postId)
    if (i >= 0) serverPosts.value[i] = data
  } catch (err) {
    notify.error(errorMessage(err, 'posts.actionFailed'))
  }
}

const goPost = (postId: string) => {
  void router.push({ name: 'post-detail', params: { postId: encodeRouteGuid(postId) } })
}

const goProfile = (e: Event, accountId: string) => {
  e.stopPropagation()
  void router.push({ name: 'user-profile', params: { accountId } })
}

watch(
  () => uiStore.postFeedTick,
  () => {
    if (!isDemoMode) {
      void fetchPosts()
    }
  }
)

const openCompose = () => {
  if (!isDemoMode && !authStore.isLoggedIn) {
    void router.push('/login')
    return
  }
  uiStore.openPostComposer()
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
  <div class="feed-page">
    <header class="feed-hero">
      <h1>{{ t('posts.feed.title') }}</h1>
      <p class="tagline">{{ t('posts.feed.tagline') }}</p>
    </header>

    <div v-if="!isDemoMode && !authStore.isLoggedIn" class="banner soft">
      {{ t('posts.feed.guestBanner') }}
    </div>
    <p v-else-if="isDemoMode" class="banner demo">{{ t('posts.feed.demoBanner') }}</p>

    <div class="toolbar">
      <div class="search">
        <span class="search-ico" aria-hidden="true">🔍</span>
        <input
          v-model="searchQuery"
          type="search"
          class="search-input"
          :placeholder="t('posts.feed.searchPlaceholder')"
          :aria-label="t('posts.feed.searchLabel')"
        />
      </div>
    </div>

    <button type="button" class="composer-stub" @click="openCompose">
      <div class="stub-av">{{ (authStore.userProfile?.accountId || '?').slice(0, 1).toUpperCase() }}</div>
      <span class="stub-ph">{{ t('posts.feed.composerPlaceholder') }}</span>
    </button>

    <p v-if="error" class="err">{{ error }}</p>
    <p v-else-if="loading && !isDemoMode" class="muted">{{ t('common.state.loading') }}</p>

    <ul v-else class="feed">
      <li
        v-for="post in filteredPosts"
        :key="post.id"
        class="post"
        @click="goPost(post.id)"
      >
        <div class="post-head" @click.stop>
          <button
            type="button"
            class="av"
            :aria-label="t('posts.card.viewProfile', { name: post.accountId })"
            @click="goProfile($event, post.accountId)"
          >
            {{ post.accountId.slice(0, 1).toUpperCase() }}
          </button>
          <div class="post-meta">
            <p class="name" @click="goProfile($event, post.accountId)">
              {{ displayAuthorName(post.accountId) }}
            </p>
            <p class="time">@{{ post.accountId }} · {{ formatTimeAgo(post.updatedAt) }}</p>
          </div>
        </div>
        <h2 class="post-title">{{ post.title }}</h2>
        <p class="post-body">{{ post.content }}</p>
        <div class="chips">
          <span class="chip">{{ t('posts.card.rating', { rating: post.rating }) }}</span>
          <span class="chip">{{ t('posts.card.likes', { n: post.likes }) }}</span>
          <span class="chip">{{ t('posts.card.comments', { n: post.commentCount }) }}</span>
        </div>
        <div class="post-tools" @click.stop>
          <button
            type="button"
            class="tool"
            :disabled="!canAct"
            :title="!canAct ? t('posts.card.loginRequired') : t('posts.card.likeTitle')"
            @click="like($event, post.id, 1)"
          >
            {{ t('posts.card.like') }}
          </button>
          <button
            type="button"
            class="tool ghost"
            :disabled="!canAct"
            :title="!canAct ? t('posts.card.loginRequired') : t('posts.card.unlikeTitle')"
            @click="like($event, post.id, -1)"
          >
            {{ t('posts.card.unlike') }}
          </button>
          <button type="button" class="tool primary" @click="goPost(post.id)">
            {{ t('posts.card.viewPost') }}
            <span v-if="post.commentCount" class="cc">({{ post.commentCount }})</span>
          </button>
        </div>
      </li>
    </ul>

    <template v-if="!isDemoMode && !loading && !error">
      <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
      <p v-if="loadingMore" class="muted more">{{ t('common.state.loadingMore') }}</p>
      <button v-else-if="loadMoreFailed" type="button" class="tool more" @click="retryLoadMore">
        {{ t('common.state.retryLoad') }}
      </button>
      <p v-else-if="!hasMore && displayPosts.length > 0" class="muted more">{{ t('common.state.end') }}</p>
    </template>

    <p v-if="!loading && filteredPosts.length === 0" class="empty">{{ t('posts.feed.empty') }}</p>
  </div>
</template>

<style scoped>
.feed-page {
  max-width: 640px;
  margin: 0 auto;
  padding: 0 0 2.5rem;
}
.feed-hero h1 {
  font-size: 1.75rem;
  font-weight: 800;
  letter-spacing: -0.02em;
  color: var(--text);
  margin: 0 0 0.25rem;
}
.tagline {
  color: var(--text-muted);
  font-size: 0.95rem;
  margin: 0 0 1.25rem;
}
.banner {
  font-size: 0.9rem;
  padding: 0.65rem 0.9rem;
  border-radius: 10px;
  margin-bottom: 1rem;
}
.banner.soft {
  background: var(--info-bg);
  color: var(--info-text);
  border: 1px solid var(--info-border);
}
.banner.demo {
  background: var(--success-bg);
  color: var(--success-text);
  border: 1px solid var(--success-border);
}
.toolbar {
  margin-bottom: 0.9rem;
}
.search {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  background: var(--surface);
  border: 1px solid var(--border);
  border-radius: 999px;
  padding: 0.2rem 0.75rem 0.2rem 0.6rem;
}
.search-ico {
  opacity: 0.5;
  font-size: 0.95rem;
}
.search-input {
  flex: 1;
  min-width: 0;
  border: 0;
  background: transparent;
  padding: 0.5rem 0.2rem;
  font-size: 0.95rem;
  outline: none;
}
.composer-stub {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  width: 100%;
  text-align: left;
  background: var(--surface);
  border: 1px solid var(--border);
  border-radius: 12px;
  padding: 0.75rem 0.9rem;
  margin-bottom: 1.1rem;
  cursor: pointer;
  transition: border-color 0.15s, box-shadow 0.15s;
}
.composer-stub:hover {
  border-color: var(--accent);
  box-shadow: 0 2px 10px rgba(0, 0, 0, 0.04);
}
.stub-av {
  width: 40px;
  height: 40px;
  border-radius: 999px;
  background: var(--surface-3);
  color: var(--text-2);
  font-weight: 800;
  display: grid;
  place-items: center;
  font-size: 0.9rem;
}
.stub-ph {
  color: var(--text-faint);
  font-size: 0.95rem;
}
.err {
  color: var(--danger);
  margin: 0.5rem 0;
}
.muted {
  color: var(--text-muted);
}
.feed {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 1rem;
}
.post {
  background: var(--surface);
  border: 1px solid var(--border);
  border-radius: 16px;
  padding: 1.15rem 1.2rem 1rem;
  box-shadow: 0 1px 0 rgba(0, 0, 0, 0.04);
  cursor: pointer;
  transition: border-color 0.15s, box-shadow 0.15s;
}
.post:hover {
  border-color: var(--border-strong);
  box-shadow: 0 4px 14px rgba(0, 0, 0, 0.05);
}
.post-head {
  display: flex;
  gap: 0.7rem;
  align-items: center;
  margin-bottom: 0.75rem;
}
.av {
  width: 42px;
  height: 42px;
  border-radius: 999px;
  background: linear-gradient(145deg, var(--surface-2), var(--surface-3));
  color: var(--text);
  font-weight: 800;
  display: grid;
  place-items: center;
  flex-shrink: 0;
  font-size: 1.05rem;
  border: 0;
  cursor: pointer;
  padding: 0;
  font: inherit;
}
.post-meta {
  min-width: 0;
  text-align: left;
}
.post-meta .name {
  font-weight: 800;
  font-size: 0.95rem;
  margin: 0;
  color: var(--text);
  cursor: pointer;
  text-align: left;
  display: block;
  background: none;
  border: 0;
  padding: 0;
  font: inherit;
}
.post-meta .time {
  font-size: 0.8rem;
  color: var(--text-faint);
  margin: 0.1rem 0 0;
}
.post-title {
  font-size: 1.2rem;
  font-weight: 800;
  line-height: 1.35;
  margin: 0 0 0.5rem;
  color: var(--text);
  letter-spacing: -0.02em;
}
.post-body {
  color: var(--text-2);
  font-size: 0.95rem;
  line-height: 1.7;
  margin: 0 0 0.9rem;
  white-space: pre-wrap;
  word-break: break-word;
  display: -webkit-box;
  -webkit-line-clamp: 6;
  -webkit-box-orient: vertical;
  overflow: hidden;
}
.chips {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem;
  margin-bottom: 0.6rem;
}
.chip {
  background: var(--surface-2);
  color: var(--text-2);
  font-size: 0.8rem;
  padding: 0.2rem 0.5rem;
  border-radius: 6px;
}
.post-tools {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem;
  border-top: 1px solid var(--border-soft);
  padding-top: 0.6rem;
}
.tool {
  border: 1px solid var(--border);
  background: var(--surface);
  color: var(--text-2);
  font-size: 0.88rem;
  font-weight: 600;
  border-radius: 999px;
  padding: 0.35rem 0.8rem;
  cursor: pointer;
  font: inherit;
}
.tool:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}
.tool.ghost {
  color: var(--text-muted);
}
.tool.primary {
  border-color: var(--accent);
  color: var(--text);
}
.cc {
  font-weight: 500;
  opacity: 0.85;
}
.sentinel {
  height: 1px;
}
.more {
  display: block;
  margin: 0.75rem auto 0;
  text-align: center;
}
.empty {
  text-align: center;
  color: var(--text-faint);
  padding: 1.5rem 0.5rem;
  font-size: 0.95rem;
}
</style>
