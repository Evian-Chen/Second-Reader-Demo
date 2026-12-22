<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { NotificationDto } from '@/api/types/secondReader'
import { notificationParams, notificationTypeKey } from '@/utils/notifications'
import { formatDateTime } from '@/i18n/format'

const props = defineProps<{ notification: NotificationDto }>()
const { t } = useI18n()

const text = computed(() => t(notificationTypeKey(props.notification), notificationParams(props.notification)))
const time = computed(() => formatDateTime(props.notification.createdAt))
</script>

<template>
  <div :class="['item', { unread: notification.unRead }]">
    <span v-if="notification.unRead" class="dot" aria-hidden="true"></span>
    <div class="body">
      <p class="content">{{ text }}</p>
      <p class="time">{{ time }}</p>
    </div>
  </div>
</template>

<style scoped>
.item { display: flex; gap: 8px; align-items: flex-start; }
.dot { width: 8px; height: 8px; border-radius: var(--radius-full); background: var(--info-text); margin-top: 6px; flex-shrink: 0; }
.body { min-width: 0; }
.content { color: var(--text-2); font-size: var(--fs-sm); word-break: break-word; }
.unread .content { font-weight: 600; color: var(--text); }
.time { color: var(--text-faint); font-size: var(--fs-xs); margin-top: var(--space-1); }
</style>
