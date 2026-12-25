<script setup lang="ts">
import { ArrowLeftIcon, ShoppingCartIcon } from '@heroicons/vue/24/outline'
import { useQuery } from '@tanstack/vue-query'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { CheckoutCartPayload, DeliveryMethod, PayMethod } from '@/api/types/secondReader'
import LoadingState from '@/components/LoadingState.vue'
import CartItemCard from '@/components/cart/CartItemCard.vue'
import CartSummary from '@/components/cart/CartSummary.vue'
import { errorMessage } from '@/i18n/errors'
import { changed } from '@/queries/changes'
import { useLoadError } from '@/queries/errors'
import { myCart } from '@/queries/options'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { notify } from '@/utils/toast'

const router = useRouter()
const { t } = useI18n()

const authStore = useAuthStore()
const query = useQuery(computed(() => myCart(authStore.isLoggedIn)))
const { data: cart, isLoading: loading, isFetching } = query
const error = useLoadError(query, 'cart.loadFailed')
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

// 背景更新時保留已經選好的方式，只補上新加入的書
watch(
  cart,
  (data) => {
    const chosen = <T extends string>(value?: T) => (value && value !== 'Undefined' ? value : '')
    itemSelections.value = Object.fromEntries(
      (data?.cartItems ?? []).map((it) => [
        it.userBookId,
        itemSelections.value[it.userBookId] ?? { payment: chosen(it.buyerPayMethod), delivery: chosen(it.buyerDeliveryMethod) },
      ])
    )
  },
  { immediate: true, flush: 'sync' }
)

const clearCart = async () => {
  if (!window.confirm(t('cart.clearConfirm'))) return
  clearing.value = true
  try {
    await secondReaderService.clearCart()
    await changed.trade()
  } catch (err) {
    notify.error(errorMessage(err, 'cart.clearFailed'))
  } finally {
    clearing.value = false
  }
}

const remove = async (userBookId: string) => {
  try {
    await secondReaderService.removeCartItem(userBookId)
    await changed.trade()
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
    void changed.trade()
    await router.push({ name: 'orders' })
  } catch (err) {
    notify.error(errorMessage(err, 'cart.checkoutFailed'))
    void changed.trade() // 多半是保留逾期或書的狀態已改變
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <section class="page page-wide">
    <button type="button" class="btn btn-text back" @click="router.back()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>
    <h1>
      {{ t('cart.title') }}
      <span class="muted">{{ t('cart.itemCount', { n: cart?.cartItems?.length || 0 }) }}</span>
    </h1>
    <p v-if="error" class="error">{{ error }}</p>
    <LoadingState v-if="loading" />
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
        :submitting="submitting || isFetching"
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
