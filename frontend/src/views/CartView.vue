<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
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
  <section class="page">
    <button type="button" class="back" @click="router.back()">← {{ t('cart.title') }}</button>
    <h1>
      {{ t('cart.title') }}
      <span class="count">{{ t('cart.itemCount', { n: cart?.cartItems?.length || 0 }) }}</span>
    </h1>
    <p v-if="error" class="error">{{ error }}</p>
    <p v-if="loading && !isDemoMode">{{ t('common.state.loading') }}</p>
    <div v-else class="layout">
      <div class="main">
        <ul class="list">
          <li v-for="item in cart?.cartItems || []" :key="item.userBookId" class="card">
            <button type="button" class="remove" :title="t('cart.removeItem')" :aria-label="t('cart.removeItem')" @click="remove(item.userBookId)">🗑</button>
            <div class="book-cover">{{ item.book.title.slice(0, 6) }}</div>
            <div class="body">
              <h3>{{ item.book.title }}</h3>
              <p class="meta">
                {{ item.book.author }} · {{ bookConditionLabel(item.bookCondition || '') }} ·
                {{ t('cart.seller', { seller: item.sellerAccountId }) }}
              </p>
              <div class="fields">
                <label class="field"
                  >{{ t('cart.deliveryMethod') }}<span class="req">*</span>
                  <select
                    v-model="itemSelections[item.userBookId]!.delivery"
                    class="sel"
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
                    class="sel"
                  >
                    <option value="" disabled>{{ t('cart.choosePay') }}</option>
                    <option v-for="o in payOptsFor(item)" :key="o.value" :value="o.value">
                      {{ o.label }}
                    </option>
                  </select>
                </label>
              </div>
            </div>
            <div class="right">
              <p class="price">{{ formatPrice(item.price) }}</p>
            </div>
          </li>
        </ul>
        <div class="note-block">
          <label for="orderNote">{{ t('cart.orderNote') }}</label>
          <textarea
            id="orderNote"
            v-model="orderNote"
            rows="3"
            class="note"
            :placeholder="t('cart.orderNotePlaceholder')"
          />
        </div>
      </div>
      <aside class="summary">
        <h3>{{ t('cart.summary') }}</h3>
        <p class="line">
          <span>{{ t('cart.subtotal') }}</span><strong>{{ formatPrice(subtotal()) }}</strong>
        </p>
        <p class="line"><span>{{ t('cart.shipping') }}</span><span class="hint">{{ t('cart.shippingHint') }}</span></p>
        <hr class="hr" />
        <p class="line total">
          <span>{{ t('cart.total') }}</span><strong>{{ formatPrice(subtotal()) }}</strong>
        </p>
        <button
          class="checkout"
          type="button"
          :disabled="!!submitting"
          @click="validateAndCheckout"
        >
          {{ t('cart.checkout') }}
        </button>
        <p class="tips-title">{{ t('cart.tipsTitle') }}</p>
        <ul class="tips">
          <li>{{ t('cart.tip1') }}</li>
          <li>{{ t('cart.tip2') }}</li>
          <li>{{ t('cart.tip3') }}</li>
        </ul>
      </aside>
    </div>
    <p v-if="!loading && (!cart || cart.cartItems.length === 0)">{{ t('cart.empty') }}</p>
  </section>
</template>

<style scoped>
.page {
  max-width: 1100px;
  margin: 0 auto;
  padding: 1rem 1.25rem 2rem;
}
.back {
  border: none;
  background: none;
  color: var(--text-2);
  font-size: 15px;
  cursor: pointer;
  padding: 0 0 0.5rem;
}
.back:hover {
  text-decoration: underline;
}
h1 {
  font-size: 1.5rem;
  font-weight: 800;
  margin: 0 0 1rem;
}
.count {
  color: var(--text-muted);
  font-size: 1rem;
  font-weight: 600;
}
.layout {
  display: grid;
  grid-template-columns: 1fr 300px;
  gap: 24px;
  align-items: start;
}
.list {
  list-style: none;
  padding: 0;
  margin: 0;
  display: grid;
  gap: 0.75rem;
}
.card {
  position: relative;
  border: 1px solid var(--border);
  border-radius: 12px;
  background: var(--surface);
  padding: 0.85rem 0.9rem 0.85rem 0.9rem;
  display: grid;
  grid-template-columns: 88px 1fr auto;
  gap: 12px;
  align-items: start;
}
.remove {
  position: absolute;
  top: 10px;
  right: 10px;
  border: none;
  background: transparent;
  font-size: 1rem;
  cursor: pointer;
  line-height: 1;
  opacity: 0.7;
}
.remove:hover {
  opacity: 1;
}
.book-cover {
  width: 88px;
  height: 110px;
  border-radius: 8px;
  background: var(--surface-2);
  display: grid;
  place-items: center;
  text-align: center;
  font-weight: 700;
  font-size: 12px;
  color: var(--text-2);
}
.body h3 {
  font-weight: 700;
  font-size: 1rem;
  margin: 0 0 4px;
  padding-right: 2rem;
}
.meta {
  color: var(--text-2);
  font-size: 13px;
  margin: 0 0 10px;
}
.fields {
  display: grid;
  gap: 8px;
  max-width: 360px;
}
.field {
  display: grid;
  gap: 4px;
  font-size: 13px;
  color: var(--text);
  font-weight: 600;
}
.req {
  color: var(--danger);
  margin-left: 2px;
}
.sel {
  font-weight: 500;
  border: 1px solid var(--border-strong);
  border-radius: 8px;
  padding: 8px 10px;
  background: var(--surface);
}
.right {
  text-align: right;
  padding-top: 0.2rem;
}
.price {
  font-weight: 800;
  font-size: 1.25rem;
  margin: 0;
}
.note-block {
  margin-top: 1rem;
}
.note-block label {
  display: block;
  font-size: 14px;
  font-weight: 600;
  margin-bottom: 6px;
  color: var(--text);
}
.note {
  width: 100%;
  box-sizing: border-box;
  border: 1px solid var(--border);
  border-radius: 10px;
  padding: 10px 12px;
  font: inherit;
  resize: vertical;
  min-height: 72px;
}
.summary {
  position: sticky;
  top: 100px;
  background: var(--surface);
  border: 1px solid var(--border);
  border-radius: 12px;
  padding: 16px 16px 20px;
}
.summary h3 {
  margin: 0 0 12px;
  font-size: 1.1rem;
}
.line {
  display: flex;
  justify-content: space-between;
  margin: 10px 0;
  font-size: 15px;
}
.hint {
  color: var(--text-muted);
  font-size: 14px;
}
.hr {
  border: 0;
  border-top: 1px solid var(--border);
  margin: 8px 0;
}
.total {
  font-size: 1.1rem;
  font-weight: 700;
}
.checkout {
  width: 100%;
  background: var(--accent);
  color: var(--on-accent);
  border: 1px solid var(--accent);
  border-radius: 10px;
  padding: 12px 16px;
  font-size: 16px;
  font-weight: 700;
  cursor: pointer;
  margin-top: 4px;
}
.checkout:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}
.tips-title {
  margin: 1rem 0 0.4rem;
  font-size: 14px;
  font-weight: 600;
  color: var(--text);
}
.tips {
  margin: 0;
  padding-left: 1.1rem;
  color: var(--text-muted);
  font-size: 12px;
  line-height: 1.5;
}
.error {
  color: var(--danger);
}
@media (max-width: 960px) {
  .layout {
    grid-template-columns: 1fr;
  }
  .summary {
    position: static;
  }
  .card {
    grid-template-columns: 72px 1fr;
  }
  .right {
    grid-column: 1 / -1;
    text-align: left;
  }
  .book-cover {
    width: 72px;
    height: 92px;
  }
}
</style>
