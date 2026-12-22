<script setup lang="ts">
import BookCard from '@/components/BookCard.vue'
import BookOwnerActions from '@/components/BookOwnerActions.vue'
import { ArrowLeftIcon, HeartIcon, LinkIcon, QueueListIcon } from '@heroicons/vue/24/outline'
import { HeartIcon as HeartSolidIcon } from '@heroicons/vue/24/solid'
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { notify } from '@/utils/toast'
import { secondReaderService } from '@/services/secondReaderService'
import type { CartDto, UserBookListingDetailDto, UserBookSummaryDto, WaitlistDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { isDemoMode } from '@/config/demoMode'
import { buildDemoBookDetail, demoBooks, demoMyListedBooks, demoSavedBooks } from '@/data/demoMocks'
import { formatTimeAgo } from '@/utils/timeFormat'
import { decodeRouteGuid, encodeRouteGuid } from '@/utils/routeObfuscation'

import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { formatPrice } from '@/i18n/format'

const { t, te } = useI18n()

const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()

const routeBookId = computed(() => String(route.params.userBookId ?? ''))
const userBookId = computed(() => decodeRouteGuid(routeBookId.value) ?? '')

const detail = ref<UserBookListingDetailDto | null>(null)
const waitlist = ref<WaitlistDto[]>([])
const cart = ref<CartDto | null>(null)
const savedIds = ref<Set<string>>(new Set())
const relatedBooks = ref<UserBookSummaryDto[]>([])
const loading = ref(true)
const error = ref('')
const actionBusy = ref(false)

const canAct = computed(() => isDemoMode || authStore.isLoggedIn)
const meId = computed(() => authStore.userProfile?.accountId ?? '')

const isOwner = computed(
  () => !!(detail.value && meId.value && detail.value.sellerAccountId === meId.value)
)

const waitingCount = computed(
  () => waitlist.value.filter((w) => w.waitlistStatus === 'Waiting').length
)

const imInQueue = computed(() =>
  waitlist.value.some((w) => w.waiterAccountId === meId.value && w.waitlistStatus === 'Waiting')
)

const inMyCart = computed(() => {
  const id = userBookId.value
  return !!cart.value?.cartItems.some((c) => c.userBookId === id)
})

const isSaved = computed(() => savedIds.value.has(userBookId.value))

const canAddToCart = computed(() => {
  if (!detail.value || !canAct.value || isOwner.value) return false
  if (detail.value.userBookStatus !== 'Listed') return false
  if (inMyCart.value || imInQueue.value) return false
  if (waitingCount.value > 0) return false
  return true
})

// 只有書被別人預約（Reserved / WaitForConfirmation）時才能加入排隊；沒人預約（Listed）就直接加入購物車。
// 已經在排隊的人隨時可以取消排隊。
const canUseQueue = computed(() => {
  if (!detail.value || !canAct.value || isOwner.value) return false
  if (inMyCart.value) return false
  if (imInQueue.value) return true
  return ['Reserved', 'WaitForConfirmation'].includes(detail.value.userBookStatus)
})

const queueButtonLabel = computed(() =>
  imInQueue.value
    ? t('books.detail.cancelQueue')
    : waitingCount.value
      ? t('books.detail.joinQueueWithCount', { n: waitingCount.value })
      : t('books.detail.joinQueue')
)

function conditionLabel(code: string) {
  return te(`books.condition.${code}`) ? t(`books.condition.${code}`) : code
}

async function loadSaved() {
  if (!canAct.value) return
  if (isDemoMode) {
    savedIds.value = new Set(demoSavedBooks.map((s) => s.book.userBookId))
    return
  }
  try {
    const { data } = await secondReaderService.getSavedBooks()
    savedIds.value = new Set(data.map((s) => s.book.userBookId))
  } catch {
    savedIds.value = new Set()
  }
}

async function loadCart() {
  if (!canAct.value) return
  if (isDemoMode) {
    const { demoCart } = await import('@/data/demoMocks')
    cart.value = demoCart
    return
  }
  try {
    const { data } = await secondReaderService.getCart()
    cart.value = data
  } catch {
    cart.value = null
  }
}

async function loadWaitlist() {
  const id = userBookId.value
  if (isDemoMode) {
    if (id.endsWith('1')) {
      waitlist.value = []
    } else {
      waitlist.value = [
        {
          userBookId: id,
          waiterAccountId: 'demo_waiter_1',
          createdAt: new Date().toISOString(),
          waitlistStatus: 'Waiting',
        },
        {
          userBookId: id,
          waiterAccountId: 'demo_waiter_2',
          createdAt: new Date().toISOString(),
          waitlistStatus: 'Waiting',
        },
      ]
    }
    return
  }
  try {
    const { data } = await secondReaderService.getWaitlist(id)
    waitlist.value = data
  } catch {
    waitlist.value = []
  }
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
  try {
    if (isDemoMode) {
      const summary = [...demoBooks, ...demoMyListedBooks].find((b) => b.userBookId === id)
      if (!summary) {
        error.value = t('books.detail.notFound')
        detail.value = null
        return
      }
      detail.value = buildDemoBookDetail(summary)
      relatedBooks.value = demoBooks.filter((b) => b.userBookId !== id).slice(0, 6)
    } else {
      const { data } = await secondReaderService.getBookById(id)
      detail.value = data
      const booksRes = await secondReaderService.getBooks(1, 16)
      relatedBooks.value = booksRes.data.filter((b) => b.userBookId !== id).slice(0, 6)
    }
    await Promise.all([loadWaitlist(), loadCart(), loadSaved()])
  } catch (err) {
    error.value = errorMessage(err, 'books.detail.loadFailed')
    detail.value = null
  } finally {
    loading.value = false
  }
}

async function onAddToCart() {
  if (!canAddToCart.value) return
  actionBusy.value = true
  try {
    if (isDemoMode) {
      notify.success(t('books.detail.demoAddedToCart'))
      return
    }
    await secondReaderService.addToCart(userBookId.value)
    notify.success(t('books.detail.addedToCart'))
    await loadCart()
  } catch (err) {
    notify.error(errorMessage(err, 'books.detail.addToCartFailed'))
  } finally {
    actionBusy.value = false
  }
}

async function onToggleQueue() {
  if (!imInQueue.value && !canUseQueue.value) return
  actionBusy.value = true
  const add = !imInQueue.value
  try {
    if (isDemoMode) {
      if (add) {
        waitlist.value = [
          ...waitlist.value,
          {
            userBookId: userBookId.value,
            waiterAccountId: meId.value,
            createdAt: new Date().toISOString(),
            waitlistStatus: 'Waiting',
          },
        ]
      } else {
        waitlist.value = waitlist.value.filter(
          (w) => !(w.waiterAccountId === meId.value && w.waitlistStatus === 'Waiting')
        )
      }
      notify.success(add ? t('books.detail.demoQueueJoined') : t('books.detail.demoQueueLeft'))
      return
    }
    await secondReaderService.toggleWaitlist(userBookId.value, add)
    notify.success(add ? t('books.detail.queueJoined') : t('books.detail.queueLeft'))
    await Promise.all([loadWaitlist(), loadCart()])
  } catch (err) {
    notify.error(errorMessage(err, 'books.detail.queueFailed'))
  } finally {
    actionBusy.value = false
  }
}

async function onToggleSave() {
  if (!canAct.value) {
    notify.warning(t('books.detail.loginFirst'))
    return
  }
  actionBusy.value = true
  const id = userBookId.value
  try {
    if (isDemoMode) {
      if (savedIds.value.has(id)) savedIds.value.delete(id)
      else savedIds.value.add(id)
      notify.success(t('books.detail.demoSaveUpdated'))
      return
    }
    if (savedIds.value.has(id)) {
      await secondReaderService.unsaveBook(id)
      savedIds.value.delete(id)
      notify.success(t('books.detail.unsaved'))
    } else {
      await secondReaderService.saveBook(id)
      savedIds.value.add(id)
      notify.success(t('books.detail.saved'))
    }
  } catch (err) {
    notify.error(errorMessage(err, 'books.detail.actionFailed'))
  } finally {
    actionBusy.value = false
  }
}

function goStore() {
  if (!detail.value) return
  void router.push({ name: 'user-profile', params: { accountId: detail.value.sellerAccountId } })
}

async function sharePage() {
  const url = window.location.href
  try {
    await navigator.clipboard.writeText(url)
    notify.success(t('books.detail.linkCopied'))
  } catch {
    notify.info(t('books.detail.copyFailed'))
  }
}

onMounted(() => {
  void load()
})
watch(userBookId, () => {
  void load()
})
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
            <button
              type="button"
              class="icon-btn"
              :disabled="!canAct"
              :aria-pressed="isSaved"
              :title="!canAct ? t('books.detail.saveLoginRequired') : isSaved ? t('books.detail.unsave') : t('books.detail.save')"
              @click="onToggleSave"
            >
              <HeartSolidIcon v-if="isSaved" class="icon saved" />
              <HeartIcon v-else class="icon" />
            </button>
          </div>
          <p class="muted">{{ detail.book.author }}</p>
          <div class="tags">
            <span class="chip chip-warn">{{ conditionLabel(detail.bookCondition) }}</span>
            <span class="chip">{{ detail.book.bookCategory }}</span>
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
              <template #n><strong>{{ waitingCount }}</strong></template>
            </i18n-t>
            <span v-if="inMyCart">{{ t('books.detail.inMyCart') }}</span>
            <span v-else-if="imInQueue">{{ t('books.detail.inQueue') }}</span>
          </p>

          <BookOwnerActions
            v-if="isOwner"
            :user-book-id="detail.userBookId"
            :status="detail.userBookStatus"
            :title="detail.book.title"
            @changed="load"
            @removed="router.replace('/me/books')"
          />
          <div v-if="!isOwner" class="row">
            <button
              type="button"
              class="btn btn-primary cta"
              :disabled="!canAddToCart || actionBusy"
              :title="
                isOwner
                  ? t('books.detail.ownBook')
                  : waitingCount > 0
                    ? t('books.detail.cartBlockedByQueue')
                    : imInQueue
                      ? t('books.detail.cartBlockedInQueue')
                      : ''
              "
              @click="onAddToCart"
            >
              {{ t('books.detail.addToCart') }}
            </button>
            <button
              type="button"
              class="btn btn-primary cta"
              :disabled="!canUseQueue || actionBusy"
              :title="!canAct ? t('books.detail.loginRequired') : inMyCart ? t('books.detail.alreadyInCart') : !canUseQueue ? t('books.detail.noReservation') : ''"
              @click="onToggleQueue"
            >
              {{ queueButtonLabel }}
            </button>
            <button type="button" class="btn" :disabled="actionBusy" :aria-label="t('books.detail.linkCopied')" @click="sharePage"><LinkIcon class="icon-sm" /></button>
          </div>

          <div v-if="!isOwner" class="banner banner-warn" role="status">
            <i18n-t keypath="books.detail.queueRule" tag="span">
              <template #title
                ><strong>{{ t('books.detail.queueRuleTitle') }}</strong></template
              >
            </i18n-t>
          </div>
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
.saved {
  color: var(--danger);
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
.cta {
  flex: 1 1 120px;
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
