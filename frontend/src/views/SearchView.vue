<script setup lang="ts">
import UserAvatar from '@/components/UserAvatar.vue'
import { MagnifyingGlassIcon } from '@heroicons/vue/24/outline'
import { useQuery } from '@tanstack/vue-query'
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import LoadingState from '@/components/LoadingState.vue'
import PostCard from '@/components/PostCard.vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { useLoadError } from '@/queries/errors'
import { searchBooks, searchPosts, searchSummary, searchUsers } from '@/queries/options'

type TabKey = 'posts' | 'books' | 'users'
const TABS: TabKey[] = ['posts', 'books', 'users']
const { t } = useI18n()
const route = useRoute()
const router = useRouter()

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

// 切到某個分頁才載入該類結果；看過的分頁與關鍵字由快取保留
const lists = {
  posts: reactive(useInfiniteList(() => searchPosts(q.value, tab.value === 'posts'))),
  books: reactive(useInfiniteList(() => searchBooks(q.value, tab.value === 'books'))),
  users: reactive(useInfiniteList(() => searchUsers(q.value, tab.value === 'users'))),
}
const current = computed(() => lists[tab.value])
const error = useLoadError(
  { error: computed(() => current.value.error), data: computed(() => current.value.data) },
  'search.failed'
)

/** 三個分頁的總筆數；取不到就不顯示 */
const { data: summary } = useQuery(computed(() => searchSummary(q.value)))

function setTab(k: TabKey) {
  void router.replace({ query: { ...route.query, tab: k } })
}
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
          {{ t(`search.tabs.${k}`) }}<span v-if="summary" class="faint">{{ summary[k] }}</span>
        </button>
      </div>

      <p v-if="error" class="error">{{ error }}</p>
      <LoadingState v-else-if="current.loading" :text="t('search.searching')" />

      <ul v-else-if="tab === 'posts'" class="list">
        <PostCard v-for="p in lists.posts.items" :key="p.id" :post="p" />
      </ul>

      <ul v-else-if="tab === 'books'" class="list">
        <li v-for="b in lists.books.items" :key="b.id" class="card card-link" @click="goBooks(b.title)">
          <h2 class="name">{{ b.title }}</h2>
          <p class="faint">{{ t('search.bookMeta', { author: b.author || t('search.unknownAuthor'), isbn: b.isbn }) }}</p>
          <p class="faint">{{ b.listedCount > 0 ? t('search.listed', { n: b.listedCount }) : t('search.notListed') }}</p>
        </li>
      </ul>

      <ul v-else class="list">
        <li v-for="u in lists.users.items" :key="u.accountId" class="card card-link row user" @click="goUser(u.accountId)">
          <UserAvatar :name="u.accountId" :image-id="u.avatarImageId" />
          <div class="grow">
            <p class="name">{{ u.displayName || u.accountId }}</p>
            <p class="faint">{{ t('search.userMeta', { accountId: u.accountId, n: u.followerCount }) }}</p>
            <p v-if="u.bio" class="muted one">{{ u.bio }}</p>
          </div>
        </li>
      </ul>

      <p v-if="!current.loading && !error && current.items.length === 0" class="state">{{ t('search.empty') }}</p>

      <template v-if="!current.loading && !error">
        <div :key="tab" :ref="(el) => (current.sentinel = el as HTMLElement | null)" class="sentinel" aria-hidden="true"></div>
        <p v-if="current.loadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
        <button v-else-if="current.failedMore" type="button" class="btn btn-sm" @click="current.loadMore()">{{ t('common.state.retryLoad') }}</button>
        <p v-else-if="!current.hasMore && current.items.length > 0" class="state">{{ t('common.state.end') }}</p>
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
