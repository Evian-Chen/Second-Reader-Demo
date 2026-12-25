<script setup lang="ts">
import { useI18n } from 'vue-i18n'

/** 載入中。延遲一下才出現，很快就載入完時畫面不會閃一下。 */
withDefaults(defineProps<{ variant?: 'text' | 'cards' | 'list'; text?: string }>(), { variant: 'text', text: '' })
const { t } = useI18n()
</script>

<template>
  <p v-if="variant === 'text'" class="state delayed" role="status">{{ text || t('common.state.loading') }}</p>
  <div v-else class="delayed" role="status" :aria-label="text || t('common.state.loading')">
    <div :class="variant === 'cards' ? 'book-grid' : 'list'" aria-hidden="true">
      <div v-for="n in variant === 'cards' ? 8 : 3" :key="n" :class="['block', variant]" />
    </div>
  </div>
</template>

<style scoped>
.delayed {
  animation: appear 0.15s 0.15s both;
}
.block {
  border-radius: var(--radius);
  background: var(--surface-3);
  animation: pulse 1.4s ease-in-out infinite alternate;
}
.block.cards {
  aspect-ratio: 3 / 4;
}
.block.list {
  height: 150px;
}
@keyframes appear {
  from {
    opacity: 0;
  }
}
@keyframes pulse {
  to {
    opacity: 0.5;
  }
}
@media (prefers-reduced-motion: reduce) {
  .block {
    animation: none;
  }
}
</style>
