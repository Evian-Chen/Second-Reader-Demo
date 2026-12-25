<script setup lang="ts">
import { ClockIcon, TrashIcon } from '@heroicons/vue/24/outline'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { CartItemListingDto, DeliveryMethod, PayMethod } from '@/api/types/secondReader'
import { formatPrice } from '@/i18n/format'
import { bookConditionLabel, deliveryMethodOptions, payMethodOptions } from '@/utils/orderDisplay'

/** 購物車裡的一本書：出貨 / 付款方式與保留倒數 */
const props = defineProps<{ item: CartItemListingDto; now: number }>()
const emit = defineEmits<{ remove: [] }>()
const delivery = defineModel<'' | DeliveryMethod>('delivery', { required: true })
const payment = defineModel<'' | PayMethod>('payment', { required: true })
const { t } = useI18n()

/** 只列出賣家接受的方式；賣家沒設定就全部列出 */
const payOptions = computed(() => {
  const allowed = payMethodOptions.filter((o) => props.item.sellerPayMethods?.includes(o.value))
  return allowed.length ? allowed : payMethodOptions
})
const deliveryOptions = computed(() => {
  const allowed = deliveryMethodOptions.filter((o) => props.item.sellerDeliveryMethods?.includes(o.value))
  return allowed.length ? allowed : deliveryMethodOptions
})

const msLeft = computed(() => Date.parse(props.item.expiresAt ?? '') - props.now)
const expired = computed(() => msLeft.value <= 0)
const timeLeft = computed(() => {
  const minutes = Math.floor(msLeft.value / 60_000)
  if (minutes < 1) return t('cart.lessThanMinute')
  if (minutes < 60) return t('cart.minutes', { m: minutes })
  return t('cart.hoursMinutes', { h: Math.floor(minutes / 60), m: minutes % 60 })
})
</script>

<template>
  <li class="card item">
    <button type="button" class="icon-btn remove" :title="t('cart.removeItem')" :aria-label="t('cart.removeItem')" @click="emit('remove')"><TrashIcon class="icon" /></button>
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
            v-model="delivery"
            class="input"
            required
          >
            <option value="" disabled>{{ t('cart.chooseDelivery') }}</option>
            <option v-for="o in deliveryOptions" :key="o.value" :value="o.value">
              {{ o.label }}
            </option>
          </select>
        </label>
        <label class="field"
          >{{ t('cart.payMethod') }}<span class="req">*</span>
          <select
            v-model="payment"
            class="input"
          >
            <option value="" disabled>{{ t('cart.choosePay') }}</option>
            <option v-for="o in payOptions" :key="o.value" :value="o.value">
              {{ o.label }}
            </option>
          </select>
        </label>
      </div>
      <p v-if="expired" class="error" role="status">{{ t('cart.expired') }}</p>
      <p v-else-if="item.expiresAt" class="faint row">
        <ClockIcon class="icon-sm" />{{ t('cart.timeLeft', { time: timeLeft }) }}
      </p>
      <p class="price">{{ formatPrice(item.price) }}</p>
    </div>
  </li>
</template>

<style scoped>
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
</style>
