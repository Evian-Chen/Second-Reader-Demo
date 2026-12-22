<script setup lang="ts">
import BookCard from '@/components/BookCard.vue'
import BookOwnerActions from '@/components/BookOwnerActions.vue'
import { encodeRouteGuid } from '@/utils/routeObfuscation'
import { BookOpenIcon } from '@heroicons/vue/24/outline'
import { computed, onMounted, ref } from 'vue'
import { secondReaderService } from '@/services/secondReaderService'
import type { UserBookSummaryDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { isDemoMode } from '@/config/demoMode'
import { demoMyListedBooks } from '@/data/demoMocks'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { formatPrice } from '@/i18n/format'

const { t, te } = useI18n()
const statusLabel = (s: string) => (te(`books.status.${s}`) ? t(`books.status.${s}`) : s)

const authStore = useAuthStore()
const list = ref<UserBookSummaryDto[]>([])
const loading = ref(false)
const error = ref('')

const accountId = computed(() => authStore.userProfile?.accountId || '')

const load = async () => {
  if (!accountId.value) {
    return
  }
  if (isDemoMode) {
    list.value = demoMyListedBooks.filter((b) => b.sellerAccountId === accountId.value)
    return
  }
  loading.value = true
  error.value = ''
  try {
    const { data } = await secondReaderService.getBooksByAccountId(accountId.value)
    list.value = data
  } catch (err) {
    list.value = []
    error.value = errorMessage(err, 'books.mine.loadFailed')
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  void load()
})
</script>

<template>
  <p v-if="error" class="error">{{ error }}</p>
  <p v-else-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>
  <p v-else-if="!list.length" class="state"><BookOpenIcon class="icon" />{{ t('books.mine.empty') }}</p>
  <ul v-else class="book-grid">
    <li v-for="(book, idx) in list" :key="book.userBookId" class="stack">
      <BookCard
        :title="book.title"
        :author="book.author"
        :price="formatPrice(book.price)"
        :meta="statusLabel(book.userBookStatus)"
        :hue="(idx * 47) % 360"
        :to="{ name: 'book-detail', params: { userBookId: encodeRouteGuid(book.userBookId) } }"
      />
      <BookOwnerActions
        compact
        :user-book-id="book.userBookId"
        :status="book.userBookStatus"
        :title="book.title"
        @changed="load"
        @removed="load"
      />
    </li>
  </ul>
</template>
