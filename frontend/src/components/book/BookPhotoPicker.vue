<script setup lang="ts">
import { PhotoIcon, ScissorsIcon, XMarkIcon } from '@heroicons/vue/24/outline'
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { MAX_BOOK_PHOTOS, type useBookPhotos } from '@/composables/useBookPhotos'
import ImageCropModal from '@/components/modals/ImageCropModal.vue'
import { BOOK_PHOTO } from '@/utils/image'
import { notify } from '@/utils/toast'

/** 選擇、預覽、移除書況照片；狀態由表單以 `useBookPhotos()` 建立並負責儲存 */
const props = defineProps<{ editor: ReturnType<typeof useBookPhotos>; disabled?: boolean }>()
const { t } = useI18n()
const input = useTemplateRef<HTMLInputElement>('input')
const processing = ref(false)
const photos = props.editor.photos
const cropping = ref<number | null>(null)

function applyCrop(image: Blob) {
  if (cropping.value !== null) props.editor.replace(cropping.value, image)
  cropping.value = null
}

async function onChange(ev: Event) {
  const el = ev.target as HTMLInputElement
  const files = [...(el.files ?? [])]
  el.value = '' // 讓使用者可以重選同一張
  if (photos.value.length + files.length > MAX_BOOK_PHOTOS) notify.warning(t('books.photos.limit', { max: MAX_BOOK_PHOTOS }))
  processing.value = true
  try {
    await props.editor.add(files)
  } catch {
    notify.error(t('common.imageInvalid'))
  } finally {
    processing.value = false
  }
}
</script>

<template>
  <fieldset class="photos">
    <legend>{{ t('books.photos.title') }}</legend>
    <p class="faint">{{ t('books.photos.hint', { max: MAX_BOOK_PHOTOS }) }}</p>
    <ul>
      <li v-for="(p, i) in photos" :key="p.url">
        <img :src="p.url" :alt="t('books.photos.preview', { n: i + 1 })" />
        <button type="button" class="icon-btn remove" :disabled="disabled" :aria-label="t('books.photos.remove', { n: i + 1 })" @click="editor.remove(i)">
          <XMarkIcon class="icon-sm" />
        </button>
        <button v-if="p.source" type="button" class="btn btn-sm crop" :disabled="disabled" :aria-label="t('books.photos.crop', { n: i + 1 })" @click="cropping = i">
          <ScissorsIcon class="icon-sm" />{{ t('common.crop.action') }}
        </button>
      </li>
      <li v-if="photos.length < MAX_BOOK_PHOTOS">
        <button type="button" class="btn add" :disabled="disabled || processing" @click="input?.click()">
          <PhotoIcon class="icon" />{{ t('books.photos.add') }}
        </button>
      </li>
    </ul>
    <input ref="input" type="file" accept="image/*" multiple hidden data-testid="book-photos" @change="onChange" />
    <ImageCropModal
      v-if="cropping !== null && photos[cropping]?.source"
      :source="photos[cropping]!.source!"
      :aspect="3 / 4"
      :output="BOOK_PHOTO"
      @close="cropping = null"
      @done="applyCrop"
    />
  </fieldset>
</template>

<style scoped>
.photos {
  border: 0;
  padding: 0;
  font-size: var(--fs-sm);
}
legend {
  font-weight: 700;
}
ul {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 120px));
  gap: var(--space-2);
  margin: var(--space-2) 0 0;
  padding: 0;
  list-style: none;
}
li {
  position: relative;
  aspect-ratio: 3 / 4;
}
li img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
}
.remove {
  position: absolute;
  top: var(--space-1);
  right: var(--space-1);
  width: 28px;
  height: 28px;
  background: var(--surface);
}
.crop {
  position: absolute;
  bottom: var(--space-1);
  left: 50%;
  transform: translateX(-50%);
}
.add {
  flex-direction: column;
  width: 100%;
  height: 100%;
  padding: var(--space-1);
  border-style: dashed;
  white-space: normal;
}
</style>
