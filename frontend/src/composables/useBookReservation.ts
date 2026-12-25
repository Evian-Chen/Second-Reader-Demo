import { computed, reactive, ref, type Ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type { CartDto, UserBookListingDetailDto, WaitlistDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { notify } from '@/utils/toast'

/**
 * 書籍頁的購物車與排隊狀態。`load()` 可以和書籍資料同時開始；完成前按鈕先停用。
 */
export function useBookReservation(userBookId: Ref<string>, detail: Ref<UserBookListingDetailDto | null>) {
  const { t } = useI18n()
  const authStore = useAuthStore()

  const waitlist = ref<WaitlistDto[]>([])
  const cart = ref<CartDto | null>(null)
  const ready = ref(false)
  const busy = ref(false)

  const meId = computed(() => authStore.userProfile?.accountId ?? '')
  const isOwner = computed(() => !!meId.value && detail.value?.sellerAccountId === meId.value)
  const waiting = computed(() => waitlist.value.filter((w) => w.waitlistStatus === 'Waiting'))
  const waitingCount = computed(() => waiting.value.length)
  const inQueue = computed(() => waiting.value.some((w) => w.waiterAccountId === meId.value))
  const inCart = computed(() => !!cart.value?.cartItems.some((c) => c.userBookId === userBookId.value))
  const usable = computed(() => !!detail.value && ready.value && authStore.isLoggedIn && !isOwner.value)

  const canAddToCart = computed(
    () => usable.value && detail.value!.userBookStatus === 'Listed' && !inCart.value && waitingCount.value === 0
  )

  // 只有書被別人預約（Reserved / WaitForConfirmation）時才能加入排隊；沒人預約（Listed）就直接加入購物車。
  // 已經在排隊的人隨時可以取消排隊。
  const canUseQueue = computed(
    () =>
      usable.value &&
      !inCart.value &&
      (inQueue.value || ['Reserved', 'WaitForConfirmation'].includes(detail.value!.userBookStatus))
  )

  async function loadCart() {
    if (!(await authStore.ready())) return
    try {
      cart.value = (await secondReaderService.getCart()).data
    } catch {
      cart.value = null
    }
  }

  async function loadWaitlist() {
    try {
      waitlist.value = (await secondReaderService.getWaitlist(userBookId.value)).data
    } catch {
      waitlist.value = []
    }
  }

  async function load() {
    const id = userBookId.value
    ready.value = false
    if (!isDemoMode) await Promise.all([loadWaitlist(), loadCart()])
    if (id === userBookId.value) ready.value = true
  }

  async function run(action: () => Promise<void>, fallback: string) {
    if (busy.value || demoBlocked()) return
    busy.value = true
    try {
      await action()
    } catch (err) {
      notify.error(errorMessage(err, fallback))
    } finally {
      busy.value = false
    }
  }

  async function addToCart() {
    if (!canAddToCart.value) return
    await run(async () => {
      await secondReaderService.addToCart(userBookId.value)
      notify.success(t('books.detail.addedToCart'))
      await loadCart()
    }, 'books.detail.addToCartFailed')
  }

  async function toggleQueue() {
    if (!canUseQueue.value) return
    const add = !inQueue.value
    await run(async () => {
      await secondReaderService.toggleWaitlist(userBookId.value, add)
      notify.success(add ? t('books.detail.queueJoined') : t('books.detail.queueLeft'))
      await Promise.all([loadWaitlist(), loadCart()])
    }, 'books.detail.queueFailed')
  }

  return reactive({ isOwner, waitingCount, inQueue, inCart, canAddToCart, canUseQueue, busy, load, addToCart, toggleQueue })
}

export type BookReservation = ReturnType<typeof useBookReservation>
