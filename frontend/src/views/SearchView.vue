<script setup lang="ts">
import { BookOpenIcon, MagnifyingGlassIcon } from '@heroicons/vue/24/outline'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { useRoute, useRouter } from 'vue-router'
import { secondReaderService } from '@/services/secondReaderService'
import type { BookSearchResultDto, ReadingPostDto, UserSearchResultDto } from '@/api/types/secondReader'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'
import { demoBooks, demoPublicProfiles, demoProfileFollowStats } from '@/data/demoMocks'
import { formatTimeAgo } from '@/utils/timeFormat'
import { encodeRouteGuid } from '@/utils/routeObfuscation'

type TabKey = 'posts' | 'books' | 'users'
const PAGE_SIZE = 20
const TABS: TabKey[] = ['posts', 'books', 'users']
const { t } = useI18n()

const route = useRoute()
const router = useRouter()
const demoData = useDemoDataStore()
const { posts: demoPosts } = storeToRefs(demoData)

const q = computed(() => String(route.query.q ?? '').trim())
const searchInput = ref(String(route.query.q ?? ''))
watch(q, (v) => (searchInput.value = v))
const submitSearch = () => {
  const text = searchInput.value.trim()
  if (!text) return
  void router.replace({ query: { ...route.query, q: text, tab: String(route.query.tab ?? 'posts') } })
}
const tab = computed<TabKey>(() => {
  const v = String(route.query.tab ?? 'posts')
  return v === 'books' || v === 'users' ? v : 'posts'
})

interface TabState<T> {
  items: T[]
  loading: boolean
  loadingMore: boolean
  error: string
  hasMore: boolean
  nextPage: number
  loadedFor: string | null // 已載入的關鍵字；與目前 q 不同就要重載
  failedMore: boolean
}
const blank = <T,>(): TabState<T> => ({
  items: [], loading: false, loadingMore: false, error: '', hasMore: true, nextPage: 1, loadedFor: null, failedMore: false,
})
const posts = ref(blank<ReadingPostDto>())
const books = ref(blank<BookSearchResultDto>())
const users = ref(blank<UserSearchResultDto>())

const stateOf = (k: TabKey) => (k === 'posts' ? posts.value : k === 'books' ? books.value : users.value)
let token = 0 // 關鍵字或分頁切換時作廢舊請求

/** 示範模式：本地過濾 */
function demoResults(k: TabKey): unknown[] {
  const needle = q.value.toLowerCase()
  if (k === 'posts')
    return demoPosts.value.filter((p) => p.title.toLowerCase().includes(needle) || p.content.toLowerCase().includes(needle))
  if (k === 'books') {
    const seen = new Map<string, BookSearchResultDto>()
    for (const b of demoBooks) {
      if (!b.title.toLowerCase().includes(needle)) continue
      const cur = seen.get(b.isbn)
      if (cur) cur.listedCount += 1
      else seen.set(b.isbn, { id: b.isbn, title: b.title, author: b.author, isbn: b.isbn, bookCategory: b.bookCategory, listedCount: 1 })
    }
    return [...seen.values()]
  }
  return Object.entries(demoPublicProfiles)
    .filter(([id, p]) => id.toLowerCase().includes(needle) || p.displayName.toLowerCase().includes(needle))
    .map(([id, p]) => ({
      accountId: id,
      displayName: p.displayName,
      bio: p.bio,
      followerCount: demoProfileFollowStats[id]?.followers ?? 0,
      followingCount: demoProfileFollowStats[id]?.following ?? 0,
      isFollowing: false,
    }))
}

async function fetchPage(k: TabKey, page: number): Promise<unknown[]> {
  if (k === 'posts') return (await secondReaderService.searchPosts(q.value, page, PAGE_SIZE)).data
  if (k === 'books') return (await secondReaderService.searchBookCatalog(q.value, page, PAGE_SIZE)).data
  return (await secondReaderService.searchUsers(q.value, page, PAGE_SIZE)).data
}

/** 載入某個 Tab 的第一頁（同一個關鍵字已載入過就不重查） */
async function loadTab(k: TabKey) {
  const st = stateOf(k) as TabState<unknown>
  if (!q.value || st.loadedFor === q.value) return
  const myToken = ++token
  Object.assign(st, blank<unknown>(), { loading: true, loadedFor: q.value })
  if (isDemoMode) {
    st.items = demoResults(k)
    st.hasMore = false
    st.loading = false
    return
  }
  try {
    const data = await fetchPage(k, 1)
    if (myToken !== token) return
    st.items = data
    st.nextPage = 2
    st.hasMore = data.length === PAGE_SIZE
  } catch (err) {
    if (myToken !== token) return
    st.error = errorMessage(err, 'search.failed')
    st.hasMore = false
    st.loadedFor = null
  } finally {
    if (myToken === token) st.loading = false
  }
  await nextTick()
  void maybeLoadMore()
}

async function loadMore() {
  const k = tab.value
  const st = stateOf(k) as TabState<unknown>
  if (isDemoMode || st.loading || st.loadingMore || !st.hasMore || !q.value) return
  const myToken = token
  st.loadingMore = true
  try {
    const data = await fetchPage(k, st.nextPage)
    if (myToken !== token) return
    st.items = [...st.items, ...data]
    st.nextPage += 1
    st.hasMore = data.length === PAGE_SIZE
  } catch {
    if (myToken !== token) return
    st.failedMore = true
    st.hasMore = false
  } finally {
    if (myToken === token) st.loadingMore = false
  }
}

function retryMore() {
  const st = stateOf(tab.value)
  st.failedMore = false
  st.hasMore = true
  void loadMore()
}

const sentinel = ref<HTMLElement | null>(null)
let observer: IntersectionObserver | null = null
async function maybeLoadMore() {
  const el = sentinel.value
  if (el && el.getBoundingClientRect().top < window.innerHeight + 200) await loadMore()
}

function setTab(k: TabKey) {
  void router.replace({ query: { ...route.query, tab: k } })
}

watch(
  [q, tab],
  ([newQ], [oldQ]) => {
    if (newQ !== oldQ) {
      // 關鍵字改變：清掉三個 Tab 的快取
      posts.value = blank()
      books.value = blank()
      users.value = blank()
    }
    void loadTab(tab.value)
  },
  { immediate: true }
)

watch(sentinel, (el, old) => {
  if (old) observer?.unobserve(old)
  if (el) observer?.observe(el)
})

onMounted(() => {
  if (!isDemoMode) {
    observer = new IntersectionObserver(
      (entries) => { if (entries.some((e) => e.isIntersecting)) void loadMore() },
      { rootMargin: '200px' }
    )
    if (sentinel.value) observer.observe(sentinel.value)
  }
})
onBeforeUnmount(() => { observer?.disconnect(); observer = null })

const cur = computed(() => stateOf(tab.value) as TabState<unknown>)
const counts = computed(() => ({
  posts: posts.value.loadedFor ? posts.value.items.length : null,
  books: books.value.loadedFor ? books.value.items.length : null,
  users: users.value.loadedFor ? users.value.items.length : null,
}))

const goPost = (id: string) => void router.push({ name: 'post-detail', params: { postId: encodeRouteGuid(id) } })
const goUser = (accountId: string) => void router.push({ name: 'user-profile', params: { accountId } })
const goBooks = (title: string) => void router.push({ path: '/books', query: { keyword: title } })
</script>

<template>
  <section class="page">
    <form class="search-box" role="search" @submit.prevent="submitSearch">
      <MagnifyingGlassIcon class="icon-sm" />
      <input
        v-model="searchInput"
        class="input input-pill"
        type="search"
        :placeholder="t('nav.searchPlaceholder')"
        :aria-label="t('nav.searchLabel')"
        maxlength="50"
        autofocus
      />
    </form>
    <h1>{{ t('search.title', { q }) }}</h1>
    <p v-if="!q" class="state"><MagnifyingGlassIcon class="icon" />{{ t('search.promptKeyword') }}</p>

    <template v-else>
      <div class="tabs" role="tablist">
        <button
          v-for="k in TABS"
          :key="k"
          type="button"
          role="tab"
          :aria-selected="tab === k"
          :class="['tab', { active: tab === k }]"
          @click="setTab(k)"
        >
          {{ t(`search.tabs.${k}`) }}<span v-if="counts[k] !== null" class="faint">{{ counts[k] }}{{ stateOf(k).hasMore ? '+' : '' }}</span>
        </button>
      </div>

      <p v-if="cur.error" class="error">{{ cur.error }}</p>
      <p v-else-if="cur.loading" class="state">{{ t('search.searching') }}</p>

      <ul v-else-if="tab === 'posts'" class="list">
        <li v-for="p in posts.items" :key="p.id" class="card card-link" @click="goPost(p.id)">
          <p class="faint">@{{ p.accountId }} · {{ formatTimeAgo(p.updatedAt) }}</p>
          <h2 class="name">{{ p.title }}</h2>
          <p class="pre clamp-3">{{ p.content }}</p>
          <p v-if="p.book" class="faint row"><BookOpenIcon class="icon-sm" />{{ p.book.title }}</p>
          <p class="faint">{{ t('search.postStats', { likes: p.likes, comments: p.commentCount }) }}</p>
        </li>
      </ul>

      <ul v-else-if="tab === 'books'" class="list">
        <li v-for="b in books.items" :key="b.id" class="card card-link" @click="goBooks(b.title)">
          <h2 class="name">{{ b.title }}</h2>
          <p class="faint">{{ t('search.bookMeta', { author: b.author || t('search.unknownAuthor'), isbn: b.isbn }) }}</p>
          <p class="faint">{{ b.listedCount > 0 ? t('search.listed', { n: b.listedCount }) : t('search.notListed') }}</p>
        </li>
      </ul>

      <ul v-else class="list">
        <li v-for="u in users.items" :key="u.accountId" class="card card-link row user" @click="goUser(u.accountId)">
          <div class="avatar">{{ u.accountId.slice(0, 1).toUpperCase() }}</div>
          <div class="grow">
            <p class="name">{{ u.displayName || u.accountId }}</p>
            <p class="faint">{{ t('search.userMeta', { accountId: u.accountId, n: u.followerCount }) }}</p>
            <p v-if="u.bio" class="muted one">{{ u.bio }}</p>
          </div>
        </li>
      </ul>

      <p v-if="!cur.loading && !cur.error && cur.items.length === 0" class="state">{{ t('search.empty') }}</p>

      <template v-if="!isDemoMode && !cur.loading && !cur.error">
        <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
        <p v-if="cur.loadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
        <button v-else-if="cur.failedMore" type="button" class="btn btn-sm" @click="retryMore">{{ t('common.state.retryLoad') }}</button>
        <p v-else-if="!cur.hasMore && cur.items.length > 0" class="state">{{ t('common.state.end') }}</p>
      </template>
    </template>
  </section>
</template>

<style scoped>
h1 { word-break: break-word; }
.tab .faint { margin-left: var(--space-1); }
.name { font-size: var(--fs-md); font-weight: 700; }
.user { flex-wrap: nowrap; }
.one { overflow: hidden; white-space: nowrap; text-overflow: ellipsis; }
</style>
