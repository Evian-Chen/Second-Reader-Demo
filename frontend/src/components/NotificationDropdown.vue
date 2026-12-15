<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { secondReaderService } from '@/services/secondReaderService'
import type { NotificationDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { demoNotifications } from '@/data/demoMocks'
import { notificationLink } from '@/utils/notifications'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { useUiStore } from '@/stores/ui'
import NotificationItem from '@/components/NotificationItem.vue'

const props = defineProps<{ open: boolean }>()

const { t } = useI18n()
const router = useRouter()
const uiStore = useUiStore()

const unReadOnly = ref(false)
const list = useInfiniteList<NotificationDto>(
  async (page, size) => (await secondReaderService.getNotifications(unReadOnly.value, page, size)).data
)
const { sentinel, loading, loadingMore, error, hasMore, failedMore } = list

const displayList = computed(() => {
  if (isDemoMode) {
    return unReadOnly.value ? demoNotifications.filter((n) => n.unRead) : demoNotifications
  }
  return list.items.value
})

const readAll = async () => {
  if (isDemoMode) {
    return
  }
  await secondReaderService.readAllNotifications()
  await list.reset()
}

/** 點通知：標記已讀（本地先更新）後導向對應頁面 */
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
  if (link) {
    uiStore.setNotificationDropdown(false)
    void router.push(link)
  }
}

const setUnReadTab = (value: boolean) => {
  unReadOnly.value = value
  if (!isDemoMode) {
    void list.reset()
  }
}

watch(
  () => props.open,
  (open) => {
    if (open && !isDemoMode) {
      void list.reset()
    }
  }
)
</script>

<template>
  <div v-if="open" class="panel">
    <div class="head">
      <h4>{{ t('notification.title') }}</h4>
      <button type="button" @click="readAll" :disabled="isDemoMode">{{ t('notification.readAll') }}</button>
    </div>
    <div class="tabs">
      <button type="button" :class="{ active: !unReadOnly }" @click="setUnReadTab(false)">{{ t('notification.all') }}</button>
      <button type="button" :class="{ active: unReadOnly }" @click="setUnReadTab(true)">{{ t('notification.unread') }}</button>
    </div>
    <p v-if="loading && !isDemoMode" class="loading">{{ t('notification.loading') }}</p>
    <p v-else-if="error" class="loading">{{ t('notification.loadFailed') }}</p>
    <ul v-else>
      <li v-for="n in displayList" :key="n.id" class="clickable" @click="openNotification(n)">
        <NotificationItem :notification="n" />
      </li>
      <li v-if="displayList.length === 0" class="loading">{{ t('notification.empty') }}</li>
      <template v-if="!isDemoMode">
        <li ref="sentinel" class="sentinel" aria-hidden="true"></li>
        <li v-if="loadingMore" class="loading">{{ t('notification.loadingMore') }}</li>
        <li v-else-if="failedMore" class="loading clickable" @click="list.retry()">{{ t('notification.retry') }}</li>
        <li v-else-if="!hasMore && displayList.length > 0" class="loading end">{{ t('notification.end') }}</li>
      </template>
    </ul>
  </div>
</template>

<style scoped>
.panel { position: fixed; right: 12px; top: 58px; left: auto; width: min(360px, calc(100vw - 24px)); max-height: min(70vh, 480px); display: flex; flex-direction: column; background: var(--surface); border: 1px solid var(--border); border-radius: 12px; box-shadow: 0 10px 28px rgba(0,0,0,.12); z-index: 1205; overflow: hidden; }
@media (min-width: 769px) {
  .panel { position: fixed; left: calc(var(--rail-w) + 8px); right: auto; top: 12px; width: 340px; max-height: min(80vh, 560px); }
}
.head { display: flex; justify-content: space-between; align-items: center; padding: 12px; border-bottom: 1px solid var(--border); }
.head h4 { font-weight: 700; }
.head button { border: 0; background: transparent; color: var(--text-2); cursor: pointer; }
.head button:disabled { opacity: 0.4; cursor: not-allowed; }
.tabs { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; padding: 10px 12px; border-bottom: 1px solid var(--border); }
.tabs button { border: 1px solid var(--border-strong); background: var(--surface); border-radius: 999px; padding: 6px; cursor: pointer; }
.tabs .active { background: var(--accent); color: var(--on-accent); border-color: var(--accent); }
ul { list-style: none; margin: 0; padding: 0; flex: 1; min-height: 0; max-height: 100%; overflow: auto; }
li { padding: 10px 12px; border-bottom: 1px solid var(--border-soft); }
.title { font-weight: 700; }
.content { color: var(--text-2); }
.time { color: var(--text-faint); font-size: 12px; margin-top: 4px; }
.loading { padding: 10px 12px; color: var(--text-2); }
.sentinel { height: 1px; padding: 0; border: 0; }
.end { text-align: center; color: var(--text-faint); }
.clickable { cursor: pointer; }
.clickable:hover { background: var(--surface-2); }
</style>
