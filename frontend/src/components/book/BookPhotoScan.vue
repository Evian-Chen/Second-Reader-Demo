<script setup lang="ts">
import { CameraIcon } from '@heroicons/vue/24/outline'
import { onBeforeUnmount, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import type { GoogleBookResultDto } from '@/api/types/secondReader'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { demoBlocked } from '@/utils/demo'
import { notify } from '@/utils/toast'

/** 選一張照片辨識 ISBN，查到的書目以 `result` 事件交給表單 */
defineProps<{ disabled: boolean }>()
const busy = defineModel<boolean>('busy', { required: true })
const emit = defineEmits<{ result: [book: GoogleBookResultDto] }>()

const { t } = useI18n()
const fileInput = useTemplateRef<HTMLInputElement>('fileInput')
const previewUrl = ref<string | null>(null)
const fileName = ref('')

function clearPreview() {
  if (previewUrl.value) URL.revokeObjectURL(previewUrl.value)
  previewUrl.value = null
}
onBeforeUnmount(clearPreview)

const onFileChange = async (ev: Event) => {
  const input = ev.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  if (!file.type.startsWith('image/')) {
    notify.warning(t('books.upload.pickImage'))
    return
  }
  if (demoBlocked()) return
  fileName.value = file.name
  clearPreview()
  previewUrl.value = URL.createObjectURL(file)
  busy.value = true
  try {
    const { data } = await secondReaderService.prefillBookFromIsbnImage(file)
    emit('result', data)
    notify.success(t('books.upload.prefilled'))
  } catch (err) {
    notify.error(errorMessage(err, 'books.upload.prefillFailed'))
  } finally {
    busy.value = false
    input.value = '' // 讓使用者可以重選同一張照片
  }
}
</script>

<template>
  <div class="scan stack">
    <h3>{{ t('books.upload.scanTitle') }}</h3>
    <i18n-t keypath="books.upload.scanDesc" tag="p" class="muted">
      <template #isbn
        ><strong>{{ t('books.upload.scanDescIsbn') }}</strong></template
      >
    </i18n-t>
    <input
      ref="fileInput"
      type="file"
      class="sr-only"
      accept="image/*"
      capture="environment"
      :disabled="busy || disabled"
      @change="onFileChange"
    />
    <div class="row">
      <button
        type="button"
        class="btn btn-primary"
        :disabled="busy || disabled"
        @click="fileInput?.click()"
      >
        <span v-if="busy" class="spin" aria-hidden="true" />
        <CameraIcon v-else class="icon-sm" />
        {{ busy ? t('books.upload.recognizing') : t('books.upload.pickPhoto') }}
      </button>
      <span v-if="fileName" class="faint">{{ fileName }}</span>
    </div>
    <div v-if="previewUrl" class="thumb">
      <img :src="previewUrl" :alt="t('books.upload.previewAlt')" />
    </div>
  </div>
</template>

<style scoped>
.scan {
  padding: var(--space-4);
  border: 1px dashed var(--border-strong);
  border-radius: var(--radius);
  background: var(--surface-2);
}
.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0, 0, 0, 0);
  white-space: nowrap;
}
.thumb {
  max-width: 200px;
  overflow: hidden;
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
}
.thumb img {
  display: block;
  width: 100%;
}
.spin {
  width: var(--icon-sm);
  height: var(--icon-sm);
  border: 2px solid var(--surface-3);
  border-top-color: var(--text);
  border-radius: var(--radius-full);
  animation: sp 0.7s linear infinite;
}
@keyframes sp {
  to {
    transform: rotate(360deg);
  }
}
</style>
