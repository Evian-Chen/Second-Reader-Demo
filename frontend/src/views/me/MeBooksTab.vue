<script setup lang="ts">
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
  <div>
    <p v-if="error" class="error">{{ error }}</p>
    <p v-else-if="loading && !isDemoMode" class="muted">{{ t('common.state.loading') }}</p>
    <p v-else-if="!list.length" class="empty">{{ t('books.mine.empty') }}</p>
    <ul v-else class="grid">
      <li v-for="(book, idx) in list" :key="book.userBookId" class="card">
        <div class="cover" :style="{ background: `hsl(${(idx * 47) % 360} 50% 90%)` }">
          <span class="title-short">{{ book.title.slice(0, 12) }}</span>
        </div>
        <h3>{{ book.title }}</h3>
        <p class="sub">{{ book.author }}</p>
        <p class="price">{{ formatPrice(book.price) }} · {{ statusLabel(book.userBookStatus) }}</p>
      </li>
    </ul>
  </div>
</template>

<style scoped>
.error { color: var(--danger); }
.muted, .empty { color: var(--text-muted); }
.grid { list-style: none; padding: 0; margin: 0; display: grid; gap: 1rem; grid-template-columns: repeat(auto-fill, minmax(200px, 1fr)); }
.card { background: var(--surface); border: 1px solid var(--border); border-radius: 12px; padding: 0.75rem; }
.cover { color: #1f2937; border-radius: 10px; aspect-ratio: 3/4; display: grid; place-items: center; text-align: center; padding: 6px; font-size: 12px; font-weight: 600; }
.title-short { display: -webkit-box; -webkit-line-clamp: 3; -webkit-box-orient: vertical; overflow: hidden; }
h3 { font-weight: 700; font-size: 16px; margin-top: 8px; }
.sub { color: var(--text-2); font-size: 14px; }
.price { font-weight: 600; margin-top: 4px; font-size: 14px; }
</style>
