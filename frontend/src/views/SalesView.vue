<script setup lang="ts">
import BookCard from '@/components/BookCard.vue'
import { encodeRouteGuid } from '@/utils/routeObfuscation'
import { BookOpenIcon, PlusIcon } from '@heroicons/vue/24/outline'
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { errorMessage } from '@/i18n/errors'
import { formatPrice } from '@/i18n/format'
import { secondReaderService } from '@/services/secondReaderService'
import type { OrderItemDto, UserBookSummaryDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { demoMyListedBooks, demoSales, demoStoreStats } from '@/data/demoMocks'
import { useAuthStore } from '@/stores/auth'
import { bookConditionLabel } from '@/utils/orderDisplay'

const { t } = useI18n()
const authStore = useAuthStore()
const router = useRouter()

const books = ref<UserBookSummaryDto[]>([])
const sales = ref<OrderItemDto[]>([])
const loading = ref(false)
const error = ref('')

const listed = computed(() => books.value.filter((b) => b.userBookStatus === 'Listed').length)
const completedSales = computed(() => sales.value.filter((s) => s.orderItemStatus === 'Completed'))
const totalRevenue = computed(() => completedSales.value.reduce((a, s) => a + s.price, 0))

const listedForUi = computed(() => {
  const row = books.value.filter((b) => b.userBookStatus === 'Listed')
  if (isDemoMode) {
    return row.length ? row : demoMyListedBooks
  }
  return row
})

const fetchData = async () => {
  const me = authStore.userProfile?.accountId
  if (!me && !isDemoMode) {
    error.value = t('sales.loginRequired')
    return
  }
  if (isDemoMode) {
    books.value = [...demoMyListedBooks]
    sales.value = [...demoSales]
    return
  }
  loading.value = true
  error.value = ''
  try {
    const [bRes, sRes] = await Promise.all([
      secondReaderService.getBooksByAccountId(me!, 'Listed'),
      secondReaderService.getSales('Completed'),
    ])
    books.value = bRes.data
    sales.value = sRes.data
  } catch (err) {
    error.value = errorMessage(err, 'sales.loadFailed')
  } finally {
    loading.value = false
  }
}

const listBook = () => {
  if (!isDemoMode && !authStore.isLoggedIn) return
  void router.push('/books/new')
}

onMounted(fetchData)
</script>

<template>
  <section class="page page-wide">
    <header class="page-head">
      <div>
        <h1>{{ t('sales.title') }}</h1>
        <p class="muted">{{ t('sales.subtitle') }}</p>
      </div>
      <button type="button" class="btn btn-primary" @click="listBook"><PlusIcon class="icon-sm" />{{ t('sales.listBook') }}</button>
    </header>

    <p v-if="error" class="error">{{ error }}</p>
    <p v-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>

    <div v-else class="stats">
      <div class="card stat">
        <p class="muted">{{ t('sales.stats.listed') }}</p>
        <p class="num">{{ isDemoMode ? demoStoreStats.listed : listed }}</p>
      </div>
      <div class="card stat">
        <p class="muted">{{ t('sales.stats.sold') }}</p>
        <p class="num">{{ isDemoMode ? demoStoreStats.sold : completedSales.length }}</p>
      </div>
      <div class="card stat">
        <p class="muted">{{ t('sales.stats.revenue') }}</p>
        <p class="num">{{ formatPrice(isDemoMode ? demoStoreStats.revenue : totalRevenue) }}</p>
      </div>
    </div>

    <h2>{{ t('sales.listedBooks') }}</h2>
    <ul class="book-grid">
      <li v-for="(b, idx) in listedForUi" :key="b.userBookId">
        <BookCard
          :title="b.title"
          :author="b.author"
          :price="formatPrice(b.price)"
          :tag="b.bookCondition ? bookConditionLabel(b.bookCondition) : undefined"
          :hue="(idx * 47) % 360"
          :to="{ name: 'book-detail', params: { userBookId: encodeRouteGuid(b.userBookId) } }"
        />
      </li>
    </ul>
    <p v-if="!listedForUi.length" class="state"><BookOpenIcon class="icon" />{{ t('sales.empty') }}</p>
  </section>
</template>

<style scoped>
.stats {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: var(--space-3);
}
.stat {
  text-align: center;
}
.num {
  font-size: var(--fs-xl);
  font-weight: 700;
}
@media (max-width: 768px) {
  .stat {
    padding: var(--space-3) var(--space-2);
  }
  .num {
    font-size: var(--fs-lg);
  }
}
</style>
