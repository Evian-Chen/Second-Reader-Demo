<script setup lang="ts">
import { ref, watch } from 'vue'
import { imageUrl } from '@/utils/image'

/** 使用者頭像：有上傳就顯示圖片，沒有（或載入失敗）顯示名稱第一個字。可點擊時用 `as="button"`。 */
const props = withDefaults(
  defineProps<{ name: string; imageId?: string | null; as?: 'span' | 'button'; size?: 'sm' | 'lg' }>(),
  { imageId: null, as: 'span', size: undefined }
)
const failed = ref(false)
watch(
  () => props.imageId,
  () => (failed.value = false)
)
</script>

<template>
  <component :is="as" :type="as === 'button' ? 'button' : undefined" :class="['avatar', size && `avatar-${size}`]">
    <img v-if="imageId && !failed" :src="imageUrl(imageId)" alt="" loading="lazy" @error="failed = true" />
    <template v-else>{{ (name || '?').slice(0, 1) }}</template>
  </component>
</template>
