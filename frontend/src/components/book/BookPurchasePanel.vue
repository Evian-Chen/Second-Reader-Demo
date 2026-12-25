<script setup lang="ts">
import { LinkIcon } from '@heroicons/vue/24/outline'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { BookReservation } from '@/composables/useBookReservation'
import { useAuthStore } from '@/stores/auth'
import { notify } from '@/utils/toast'

/** 買家的操作：加入購物車、排隊、分享連結，以及排隊規則說明 */
const props = defineProps<{ reservation: BookReservation }>()
const { t } = useI18n()
const authStore = useAuthStore()

const cartHint = computed(() => {
  if (props.reservation.inQueue) return t('books.detail.cartBlockedInQueue')
  return props.reservation.waitingCount > 0 ? t('books.detail.cartBlockedByQueue') : ''
})

const queueHint = computed(() => {
  if (!authStore.isLoggedIn) return t('books.detail.loginRequired')
  if (props.reservation.inCart) return t('books.detail.alreadyInCart')
  return props.reservation.canUseQueue ? '' : t('books.detail.noReservation')
})

const queueLabel = computed(() => {
  if (props.reservation.inQueue) return t('books.detail.cancelQueue')
  const n = props.reservation.waitingCount
  return n ? t('books.detail.joinQueueWithCount', { n }) : t('books.detail.joinQueue')
})

async function share() {
  try {
    await navigator.clipboard.writeText(window.location.href)
    notify.success(t('books.detail.linkCopied'))
  } catch {
    notify.info(t('books.detail.copyFailed'))
  }
}
</script>

<template>
  <div class="row">
    <button
      type="button"
      class="btn btn-primary cta"
      :disabled="!reservation.canAddToCart || reservation.busy"
      :title="cartHint"
      @click="reservation.addToCart()"
    >
      {{ t('books.detail.addToCart') }}
    </button>
    <button
      type="button"
      class="btn btn-primary cta"
      :disabled="!reservation.canUseQueue || reservation.busy"
      :title="queueHint"
      @click="reservation.toggleQueue()"
    >
      {{ queueLabel }}
    </button>
    <button type="button" class="btn" :aria-label="t('books.detail.linkCopied')" @click="share"><LinkIcon class="icon-sm" /></button>
  </div>
  <div class="banner banner-warn" role="status">
    <i18n-t keypath="books.detail.queueRule" tag="span">
      <template #title><strong>{{ t('books.detail.queueRuleTitle') }}</strong></template>
    </i18n-t>
  </div>
</template>

<style scoped>
.cta {
  flex: 1 1 120px;
}
</style>
