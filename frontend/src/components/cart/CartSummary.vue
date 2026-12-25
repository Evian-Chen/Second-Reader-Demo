<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { formatPrice } from '@/i18n/format'

/** 訂單摘要：金額、下單與清空 */
defineProps<{ subtotal: number; hasExpired: boolean; submitting: boolean; clearing: boolean }>()
const emit = defineEmits<{ checkout: []; clear: [] }>()
const { t } = useI18n()
</script>

<template>
  <aside class="card summary stack">
    <h3>{{ t('cart.summary') }}</h3>
    <p class="line">
      <span>{{ t('cart.subtotal') }}</span><strong>{{ formatPrice(subtotal) }}</strong>
    </p>
    <p class="line"><span>{{ t('cart.shipping') }}</span><span class="muted">{{ t('cart.shippingHint') }}</span></p>
    <hr />
    <p class="line total">
      <span>{{ t('cart.total') }}</span><strong>{{ formatPrice(subtotal) }}</strong>
    </p>
    <button
      class="btn btn-primary btn-block"
      type="button"
      :disabled="submitting || hasExpired"
      @click="emit('checkout')"
    >
      {{ t('cart.checkout') }}
    </button>
    <p v-if="hasExpired" class="error">{{ t('cart.hasExpired') }}</p>
    <button type="button" class="btn btn-danger btn-block" :disabled="clearing || submitting" @click="emit('clear')">
      {{ t('cart.clear') }}
    </button>
    <h3 class="tips-title">{{ t('cart.tipsTitle') }}</h3>
    <ul class="tips faint">
      <li>{{ t('cart.tip1') }}</li>
      <li>{{ t('cart.tip2') }}</li>
      <li>{{ t('cart.tip3') }}</li>
    </ul>
  </aside>
</template>

<style scoped>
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
  .summary {
    position: static;
  }
}
</style>
