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
.dot { width: 8px; height: 8px; border-radius: 999px; background: #2563eb; margin-top: 6px; flex-shrink: 0; }
.body { min-width: 0; }
.content { color: #374151; word-break: break-word; }
.unread .content { font-weight: 600; color: #111827; }
.time { color: #9ca3af; font-size: 12px; margin-top: 4px; }
</style>
