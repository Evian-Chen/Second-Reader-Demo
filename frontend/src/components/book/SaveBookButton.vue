<script setup lang="ts">
import { HeartIcon } from '@heroicons/vue/24/outline'
import { HeartIcon as HeartSolidIcon } from '@heroicons/vue/24/solid'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { changed } from '@/queries/changes'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { notify } from '@/utils/toast'

/** 收藏 / 取消收藏一本上架的書。`loading`：還不知道有沒有收藏，先停用避免判斷錯誤。 */
const props = defineProps<{ userBookId: string; saved: boolean; loading: boolean }>()
const { t } = useI18n()
const authStore = useAuthStore()
const saving = ref(false)

async function toggle() {
  if (demoBlocked()) return
  const save = !props.saved
  saving.value = true
  try {
    if (save) await secondReaderService.saveBook(props.userBookId)
    else await secondReaderService.unsaveBook(props.userBookId)
    await changed.savedBook(props.userBookId)
    notify.success(save ? t('books.detail.saved') : t('books.detail.unsaved'))
  } catch (err) {
    notify.error(errorMessage(err, 'books.detail.actionFailed'))
  } finally {
    saving.value = false
  }
}
</script>


<template>
  <button
    type="button"
    class="icon-btn"
    :disabled="!authStore.isLoggedIn || saving || loading"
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
