<script setup lang="ts">
import BookCard from '@/components/BookCard.vue'
import { BookOpenIcon, MagnifyingGlassIcon } from '@heroicons/vue/24/outline'
import { onMounted, ref } from 'vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { useRoute } from 'vue-router'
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
  <section class="page page-wide">
    <form class="row search-row" role="search" @submit.prevent="searchBooks">
      <div class="search-box">
        <MagnifyingGlassIcon class="icon-sm" />
        <input v-model="keyword" class="input input-pill" :placeholder="t('books.list.searchPlaceholder')" />
      </div>
      <button type="submit" class="btn btn-primary">{{ t('books.list.filter') }}</button>
      <button type="button" class="btn" @click="fetchBooks">{{ t('books.list.reset') }}</button>
    </form>
    <p v-if="!isDemoMode && authStore.isInitialized && !authStore.isLoggedIn" class="banner">{{ t('books.list.guestHint') }}</p>
    <p v-else-if="isDemoMode" class="banner banner-success">{{ t('books.list.demoHint') }}</p>
    <p v-if="error" class="error">{{ error }}</p>
    <p v-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>
    <ul v-else class="book-grid">
      <li v-for="(book, idx) in books" :key="book.userBookId">
        <BookCard
          :title="book.title"
          :author="book.author"
          :price="formatPrice(book.price)"
          :meta="statusLabel(book.userBookStatus)"
          :hue="(idx * 47) % 360"
          :to="{ name: 'book-detail', params: { userBookId: encodeRouteGuid(book.userBookId) } }"
        />
      </li>
    </ul>
    <p v-if="!loading && !error && !books.length" class="state"><BookOpenIcon class="icon" />{{ t('common.state.empty') }}</p>
    <p v-if="loadingMore" class="state">{{ t('common.state.loading') }}</p>
    <button v-if="failedMore" type="button" class="btn btn-sm" @click="retry">{{ t('common.actions.retry') }}</button>
    <div v-if="!loading" ref="sentinel" class="sentinel" aria-hidden="true" />
  </section>
</template>

<style scoped>
.search-row .search-box { flex-basis: 120px; }
</style>
