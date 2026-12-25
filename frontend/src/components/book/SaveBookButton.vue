<script setup lang="ts">
import { HeartIcon } from '@heroicons/vue/24/outline'
import { HeartIcon as HeartSolidIcon } from '@heroicons/vue/24/solid'
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { notify } from '@/utils/toast'

/** 收藏 / 取消收藏一本上架的書 */
const props = defineProps<{ userBookId: string }>()
const { t } = useI18n()
const authStore = useAuthStore()
const saved = ref(false)
/** 狀態載入完成前也停用，避免把已收藏的書當成未收藏 */
const busy = ref(true)

watch(
  () => props.userBookId,
  async (id) => {
    saved.value = false
    busy.value = true
    try {
      if (isDemoMode || !(await authStore.ready())) return
      const { data } = await secondReaderService.getSavedBooks()
      if (id === props.userBookId) saved.value = data.some((s) => s.book.userBookId === id)
    } catch {
      // 拿不到收藏狀態時顯示為未收藏
    } finally {
      if (id === props.userBookId) busy.value = false
    }
  },
  { immediate: true }
)

async function toggle() {
  if (demoBlocked()) return
  busy.value = true
  try {
    if (saved.value) await secondReaderService.unsaveBook(props.userBookId)
    else await secondReaderService.saveBook(props.userBookId)
    saved.value = !saved.value
    notify.success(saved.value ? t('books.detail.saved') : t('books.detail.unsaved'))
  } catch (err) {
    notify.error(errorMessage(err, 'books.detail.actionFailed'))
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <button
    type="button"
    class="icon-btn"
    :disabled="!authStore.isLoggedIn || busy"
    :aria-pressed="saved"
    :title="!authStore.isLoggedIn ? t('books.detail.saveLoginRequired') : saved ? t('books.detail.unsave') : t('books.detail.save')"
    @click="toggle"
  >
    <HeartSolidIcon v-if="saved" class="icon saved" />
    <HeartIcon v-else class="icon" />
  </button>
</template>

<style scoped>
.saved {
  color: var(--danger);
}
</style>
