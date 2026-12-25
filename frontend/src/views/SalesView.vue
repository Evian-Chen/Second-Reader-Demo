<script setup lang="ts">
import { BookOpenIcon, PlusIcon } from '@heroicons/vue/24/outline'
import { useQuery } from '@tanstack/vue-query'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import BookCard from '@/components/BookCard.vue'
import LoadingState from '@/components/LoadingState.vue'
import { formatPrice } from '@/i18n/format'
import { useLoadError } from '@/queries/errors'
import { mySales, userBooks } from '@/queries/options'
import { useAuthStore } from '@/stores/auth'
import { bookConditionLabel } from '@/utils/orderDisplay'

const { t } = useI18n()
const authStore = useAuthStore()
const router = useRouter()

const booksQuery = useQuery(computed(() => userBooks(authStore.userProfile?.accountId ?? '', 'Listed')))
const salesQuery = useQuery(computed(() => mySales(authStore.isLoggedIn, 'Completed')))
const loading = computed(() => booksQuery.isLoading.value || salesQuery.isLoading.value)
const booksError = useLoadError(booksQuery, 'sales.loadFailed')
const salesError = useLoadError(salesQuery, 'sales.loadFailed')
const error = computed(() =>
  authStore.isLoggedIn ? booksError.value || salesError.value : t('sales.loginRequired')
)

const listedBooks = computed(() => (booksQuery.data.value ?? []).filter((b) => b.userBookStatus === 'Listed'))
const completedSales = computed(() => (salesQuery.data.value ?? []).filter((s) => s.orderItemStatus === 'Completed'))
const totalRevenue = computed(() => completedSales.value.reduce((a, s) => a + s.price, 0))

const listBook = () => void router.push('/books/new')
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
    <LoadingState v-if="loading" />

    <div v-else class="stats">
      <div class="card stat">
        <p class="muted">{{ t('sales.stats.listed') }}</p>
        <p class="num">{{ listedBooks.length }}</p>
      </div>
      <div class="card stat">
        <p class="muted">{{ t('sales.stats.sold') }}</p>
        <p class="num">{{ completedSales.length }}</p>
      </div>
      <div class="card stat">
        <p class="muted">{{ t('sales.stats.revenue') }}</p>
        <p class="num">{{ formatPrice(totalRevenue) }}</p>
      </div>
    </div>

    <h2>{{ t('sales.listedBooks') }}</h2>
    <ul class="book-grid">
      <li v-for="(b, idx) in listedBooks" :key="b.userBookId">
        <BookCard
          :title="b.title"
          :author="b.author"
          :price="formatPrice(b.price)"
          :tag="b.bookCondition ? bookConditionLabel(b.bookCondition) : undefined"
          :hue="(idx * 47) % 360"
          :book-id="b.userBookId"
          :cover-image-id="b.coverImageId"
        />
      </li>
    </ul>
    <p v-if="!loading && !listedBooks.length" class="state"><BookOpenIcon class="icon" />{{ t('sales.empty') }}</p>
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
