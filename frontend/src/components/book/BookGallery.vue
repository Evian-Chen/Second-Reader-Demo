<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { imageUrl } from '@/utils/image'

/** 書籍頁的書況照片：大圖加縮圖，點大圖可在新分頁看原尺寸；沒有照片時顯示書名佔位 */
const props = defineProps<{ title: string; photoIds: string[] }>()
const { t } = useI18n()

const selected = ref<string>()
const current = computed(() => (selected.value && props.photoIds.includes(selected.value) ? selected.value : props.photoIds[0]))
const number = computed(() => props.photoIds.indexOf(current.value ?? '') + 1)
watch(
  () => props.title,
  () => (selected.value = undefined)
)
</script>

<template>
  <div class="gallery">
    <a v-if="current" class="cover" :href="imageUrl(current)" target="_blank" rel="noopener">
      <img :src="imageUrl(current)" :alt="t('books.photos.alt', { title, n: number })" />
    </a>
    <div v-else class="cover empty" aria-hidden="true">{{ title.slice(0, 20) }}</div>
    <div v-if="photoIds.length > 1" class="thumbs">
      <button
        v-for="(id, i) in photoIds"
        :key="id"
        type="button"
        :class="{ active: id === current }"
        :aria-label="t('books.photos.view', { n: i + 1 })"
        :aria-pressed="id === current"
        @click="selected = id"
      >
        <img :src="imageUrl(id)" alt="" />
      </button>
    </div>
  </div>
</template>

<style scoped>
.cover {
  display: grid;
  place-items: center;
  aspect-ratio: 3 / 4;
  overflow: hidden;
  border: 1px solid var(--border);
  border-radius: var(--radius);
  background: var(--surface-2);
}
.cover img {
  width: 100%;
  height: 100%;
  min-height: 0;
  object-fit: contain; /* 書況要看得完整，不裁切 */
}
.empty {
  padding: var(--space-4);
  font-weight: 700;
  text-align: center;
}
.thumbs {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: var(--space-2);
  margin-top: var(--space-2);
}
.thumbs button {
  aspect-ratio: 1;
  padding: 0;
  overflow: hidden;
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  background: var(--surface-2);
  cursor: pointer;
}
.thumbs button.active {
  border-color: var(--accent);
  box-shadow: 0 0 0 1px var(--accent);
}
.thumbs img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: cover;
}
@media (max-width: 768px) {
  .gallery {
    width: min(240px, 100%);
    margin: 0 auto;
  }
}
</style>
