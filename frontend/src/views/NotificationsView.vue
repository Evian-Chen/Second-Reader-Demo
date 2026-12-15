<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { secondReaderService } from '@/services/secondReaderService'
import type { NotificationDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { demoNotifications } from '@/data/demoMocks'
import { notificationLink } from '@/utils/notifications'
import { useInfiniteList } from '@/composables/useInfiniteList'
import NotificationItem from '@/components/NotificationItem.vue'

const { t } = useI18n()
const router = useRouter()
const unReadOnly = ref(false)
const list = useInfiniteList<NotificationDto>(
  async (page, size) => (await secondReaderService.getNotifications(unReadOnly.value, page, size)).data
)
const { sentinel, loading, loadingMore, error, hasMore, failedMore } = list

const notifications = computed(() =>
  isDemoMode
    ? unReadOnly.value ? demoNotifications.filter((n) => n.unRead) : demoNotifications
    : list.items.value
)

const refresh = () => (isDemoMode ? Promise.resolve() : list.reset())

const readAll = async () => {
  if (isDemoMode) {
    unReadOnly.value = false
    return
  }
  try {
    await secondReaderService.readAllNotifications()
    await list.reset()
  } catch {
    error.value = true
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

onMounted(refresh)
</script>

<template>
  <section class="page">
    <h1>{{ t('notification.title') }}</h1>
    <div class="toolbar">
      <label><input v-model="unReadOnly" type="checkbox" @change="refresh" /> {{ t('notification.unread') }}</label>
      <button @click="readAll">{{ t('notification.readAll') }}</button>
    </div>
    <p v-if="error" class="error">{{ t('notification.loadFailed') }}</p>
    <p v-if="loading && !isDemoMode">{{ t('notification.loading') }}</p>
    <ul v-else class="list">
      <li v-for="n in notifications" :key="n.id" class="card" @click="openNotification(n)">
        <NotificationItem :notification="n" />
      </li>
      <li v-if="notifications.length === 0 && !error" class="muted">{{ t('notification.empty') }}</li>
    </ul>
    <template v-if="!isDemoMode && !loading && !error">
      <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
      <p v-if="loadingMore" class="muted more">{{ t('notification.loadingMore') }}</p>
      <button v-else-if="failedMore" class="more" @click="list.retry()">{{ t('notification.retry') }}</button>
      <p v-else-if="!hasMore && notifications.length > 0" class="muted more">{{ t('notification.end') }}</p>
    </template>
  </section>
</template>

<style scoped>
.page { padding: 1rem; }
.toolbar { display: flex; gap: 0.5rem; margin-bottom: 1rem; align-items: center; }
.list { list-style: none; padding: 0; display: grid; gap: 0.75rem; }
.card { border: 1px solid var(--border); border-radius: 8px; padding: 0.75rem; cursor: pointer; }
.muted { color: var(--text-faint); }
.sentinel { height: 1px; }
.more { display: block; margin: 0.75rem auto 0; text-align: center; }
.error { color: var(--danger); }
</style>
