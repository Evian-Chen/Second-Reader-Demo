import { useQuery } from '@tanstack/vue-query'
import { computed, reactive, ref, type Ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { changed } from '@/queries/changes'
import { bookDetail, bookWaitlist, myCart } from '@/queries/options'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { notify } from '@/utils/toast'

/** 書籍頁的購物車與排隊狀態。先顯示快取的內容，但按鈕要等最新狀態回來才能按。 */
export function useBookReservation(userBookId: Ref<string>) {
  const { t } = useI18n()
  const authStore = useAuthStore()

  const detail = useQuery(computed(() => bookDetail(userBookId.value)))
  const waitlist = useQuery(computed(() => bookWaitlist(userBookId.value)))
  const cart = useQuery(computed(() => myCart(authStore.isLoggedIn)))
  const busy = ref(false)

  const status = computed(() => detail.data.value?.userBookStatus ?? '')
  const upToDate = computed(
    () =>
      !detail.isPlaceholderData.value &&
      !detail.isFetching.value &&
      !waitlist.isFetching.value &&
      !cart.isFetching.value
  )

  const meId = computed(() => authStore.userProfile?.accountId ?? '')
  const isOwner = computed(() => !!meId.value && detail.data.value?.sellerAccountId === meId.value)
  const waiting = computed(() => (waitlist.data.value ?? []).filter((w) => w.waitlistStatus === 'Waiting'))
  const waitingCount = computed(() => waiting.value.length)
  const inQueue = computed(() => waiting.value.some((w) => w.waiterAccountId === meId.value))
  const inCart = computed(() => !!cart.data.value?.cartItems.some((c) => c.userBookId === userBookId.value))
  const usable = computed(() => !!detail.data.value && upToDate.value && authStore.isLoggedIn && !isOwner.value)

  const canAddToCart = computed(
    () => usable.value && status.value === 'Listed' && !inCart.value && waitingCount.value === 0
  )

  // 只有書被別人預約（Reserved / WaitForConfirmation）時才能加入排隊；沒人預約（Listed）就直接加入購物車。
  // 已經在排隊的人隨時可以取消排隊。
  const canUseQueue = computed(
    () => usable.value && !inCart.value && (inQueue.value || ['Reserved', 'WaitForConfirmation'].includes(status.value))
  )

  async function run(action: () => Promise<unknown>, success: string, fallback: string) {
    if (busy.value || demoBlocked()) return
    busy.value = true
    try {
      await action()
      notify.success(t(success))
    } catch (err) {
      notify.error(errorMessage(err, fallback))
    }
    // 失敗多半是書的狀態已經改變（例如被別人搶先），一樣要更新畫面
    await changed.trade()
    busy.value = false
  }

  async function addToCart() {
    if (!canAddToCart.value) return
    await run(() => secondReaderService.addToCart(userBookId.value), 'books.detail.addedToCart', 'books.detail.addToCartFailed')
  }

  async function toggleQueue() {
    if (!canUseQueue.value) return
    const add = !inQueue.value
    await run(
      () => secondReaderService.toggleWaitlist(userBookId.value, add),
      add ? 'books.detail.queueJoined' : 'books.detail.queueLeft',
      'books.detail.queueFailed'
    )
  }

  return reactive({ isOwner, waitingCount, inQueue, inCart, canAddToCart, canUseQueue, busy, addToCart, toggleQueue })
}

export type BookReservation = ReturnType<typeof useBookReservation>
