<script setup lang="ts">
import { ArrowLeftIcon, QueueListIcon } from '@heroicons/vue/24/outline'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import type { UserBookListingDetailDto, UserBookSummaryDto } from '@/api/types/secondReader'
import BookCard from '@/components/BookCard.vue'
import BookOwnerActions from '@/components/BookOwnerActions.vue'
import BookPurchasePanel from '@/components/book/BookPurchasePanel.vue'
import SaveBookButton from '@/components/book/SaveBookButton.vue'
import { useBookReservation } from '@/composables/useBookReservation'
import { isDemoMode } from '@/config/demoMode'
import { buildDemoBookDetail, demoBooks } from '@/data/demoMocks'
import { errorMessage } from '@/i18n/errors'
import { formatPrice } from '@/i18n/format'
import { secondReaderService } from '@/services/secondReaderService'
import { decodeRouteGuid, encodeRouteGuid } from '@/utils/routeObfuscation'
import { formatTimeAgo } from '@/utils/timeFormat'

const { t, te } = useI18n()
const route = useRoute()
const router = useRouter()

const userBookId = computed(() => decodeRouteGuid(String(route.params.userBookId ?? '')) ?? '')
const detail = ref<UserBookListingDetailDto | null>(null)
const relatedBooks = ref<UserBookSummaryDto[]>([])
const loading = ref(true)
const error = ref('')
const reservation = useBookReservation(userBookId, detail)

const conditionLabel = (code: string) => (te(`books.condition.${code}`) ? t(`books.condition.${code}`) : code)
const categoryLabel = (code: string) => (te(`books.category.${code}`) ? t(`books.category.${code}`) : code)

async function loadRelated(id: string) {
  try {
    const all = isDemoMode ? demoBooks : (await secondReaderService.getBooks(1, 16)).data
    if (id === userBookId.value) relatedBooks.value = all.filter((b) => b.userBookId !== id).slice(0, 6)
  } catch {
    relatedBooks.value = []
  }
}

async function fetchDetail(id: string) {
  if (!isDemoMode) return (await secondReaderService.getBookById(id)).data
  const summary = demoBooks.find((b) => b.userBookId === id)
  return summary ? buildDemoBookDetail(summary) : null
}

async function load() {
  const id = userBookId.value
  if (!id) {
    error.value = t('books.detail.invalid')
    loading.value = false
    return
  }
  loading.value = true
  error.value = ''
  // 主要內容回來就先顯示；推薦、購物車與排隊狀態同時載入，各自補上
  void loadRelated(id)
  void reservation.load()
  try {
    const data = await fetchDetail(id)
    if (id !== userBookId.value) return
    detail.value = data
    if (!data) error.value = t('books.detail.notFound')
  } catch (err) {
    if (id !== userBookId.value) return
    error.value = errorMessage(err, 'books.detail.loadFailed')
    detail.value = null
  }
  loading.value = false
}

function goStore() {
  if (!detail.value) return
  void router.push({ name: 'user-profile', params: { accountId: detail.value.sellerAccountId } })
}

watch(userBookId, load, { immediate: true })
</script>

<template>
  <section class="page page-wide">
    <button type="button" class="btn btn-text back" @click="router.back()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>

    <p v-if="error" class="error">{{ error }}</p>
    <p v-else-if="loading" class="state">{{ t('common.state.loading') }}</p>

    <template v-else-if="detail">
      <div class="grid">
        <div class="visual">
          <div class="cover" aria-hidden="true">
            <span class="cover-text">{{ detail.book.title.slice(0, 20) }}</span>
          </div>
        </div>

        <div class="content">
          <div class="title-row">
            <h1>{{ detail.book.title }}</h1>
            <SaveBookButton :user-book-id="detail.userBookId" />
          </div>
          <p class="muted">{{ detail.book.author }}</p>
          <div class="tags">
            <span class="chip chip-warn">{{ conditionLabel(detail.bookCondition) }}</span>
            <span class="chip">{{ categoryLabel(detail.book.bookCategory) }}</span>
          </div>
          <p class="price big">{{ formatPrice(detail.price) }}</p>

          <div class="card page-head">
            <div class="row">
              <div class="avatar" aria-hidden="true">{{ detail.sellerAccountId.slice(0, 1) }}</div>
              <div>
                <p class="seller-name">@{{ detail.sellerAccountId }}</p>
                <p class="faint">{{ t('books.detail.listedAgo', { time: formatTimeAgo(detail.createdAt) }) }}</p>
              </div>
            </div>
            <button type="button" class="btn btn-sm" @click="goStore">{{ t('books.detail.viewStore') }}</button>
          </div>

          <h2>{{ t('books.detail.descriptionTitle') }}</h2>
          <p class="pre">{{ detail.book.description || t('books.detail.noDescription') }}</p>

          <p class="row muted">
            <QueueListIcon class="icon-sm" />
            <i18n-t keypath="books.detail.queueCount" tag="span">
              <template #n><strong>{{ reservation.waitingCount }}</strong></template>
            </i18n-t>
            <span v-if="reservation.inCart">{{ t('books.detail.inMyCart') }}</span>
            <span v-else-if="reservation.inQueue">{{ t('books.detail.inQueue') }}</span>
          </p>

          <BookOwnerActions
            v-if="reservation.isOwner"
            :user-book-id="detail.userBookId"
            :status="detail.userBookStatus"
            :title="detail.book.title"
            @changed="load"
            @removed="router.replace('/me/books')"
          />
          <BookPurchasePanel v-else :reservation="reservation" />
        </div>
      </div>

      <h2>{{ t('books.detail.related') }}</h2>
      <ul class="book-grid">
        <li v-for="(b, idx) in relatedBooks" :key="b.userBookId">
          <BookCard
            :title="b.title"
            :price="formatPrice(b.price)"
            :hue="(idx * 53) % 360"
            :to="{ name: 'book-detail', params: { userBookId: encodeRouteGuid(b.userBookId) } }"
          />
        </li>
      </ul>
    </template>
  </section>
</template>

<style scoped>
.grid {
  display: grid;
  grid-template-columns: minmax(0, 2fr) minmax(0, 3fr);
  gap: var(--space-5);
  align-items: start;
}
.cover {
  display: grid;
  place-items: center;
  aspect-ratio: 3 / 4;
  padding: var(--space-4);
  border: 1px solid var(--border);
  border-radius: var(--radius);
  background: var(--surface-2);
  font-weight: 700;
  text-align: center;
}
.content {
  display: flex;
  flex-direction: column;
  gap: var(--space-3);
  min-width: 0;
}
.title-row {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: var(--space-2);
}
.tags {
  display: flex;
  flex-wrap: wrap;
  gap: var(--space-2);
}
.price.big {
  font-size: var(--fs-xl);
}
.seller-name {
  font-size: var(--fs-sm);
  font-weight: 600;
  word-break: break-all;
}
@media (max-width: 768px) {
  .grid {
    grid-template-columns: 1fr;
  }
  .cover {
    width: min(240px, 100%);
    margin: 0 auto;
  }
}
</style>
