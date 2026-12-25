<script setup lang="ts">
import { BellIcon } from '@heroicons/vue/24/outline'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { NotificationDto } from '@/api/types/secondReader'
import LoadingState from '@/components/LoadingState.vue'
import NotificationItem from '@/components/NotificationItem.vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { isDemoMode } from '@/config/demoMode'
import { changed } from '@/queries/changes'
import { myNotifications } from '@/queries/options'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { notificationLink } from '@/utils/notifications'

const { t } = useI18n()
const router = useRouter()
const authStore = useAuthStore()
const unReadOnly = ref(false)
const list = useInfiniteList(() => myNotifications(authStore.isLoggedIn, unReadOnly.value))
const { items, sentinel, loading, loadingMore, hasMore, failedMore } = list

/** 這次點開過的：先顯示為已讀，不等伺服器 */
const opened = ref(new Set<string>())
const notifications = computed(() =>
  items.value.map((n) => (n.unRead && opened.value.has(n.id) ? { ...n, unRead: false } : n))
)

const readAllFailed = ref(false)
const failed = computed(() => readAllFailed.value || (!!list.error.value && !items.value.length))

const readAll = async () => {
  if (isDemoMode) return
  readAllFailed.value = false
  try {
    await secondReaderService.readAllNotifications()
    await changed.notifications()
  } catch {
    readAllFailed.value = true
  }
}

const openNotification = (n: NotificationDto) => {
  if (n.unRead) {
    opened.value.add(n.id)
    secondReaderService.markNotificationRead(n.id).then(
      () => changed.notifications(),
      () => opened.value.delete(n.id)
    )
  }
  const link = notificationLink(n)
  if (link) void router.push(link)
}
</script>


<template>
  <section class="page">
    <header class="page-head">
      <h1>{{ t('notification.title') }}</h1>
      <div class="row">
        <label class="row muted"><input v-model="unReadOnly" type="checkbox" /> {{ t('notification.unread') }}</label>
        <button type="button" class="btn btn-sm" @click="readAll">{{ t('notification.readAll') }}</button>
      </div>
    </header>
    <p v-if="failed" class="error">{{ t('notification.loadFailed') }}</p>
    <LoadingState v-if="loading" :text="t('notification.loading')" />
    <ul v-else class="list">
      <li v-for="n in notifications" :key="n.id" class="card card-link" @click="openNotification(n)">
        <NotificationItem :notification="n" />
      </li>
      <li v-if="notifications.length === 0 && !failed" class="state"><BellIcon class="icon" />{{ t('notification.empty') }}</li>
    </ul>
    <template v-if="!loading && !failed">
      <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
      <p v-if="loadingMore" class="state">{{ t('notification.loadingMore') }}</p>
      <button v-else-if="failedMore" type="button" class="btn btn-sm" @click="list.loadMore()">{{ t('notification.retry') }}</button>
      <p v-else-if="!hasMore && notifications.length > 0" class="state">{{ t('notification.end') }}</p>
    </template>
  </section>
</template>
