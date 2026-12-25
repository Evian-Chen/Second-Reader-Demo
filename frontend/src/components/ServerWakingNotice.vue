<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { useServerStatusStore } from '@/stores/serverStatus'

/** 免費主機閒置會休眠；請求等太久時告訴使用者原因，而不是只有轉圈 */
const { t } = useI18n()
const server = useServerStatusStore()
</script>

<template>
  <p v-if="server.isWaking" class="waking" role="status">{{ t('common.state.waking') }}</p>
</template>

<style scoped>
.waking {
  position: fixed;
  bottom: var(--space-4);
  left: 50%;
  z-index: 1300;
  max-width: calc(100vw - 2 * var(--space-4));
  padding: var(--space-2) var(--space-4);
  transform: translateX(-50%);
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  background: var(--surface);
  color: var(--text);
  font-size: var(--fs-sm);
  text-align: center;
}
</style>
