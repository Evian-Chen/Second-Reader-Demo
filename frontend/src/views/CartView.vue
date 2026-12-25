<script setup lang="ts">
import { ArrowLeftIcon, ShoppingCartIcon } from '@heroicons/vue/24/outline'
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { CartDto, CartItemListingDto, CheckoutCartPayload, DeliveryMethod, PayMethod } from '@/api/types/secondReader'
import CartItemCard from '@/components/cart/CartItemCard.vue'
import CartSummary from '@/components/cart/CartSummary.vue'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { notify } from '@/utils/toast'

const router = useRouter()
const { t } = useI18n()

const cart = ref<CartDto | null>(null)
const loading = ref(false)
const error = ref('')
const orderNote = ref('')
const itemSelections = ref<Record<string, { payment: '' | PayMethod; delivery: '' | DeliveryMethod }>>({})
const submitting = ref(false)
const clearing = ref(false)

const subtotal = computed(() => (cart.value?.cartItems ?? []).reduce((sum, item) => sum + item.price, 0))

/** 倒數用的目前時間，每 30 秒更新 */
const now = ref(Date.now())
const clock = setInterval(() => (now.value = Date.now()), 30_000)
onBeforeUnmount(() => clearInterval(clock))
const hasExpired = computed(
  () => !!cart.value?.cartItems.some((item) => item.expiresAt && Date.parse(item.expiresAt) <= now.value)
)

function initSelections(items: CartItemListingDto[]) {
  const chosen = <T extends string>(value?: T) => (value && value !== 'Undefined' ? value : '')
  itemSelections.value = Object.fromEntries(
    items.map((it) => [it.userBookId, { payment: chosen(it.buyerPayMethod), delivery: chosen(it.buyerDeliveryMethod) }])
  )
}

const fetchCart = async () => {
  if (isDemoMode) return
  loading.value = true
  error.value = ''
  try {
    const { data } = await secondReaderService.getCart()
    initSelections(data.cartItems)
    cart.value = data
  } catch (err) {
    error.value = errorMessage(err, 'cart.loadFailed')
  } finally {
    loading.value = false
  }
}

const clearCart = async () => {
  if (!window.confirm(t('cart.clearConfirm'))) return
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

const remove = async (userBookId: string) => {
  try {
    await secondReaderService.removeCartItem(userBookId)
    await fetchCart()
  } catch (err) {
    notify.error(errorMessage(err, 'cart.removeFailed'))
  }
}

const validateAndCheckout = async () => {
  const bookMethodsPair: CheckoutCartPayload['bookMethodsPair'] = {}
  for (const item of cart.value?.cartItems ?? []) {
    const { payment, delivery } = itemSelections.value[item.userBookId]!
    if (!payment) {
      notify.warning(t('cart.needPay', { title: item.book.title }))
      return
    }
    if (!delivery) {
      notify.warning(t('cart.needDelivery', { title: item.book.title }))
      return
    }
    bookMethodsPair[item.userBookId] = { paymentMethod: payment, deliveryMethod: delivery }
  }

  submitting.value = true
  try {
    await secondReaderService.checkoutCart({ bookMethodsPair, note: orderNote.value.trim() || undefined })
    notify.success(t('cart.orderCreated'))
    orderNote.value = ''
    void router.push({ name: 'orders' })
  } catch (err) {
    notify.error(errorMessage(err, 'cart.checkoutFailed'))
  } finally {
    submitting.value = false
  }
}

onMounted(fetchCart)
</script>

<template>
  <section class="page page-wide">
    <button type="button" class="btn btn-text back" @click="router.back()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>
    <h1>
      {{ t('cart.title') }}
      <span class="muted">{{ t('cart.itemCount', { n: cart?.cartItems?.length || 0 }) }}</span>
    </h1>
    <p v-if="error" class="error">{{ error }}</p>
    <p v-if="loading" class="state">{{ t('common.state.loading') }}</p>
    <div v-else-if="cart?.cartItems?.length" class="layout">
      <div class="main">
        <ul class="list">
          <CartItemCard
            v-for="item in cart.cartItems"
            :key="item.userBookId"
            v-model:delivery="itemSelections[item.userBookId]!.delivery"
            v-model:payment="itemSelections[item.userBookId]!.payment"
            :item="item"
            :now="now"
            @remove="remove(item.userBookId)"
          />
        </ul>
        <div class="field">
          <label for="orderNote">{{ t('cart.orderNote') }}</label>
          <textarea
            id="orderNote"
            v-model="orderNote"
            rows="3"
            maxlength="500"
            class="input"
            :placeholder="t('cart.orderNotePlaceholder')"
          />
        </div>
      </div>
      <CartSummary
        :subtotal="subtotal"
        :has-expired="hasExpired"
        :submitting="submitting"
        :clearing="clearing"
        @checkout="validateAndCheckout"
        @clear="clearCart"
      />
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
@media (max-width: 1024px) {
  .layout {
    grid-template-columns: 1fr;
  }
}
</style>
