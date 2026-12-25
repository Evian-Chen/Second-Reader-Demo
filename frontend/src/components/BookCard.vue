<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import { prefetchBook } from '@/queries/prefetch'
import { imageUrl } from '@/utils/image'
import { encodeRouteGuid } from '@/utils/routeObfuscation'

/** 書籍卡片：市集、收藏、我的書、賣場、個人頁、相關推薦共用。點擊進入書籍頁。 */
const props = defineProps<{
  bookId: string
  title: string
  author?: string
  price: string
  /** 第一張書況照片；沒有就顯示佔位封面 */
  coverImageId?: string | null
  /** 佔位封面的色相（0–359） */
  hue: number
  /** 價格下方的次要資訊，例如狀態或賣家 */
  meta?: string
  tag?: string
}>()

const prefetch = computed(() => prefetchBook(props.bookId))
</script>

<template>
  <RouterLink
    class="book-card link"
    :to="{ name: 'book-detail', params: { userBookId: encodeRouteGuid(bookId) } }"
    v-bind="prefetch"
  >
    <div class="cover" :style="{ '--hue': hue }">
      <img v-if="coverImageId" :src="imageUrl(coverImageId)" alt="" loading="lazy" />
      <span v-else class="clamp-3">{{ title }}</span>
      <span v-if="tag" class="chip tag">{{ tag }}</span>
    </div>
    <div class="info">
      <h3 class="name">{{ title }}</h3>
      <p v-if="author" class="muted one">{{ author }}</p>
      <p class="price">{{ price }}</p>
      <p v-if="meta" class="faint one">{{ meta }}</p>
    </div>
  </RouterLink>
</template>

<style scoped>
.book-card {
  display: flex;
  flex-direction: column;
  height: 100%;
  min-width: 0;
  overflow: hidden;
  border: 1px solid var(--border);
  border-radius: var(--radius);
  background: var(--surface);
  color: inherit;
}
.book-card.link:hover {
  border-color: var(--border-strong);
  box-shadow: 0 4px 12px var(--shadow-soft);
}
.cover {
  position: relative;
  display: grid;
  place-items: center;
  aspect-ratio: 3 / 4;
  padding: var(--space-3);
  background: hsl(var(--hue) 50% 90%);
  color: #1f2937; /* 封面底色固定為淺色系，文字固定深色 */
  font-size: var(--fs-sm);
  font-weight: 700;
  text-align: center;
}
:root[data-theme='dark'] .cover {
  background: hsl(var(--hue) 22% 26%);
  color: var(--text);
}
.cover img {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  object-fit: cover;
}
.tag {
  position: absolute;
  top: var(--space-2);
  right: var(--space-2);
  background: var(--surface);
}
.info {
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: var(--space-3);
}
.name {
  font-size: var(--fs-sm);
  overflow: hidden;
  white-space: nowrap;
  text-overflow: ellipsis;
}
.one {
  overflow: hidden;
  white-space: nowrap;
  text-overflow: ellipsis;
}
</style>
