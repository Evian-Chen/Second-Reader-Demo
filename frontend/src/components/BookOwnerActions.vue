<script setup lang="ts">
import { EyeSlashIcon, PencilSquareIcon, TrashIcon } from '@heroicons/vue/24/outline'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BookEditModal from '@/components/modals/BookEditModal.vue'
import { secondReaderService } from '@/services/secondReaderService'
import { changed, removeBook } from '@/queries/changes'
import { demoBlocked } from '@/utils/demo'
import { errorMessage } from '@/i18n/errors'
import { notify } from '@/utils/toast'

/** 賣家對自己上架的書：編輯、下架、刪除。只有草稿 / 上架中 / 已下架可以改。 */
const props = defineProps<{ userBookId: string; status: string; title: string; compact?: boolean }>()
const emit = defineEmits<{ removed: [] }>()
const { t } = useI18n()

const editing = ref(false)
const busy = ref(false)
const editable = computed(() => ['Drafted', 'Listed', 'Delisted'].includes(props.status))

async function remove(hard: boolean) {
  const key = hard ? 'books.owner.removeConfirm' : 'books.owner.delistConfirm'
  if (!window.confirm(t(key, { title: props.title }))) return
  if (demoBlocked()) return
  busy.value = true
  try {
    await secondReaderService.deleteBook(props.userBookId, hard)
    notify.success(t(hard ? 'books.owner.removed' : 'books.owner.delisted'))
    if (hard) {
      removeBook(props.userBookId)
      emit('removed')
    }
    void changed.book()
  } catch (err) {
    notify.error(errorMessage(err, 'books.owner.failed'))
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div v-if="editable" class="row">
    <button type="button" class="btn btn-sm" :disabled="busy" :aria-label="t('books.owner.edit')" :title="t('books.owner.edit')" @click="editing = true">
      <PencilSquareIcon class="icon-sm" /><span v-if="!compact">{{ t('books.owner.edit') }}</span>
    </button>
    <button v-if="status !== 'Delisted'" type="button" class="btn btn-sm" :disabled="busy" @click="remove(false)" :aria-label="t('books.owner.delist')" :title="t('books.owner.delist')">
      <EyeSlashIcon class="icon-sm" /><span v-if="!compact">{{ t('books.owner.delist') }}</span>
    </button>
    <button type="button" class="btn btn-sm btn-danger" :disabled="busy" @click="remove(true)" :aria-label="t('books.owner.remove')" :title="t('books.owner.remove')">
      <TrashIcon class="icon-sm" /><span v-if="!compact">{{ t('books.owner.remove') }}</span>
    </button>
    <BookEditModal :open="editing" :user-book-id="userBookId" @close="editing = false" @saved="changed.book()" />
  </div>
  <p v-else class="faint">{{ t('books.owner.locked') }}</p>
</template>
