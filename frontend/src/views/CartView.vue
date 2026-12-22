<script setup lang="ts">
import { ArrowLeftIcon, ClockIcon, ShoppingCartIcon, TrashIcon } from '@heroicons/vue/24/outline'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { formatPrice } from '@/i18n/format'
import { notify } from '@/utils/toast'
import { secondReaderService } from '@/services/secondReaderService'
import type { CartDto, PayMethod, DeliveryMethod, CartItemListingDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { demoCart } from '@/data/demoMocks'
import {
  payMethodOptions,
  deliveryMethodOptions,
  bookConditionLabel,
} from '@/utils/orderDisplay'

const router = useRouter()
const { t } = useI18n()

const cart = ref<CartDto | null>(null)
const loading = ref(false)
const error = ref('')
const orderNote = ref('')
const itemSelections = ref<
  Record<string, { payment: '' | PayMethod; delivery: '' | DeliveryMethod }>
>({})
const submitting = ref(false)

const isPay = (m: string): m is PayMethod => m === 'Cash' || m === 'BankTransfer' || m === 'Other'
const isDel = (m: string): m is DeliveryMethod =>
  m === 'FaceToFace' || m === 'Mail' || m === 'ConvenienceStore' || m === 'Other'

function buildEmptySelection() {
  return { payment: '' as const, delivery: '' as const }
}

function initSelections(items: CartItemListingDto[]) {
  const next: typeof itemSelections.value = {}
  for (const it of items) {
    const bp = it.buyerPayMethod
    const bd = it.buyerDeliveryMethod
    const pay = bp && isPay(String(bp)) ? bp : ('' as const)
    const del = bd && isDel(String(bd)) ? bd : ('' as const)
    next[it.userBookId] = { payment: pay, delivery: del }
  }
  itemSelections.value = next
}

/** 倒數用的目前時間，每 30 秒更新 */
const now = ref(Date.now())
const clock = setInterval(() => (now.value = Date.now()), 30_000)
onBeforeUnmount(() => clearInterval(clock))

const isExpired = (item: CartItemListingDto) => !!item.expiresAt && Date.parse(item.expiresAt) <= now.value
const hasExpired = computed(() => !!cart.value?.cartItems.some(isExpired))

function timeLeft(item: CartItemListingDto) {
  const minutes = Math.floor((Date.parse(item.expiresAt!) - now.value) / 60_000)
  if (minutes < 1) return t('cart.lessThanMinute')
  if (minutes < 60) return t('cart.minutes', { m: minutes })
  return t('cart.hoursMinutes', { h: Math.floor(minutes / 60), m: minutes % 60 })
}

const clearing = ref(false)
const clearCart = async () => {
  if (!window.confirm(t('cart.clearConfirm'))) return
  if (isDemoMode) {
    cart.value = { ...cart.value!, cartItems: [] }
    itemSelections.value = {}
    return
  }
  clearing.value = true
  try {
    await secondReaderService.clearCart()
    await fetchCart()
  } catch (err) {
    notify.error(errorMessage(err, 'cart.clearFailed'))
  } finally {
    clearing.value = false
  }
}

const fetchCart = async () => {
  if (isDemoMode) {
    cart.value = { ...demoCart, cartItems: [...demoCart.cartItems] }
    initSelections(cart.value.cartItems)
    return
  }
  loading.value = true
  error.value = ''
  try {
    const { data } = await secondReaderService.getCart()
    cart.value = data
    initSelections(data.cartItems)
  } catch (err) {
    error.value = errorMessage(err, 'cart.loadFailed')
  } finally {
    loading.value = false
  }
}

const payOptsFor = (item: CartItemListingDto) => {
  const set = item.sellerPayMethods?.filter(isPay)
  if (set?.length) {
    return payMethodOptions.filter((o) => set.includes(o.value))
  }
  return payMethodOptions
}

const delOptsFor = (item: CartItemListingDto) => {
  const set = item.sellerDeliveryMethods?.filter(isDel)
  if (set?.length) {
    return deliveryMethodOptions.filter((o) => set.includes(o.value))
  }
  return deliveryMethodOptions
}

const remove = async (userBookId: string) => {
  if (isDemoMode) {
    if (!cart.value) return
    cart.value = {
      ...cart.value,
      cartItems: cart.value.cartItems.filter((i) => i.userBookId !== userBookId),
    }
    const rest = { ...itemSelections.value }
    delete rest[userBookId]
    itemSelections.value = rest
    return
  }
  try {
    await secondReaderService.removeCartItem(userBookId)
    await fetchCart()
  } catch (err) {
    notify.error(errorMessage(err, 'cart.removeFailed'))
  }
}

const subtotal = () =>
  (cart.value?.cartItems || []).reduce((acc, item) => acc + item.price, 0)

const validateAndCheckout = async () => {
  const items = cart.value?.cartItems || []
  if (items.length === 0) {
    notify.warning(t('cart.emptyWarning'))
    return
  }
  for (const it of items) {
    const s = itemSelections.value[it.userBookId] || buildEmptySelection()
    if (!s.payment) {
      notify.warning(t('cart.needPay', { title: it.book.title }))
      return
    }
    if (!s.delivery) {
      notify.warning(t('cart.needDelivery', { title: it.book.title }))
      return
    }
  }

  const bookMethodsPair: Record<string, { paymentMethod: PayMethod; deliveryMethod: DeliveryMethod }> = {}
  for (const it of items) {
    const s = itemSelections.value[it.userBookId]!
    const p = s.payment
    const d = s.delivery
    if (!p || !d) continue
    bookMethodsPair[it.userBookId] = {
      paymentMethod: p,
      deliveryMethod: d,
    }
  }

  if (isDemoMode) {
    notify.success(t('cart.demoOrderSent'))
    cart.value = { ...cart.value!, cartItems: [] }
    itemSelections.value = {}
    void router.push({ name: 'orders' })
    return
  }

  submitting.value = true
  try {
    await secondReaderService.checkoutCart({ bookMethodsPair })
    notify.success(t('cart.orderCreated'))
    orderNote.value = ''
    await fetchCart()
    void router.push({ name: 'orders' })
  } catch (err) {
    notify.error(errorMessage(err, 'cart.checkoutFailed'))
  } finally {
    submitting.value = false
  }
}

onMounted(fetchCart)
watch(
  () => cart.value?.cartItems,
  (items) => {
    if (items?.length) initSelections(items)
  },
  { deep: true }
)
</script>

<template>
  <section class="page page-wide">
    <button type="button" class="btn btn-text back" @click="router.back()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>
    <h1>
      {{ t('cart.title') }}
      <span class="muted">{{ t('cart.itemCount', { n: cart?.cartItems?.length || 0 }) }}</span>
    </h1>
    <p v-if="error" class="error">{{ error }}</p>
    <p v-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>
    <div v-else-if="cart?.cartItems?.length" class="layout">
      <div class="main">
        <ul class="list">
          <li v-for="item in cart.cartItems" :key="item.userBookId" class="card item">
            <button type="button" class="icon-btn remove" :title="t('cart.removeItem')" :aria-label="t('cart.removeItem')" @click="remove(item.userBookId)"><TrashIcon class="icon" /></button>
            <div class="book-cover">{{ item.book.title.slice(0, 6) }}</div>
            <div class="body">
              <h3>{{ item.book.title }}</h3>
              <p class="muted">
                {{ item.book.author }} · {{ bookConditionLabel(item.bookCondition || '') }} ·
                {{ t('cart.seller', { seller: item.sellerAccountId }) }}
              </p>
              <div class="fields">
                <label class="field"
                  >{{ t('cart.deliveryMethod') }}<span class="req">*</span>
                  <select
                    v-model="itemSelections[item.userBookId]!.delivery"
                    class="input"
                    required
                  >
                    <option value="" disabled>{{ t('cart.chooseDelivery') }}</option>
                    <option v-for="o in delOptsFor(item)" :key="o.value" :value="o.value">
                      {{ o.label }}
                    </option>
                  </select>
                </label>
                <label class="field"
                  >{{ t('cart.payMethod') }}<span class="req">*</span>
                  <select
                    v-model="itemSelections[item.userBookId]!.payment"
                    class="input"
                  >
                    <option value="" disabled>{{ t('cart.choosePay') }}</option>
                    <option v-for="o in payOptsFor(item)" :key="o.value" :value="o.value">
                      {{ o.label }}
                    </option>
                  </select>
                </label>
              </div>
              <p v-if="isExpired(item)" class="error" role="status">{{ t('cart.expired') }}</p>
              <p v-else-if="item.expiresAt" class="faint row">
                <ClockIcon class="icon-sm" />{{ t('cart.timeLeft', { time: timeLeft(item) }) }}
              </p>
              <p class="price">{{ formatPrice(item.price) }}</p>
            </div>
          </li>
        </ul>
        <div class="field">
          <label for="orderNote">{{ t('cart.orderNote') }}</label>
          <textarea
            id="orderNote"
            v-model="orderNote"
            rows="3"
            class="input"
            :placeholder="t('cart.orderNotePlaceholder')"
          />
        </div>
      </div>
      <aside class="card summary stack">
        <h3>{{ t('cart.summary') }}</h3>
        <p class="line">
          <span>{{ t('cart.subtotal') }}</span><strong>{{ formatPrice(subtotal()) }}</strong>
        </p>
        <p class="line"><span>{{ t('cart.shipping') }}</span><span class="muted">{{ t('cart.shippingHint') }}</span></p>
        <hr />
        <p class="line total">
          <span>{{ t('cart.total') }}</span><strong>{{ formatPrice(subtotal()) }}</strong>
        </p>
        <button
          class="btn btn-primary btn-block"
          type="button"
          :disabled="submitting || hasExpired"
          @click="validateAndCheckout"
        >
          {{ t('cart.checkout') }}
        </button>
        <p v-if="hasExpired" class="error">{{ t('cart.hasExpired') }}</p>
        <button type="button" class="btn btn-danger btn-block" :disabled="clearing || submitting" @click="clearCart">
          {{ t('cart.clear') }}
        </button>
        <h3 class="tips-title">{{ t('cart.tipsTitle') }}</h3>
        <ul class="tips faint">
          <li>{{ t('cart.tip1') }}</li>
          <li>{{ t('cart.tip2') }}</li>
          <li>{{ t('cart.tip3') }}</li>
        </ul>
      </aside>
    </div>
    <p v-else class="state"><ShoppingCartIcon class="icon" />{{ t('cart.empty') }}</p>
  </section>
</template>

<style scoped>
.layout {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 320px;
  gap: var(--space-5);
  align-items: start;
}
.main {
  display: flex;
  flex-direction: column;
  gap: var(--space-4);
}
.item {
  display: grid;
  grid-template-columns: 80px minmax(0, 1fr);
  gap: var(--space-3);
  position: relative;
}
.remove {
  position: absolute;
  top: var(--space-2);
  right: var(--space-2);
}
.book-cover {
  display: grid;
  place-items: center;
  width: 80px;
  height: 104px;
  padding: var(--space-1);
  border-radius: var(--radius-sm);
  background: var(--surface-2);
  font-size: var(--fs-xs);
  font-weight: 700;
  text-align: center;
}
.body {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
}
.body h3 {
  padding-right: var(--control);
}
.fields {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
  gap: var(--space-2);
}
.req {
  color: var(--danger);
  margin-left: 2px;
}
.fields .field {
  display: block;
}
.fields .input {
  display: block;
  margin-top: var(--space-1);
}
.body .price {
  text-align: right;
  font-size: var(--fs-lg);
}
.summary {
  position: sticky;
  top: calc(var(--header-h) + var(--space-4));
}
.line {
  display: flex;
  justify-content: space-between;
  gap: var(--space-2);
  font-size: var(--fs-sm);
}
.total {
  font-size: var(--fs-md);
  font-weight: 700;
}
hr {
  width: 100%;
  border: 0;
  border-top: 1px solid var(--border);
}
.tips-title {
  font-size: var(--fs-sm);
}
.tips {
  list-style: disc;
  padding-left: var(--space-4);
}
@media (max-width: 1024px) {
  .layout {
    grid-template-columns: 1fr;
  }
  .summary {
    position: static;
  }
}
</style>
