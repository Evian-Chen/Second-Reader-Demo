<script setup lang="ts">
import { HeartIcon } from '@heroicons/vue/24/outline'
import { HeartIcon as HeartSolidIcon } from '@heroicons/vue/24/solid'
import { useQuery } from '@tanstack/vue-query'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { changed } from '@/queries/changes'
import { mySavedBooks } from '@/queries/options'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { notify } from '@/utils/toast'

/** 收藏 / 取消收藏一本上架的書 */
const props = defineProps<{ userBookId: string }>()
const { t } = useI18n()
const authStore = useAuthStore()
const { data: savedBooks, isLoading } = useQuery(computed(() => mySavedBooks(authStore.isLoggedIn)))
const saved = computed(() => !!savedBooks.value?.some((s) => s.book.userBookId === props.userBookId))
const saving = ref(false)
/** 狀態載入完成前也停用，避免把已收藏的書當成未收藏 */
const busy = computed(() => saving.value || isLoading.value)

async function toggle() {
  if (demoBlocked()) return
  const save = !saved.value
  saving.value = true
  try {
    if (save) await secondReaderService.saveBook(props.userBookId)
    else await secondReaderService.unsaveBook(props.userBookId)
    await changed.savedBooks()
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
