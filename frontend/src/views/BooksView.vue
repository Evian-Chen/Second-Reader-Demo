<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { RouterLink, useRoute } from 'vue-router'
import { secondReaderService } from '@/services/secondReaderService'
import type { UserBookSummaryDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { isDemoMode } from '@/config/demoMode'
import { demoBooks } from '@/data/demoMocks'
import { encodeRouteGuid } from '@/utils/routeObfuscation'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { formatPrice } from '@/i18n/format'

const { t, te } = useI18n()
const statusLabel = (s: string) => (te(`books.status.${s}`) ? t(`books.status.${s}`) : s)
const route = useRoute()
const keyword = ref(typeof route.query.keyword === 'string' ? route.query.keyword : '')
const error = ref('')
const authStore = useAuthStore()
// 目前清單實際使用的關鍵字（輸入框改了但還沒送出時，翻頁仍用舊的）
let activeKeyword = ''

type BookCard = UserBookSummaryDto & { id: string }

const fetchPage = async (pageNum: number, pageSize: number): Promise<BookCard[]> => {
  const q = activeKeyword
  let data: UserBookSummaryDto[]
  if (isDemoMode) {
    const k = q.toLowerCase()
    const matched = demoBooks.filter(
      (b) => !k || b.title.toLowerCase().includes(k) || b.author.toLowerCase().includes(k) || b.isbn.includes(k)
    )
    data = matched.slice((pageNum - 1) * pageSize, pageNum * pageSize)
  } else {
    try {
      const res = q
        ? await secondReaderService.searchBooks(q, pageNum, pageSize)
        : await secondReaderService.getBooks(pageNum, pageSize)
      data = res.data
    } catch (err) {
      if (q === activeKeyword) error.value = errorMessage(err, q ? 'books.list.searchFailed' : 'books.list.loadFailed')
      throw err
    }
  }
  return data.map((b) => ({ ...b, id: b.userBookId }))
}

const { items: books, loading, loadingMore, failedMore, sentinel, reset, retry } = useInfiniteList(fetchPage)

const load = (q: string) => {
  activeKeyword = q
  error.value = ''
  return reset()
}
const searchBooks = () => load(keyword.value.trim())
const fetchBooks = () => {
  keyword.value = ''
  return load('')
}

onMounted(searchBooks)
</script>

<template>
  <section class="page">
    <div class="search-bar">
      <input v-model="keyword" :placeholder="t('books.list.searchPlaceholder')" @keyup.enter="searchBooks" />
      <button type="button" @click="searchBooks">{{ t('books.list.filter') }}</button>
    </div>
    <p v-if="!isDemoMode && !authStore.isLoggedIn" class="hint">{{ t('books.list.guestHint') }}</p>
    <p v-else-if="isDemoMode" class="demo-hint">{{ t('books.list.demoHint') }}</p>
    <div class="toolbar">
      <button type="button" class="secondary" @click="fetchBooks">{{ t('books.list.reset') }}</button>
    </div>
    <p v-if="error" class="error">{{ error }}</p>
    <p v-if="loading && !isDemoMode">{{ t('common.state.loading') }}</p>
    <ul v-else class="list">
      <li v-for="(book, idx) in books" :key="book.userBookId" class="card">
        <RouterLink
          class="card-link"
          :to="{ name: 'book-detail', params: { userBookId: encodeRouteGuid(book.userBookId) } }"
        >
          <div class="cover" :style="{ background: `hsl(${(idx * 47) % 360} 65% 88%)` }">
            <span>{{ book.title.slice(0, 14) }}</span>
          </div>
          <div class="meta">
            <h3>{{ book.title }}</h3>
            <p class="sub">{{ book.author }}</p>
            <p class="price">{{ formatPrice(book.price) }}</p>
            <p class="status">{{ statusLabel(book.userBookStatus) }}</p>
            <p class="open">{{ t('books.list.viewDetail') }}</p>
          </div>
        </RouterLink>
      </li>
    </ul>
    <p v-if="loadingMore">{{ t('common.state.loading') }}</p>
    <p v-if="failedMore">
      <button type="button" @click="retry">{{ t('common.actions.retry') }}</button>
    </p>
    <div v-if="!loading" ref="sentinel" class="sentinel" aria-hidden="true" />
  </section>
</template>

<style scoped>
.page { padding: 1rem; }
.search-bar { display: flex; gap: 0.5rem; margin-bottom: 1rem; }
.toolbar { display: flex; justify-content: flex-end; margin-bottom: 0.75rem; }
.sentinel { height: 1px; }
input { flex: 1; padding: 0.75rem; border: 1px solid var(--border); border-radius: 999px; }
button { padding: 0.6rem 0.9rem; border: 1px solid var(--border-strong); background: var(--surface); border-radius: 8px; }
.secondary { background: var(--surface-2); }
.error { color: var(--danger); }
.hint { color: var(--info-text); margin-bottom: 0.75rem; }
.demo-hint { color: var(--success-text); margin-bottom: 0.75rem; }
.list { list-style: none; padding: 0; display: grid; gap: 1rem; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); }
.card { border: 1px solid var(--border); border-radius: 12px; padding: 0; background: var(--surface); overflow: hidden; }
.card-link { display: block; text-decoration: none; color: inherit; padding: 0.75rem; }
.card-link:hover .open { color: var(--purple-text); }
.cover { border-radius: 10px; aspect-ratio: 3/4; display: grid; place-items: center; color: #1f2937; /* 底色為固定粉彩，文字固定深色 */ font-weight: 700; text-align: center; padding: 8px; }
.meta h3 { font-weight: 700; font-size: 18px; }
.sub { color: var(--text-2); }
.price { font-weight: 700; margin-top: 4px; }
.status { color: var(--text-muted); font-size: 13px; }
.open { color: var(--text-muted); font-size: 12px; margin-top: 0.4rem; }
</style>
