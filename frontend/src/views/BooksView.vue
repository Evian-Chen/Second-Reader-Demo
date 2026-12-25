<script setup lang="ts">
import { BookOpenIcon, MagnifyingGlassIcon } from '@heroicons/vue/24/outline'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import BookCard from '@/components/BookCard.vue'
import LoadingState from '@/components/LoadingState.vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { isDemoMode } from '@/config/demoMode'
import { formatPrice } from '@/i18n/format'
import { useLoadError } from '@/queries/errors'
import { bookList } from '@/queries/options'
import { useAuthStore } from '@/stores/auth'

const { t, te } = useI18n()
const statusLabel = (s: string) => (te(`books.status.${s}`) ? t(`books.status.${s}`) : s)
const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()

/** 篩選條件放在網址，從書籍頁按上一頁才會回到同一份清單 */
const keywordInUrl = () => (typeof route.query.keyword === 'string' ? route.query.keyword.trim() : '')
const activeKeyword = ref(keywordInUrl())
const keyword = ref(activeKeyword.value)
watch(
  () => route.fullPath,
  () => {
    if (route.name !== 'books') return // 正要離開這一頁
    activeKeyword.value = keyword.value = keywordInUrl()
  }
)

const list = useInfiniteList(() => bookList(activeKeyword.value))
const { items: books, loading, loadingMore, failedMore, sentinel, loadMore } = list
const error = useLoadError(list, 'books.list.loadFailed')
const isEmpty = computed(() => !loading.value && !error.value && !books.value.length)

const search = (q: string) => {
  keyword.value = q
  if (q === activeKeyword.value) void list.refetch()
  else void router.replace({ query: q ? { keyword: q } : {} })
}
const searchBooks = () => search(keyword.value.trim())
const clearSearch = () => search('')
</script>


<template>
  <section class="page page-wide">
    <form class="row search-row" role="search" @submit.prevent="searchBooks">
      <div class="search-box">
        <MagnifyingGlassIcon class="icon-sm" />
        <input v-model="keyword" class="input input-pill" :placeholder="t('books.list.searchPlaceholder')" />
      </div>
      <button type="submit" class="btn btn-primary">{{ t('books.list.filter') }}</button>
      <button type="button" class="btn" @click="clearSearch">{{ t('books.list.reset') }}</button>
    </form>
    <p v-if="!isDemoMode && authStore.isInitialized && !authStore.isLoggedIn" class="banner">{{ t('books.list.guestHint') }}</p>
    <p v-else-if="isDemoMode" class="banner banner-success">{{ t('books.list.demoHint') }}</p>
    <p v-if="error" class="error">{{ error }}</p>
    <LoadingState v-if="loading" variant="cards" />
    <ul v-else class="book-grid">
      <li v-for="(book, idx) in books" :key="book.userBookId">
        <BookCard
          :title="book.title"
          :author="book.author"
          :price="formatPrice(book.price)"
          :meta="statusLabel(book.userBookStatus)"
          :hue="(idx * 47) % 360"
          :book-id="book.userBookId"
          :cover-image-id="book.coverImageId"
        />
      </li>
    </ul>
    <p v-if="isEmpty" class="state"><BookOpenIcon class="icon" />{{ t('common.state.empty') }}</p>
    <p v-if="loadingMore" class="state">{{ t('common.state.loading') }}</p>
    <button v-if="failedMore" type="button" class="btn btn-sm" @click="loadMore">{{ t('common.actions.retry') }}</button>
    <div v-if="!loading" ref="sentinel" class="sentinel" aria-hidden="true" />
  </section>
</template>

<style scoped>
.search-row .search-box { flex-basis: 120px; }
</style>
