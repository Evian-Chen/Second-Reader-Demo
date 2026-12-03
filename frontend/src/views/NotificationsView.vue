<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { secondReaderService } from '@/services/secondReaderService'
import type { NotificationDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { demoNotifications } from '@/data/demoMocks'
import { notificationLink } from '@/utils/notifications'
import NotificationItem from '@/components/NotificationItem.vue'

const { t } = useI18n()
const router = useRouter()
const notifications = ref<NotificationDto[]>([])
const unReadOnly = ref(false)
const loading = ref(false)
const error = ref('')

const fetchNotifications = async () => {
  if (isDemoMode) {
    notifications.value = unReadOnly.value ? demoNotifications.filter((n) => n.unRead) : [...demoNotifications]
    return
  }
  loading.value = true
  error.value = ''
  try {
    const { data } = await secondReaderService.getNotifications(unReadOnly.value)
    notifications.value = data
  } catch {
    error.value = t('notification.loadFailed')
  } finally {
    loading.value = false
  }
}

const readAll = async () => {
  if (isDemoMode) {
    unReadOnly.value = false
    await fetchNotifications()
    return
  }
  try {
    await secondReaderService.readAllNotifications()
    await fetchNotifications()
  } catch {
    error.value = t('notification.loadFailed')
  }
}

const openNotification = async (n: NotificationDto) => {
  if (!isDemoMode && n.unRead) {
    n.unRead = false
    try {
      await secondReaderService.markNotificationRead(n.id)
    } catch {
      n.unRead = true
    }
  }
  const link = notificationLink(n)
  if (link) void router.push(link)
}

onMounted(fetchNotifications)
</script>

<template>
  <section class="page">
    <h1>{{ t('notification.title') }}</h1>
    <div class="toolbar">
      <label><input v-model="unReadOnly" type="checkbox" @change="fetchNotifications" /> {{ t('notification.unread') }}</label>
      <button @click="readAll">{{ t('notification.readAll') }}</button>
    </div>
    <p v-if="error" class="error">{{ error }}</p>
    <p v-if="loading && !isDemoMode">{{ t('notification.loading') }}</p>
    <ul v-else class="list">
      <li v-for="n in notifications" :key="n.id" class="card" @click="openNotification(n)">
        <NotificationItem :notification="n" />
      </li>
      <li v-if="notifications.length === 0 && !error" class="muted">{{ t('notification.empty') }}</li>
    </ul>
  </section>
</template>

<style scoped>
.page { padding: 1rem; }
.toolbar { display: flex; gap: 0.5rem; margin-bottom: 1rem; align-items: center; }
.list { list-style: none; padding: 0; display: grid; gap: 0.75rem; }
.card { border: 1px solid #e5e7eb; border-radius: 8px; padding: 0.75rem; cursor: pointer; }
.muted { color: #9ca3af; }
.error { color: #b91c1c; }
</style>
