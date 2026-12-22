<script setup lang="ts">
import { BookOpenIcon, BookmarkIcon, ChatBubbleLeftIcon, HandThumbUpIcon, StarIcon } from '@heroicons/vue/24/outline'
import {
  BookmarkIcon as BookmarkSolidIcon,
  HandThumbUpIcon as HandThumbUpSolidIcon,
} from '@heroicons/vue/24/solid'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { usePostActions } from '@/composables/usePostActions'
import { isDemoMode } from '@/config/demoMode'
import { demoPublicProfiles } from '@/data/demoMocks'
import { formatTimeAgo } from '@/utils/timeFormat'
import { encodeRouteGuid } from '@/utils/routeObfuscation'

/** 貼文卡片：貼文列表、搜尋、個人頁、收藏共用 */
const props = defineProps<{ post: ReadingPostDto }>()
const emit = defineEmits<{ update: [post: ReadingPostDto] }>()

const { t } = useI18n()
const router = useRouter()
const { toggleLike, toggleSave } = usePostActions()

const authorName = () =>
  (isDemoMode && demoPublicProfiles[props.post.accountId]?.displayName) || props.post.accountId

const open = () =>
  void router.push({ name: 'post-detail', params: { postId: encodeRouteGuid(props.post.id) } })
const openProfile = () =>
  void router.push({ name: 'user-profile', params: { accountId: props.post.accountId } })

async function apply(action: typeof toggleLike) {
  const next = await action(props.post)
  if (next) emit('update', next)
}
</script>

<template>
  <li class="card card-link stack" @click="open">
    <div class="row">
      <button
        type="button"
        class="avatar"
        :aria-label="t('posts.card.viewProfile', { name: post.accountId })"
        @click.stop="openProfile"
      >
        {{ post.accountId.slice(0, 1).toUpperCase() }}
      </button>
      <div class="grow">
        <p class="name">{{ authorName() }}</p>
        <p class="faint">@{{ post.accountId }} · {{ formatTimeAgo(post.updatedAt) }}</p>
      </div>
    </div>
    <h2>{{ post.title }}</h2>
    <p class="pre clamp-3">{{ post.content }}</p>
    <p v-if="post.book" class="row faint"><BookOpenIcon class="icon-sm" />{{ post.book.title }}</p>
    <div class="row" @click.stop>
      <span class="chip"><StarIcon class="icon-sm" />{{ t('posts.card.rating', { rating: post.rating }) }}</span>
      <span class="grow"></span>
      <button
        type="button"
        class="btn btn-sm"
        :aria-pressed="!!post.likedByMe"
        :aria-label="post.likedByMe ? t('posts.card.unlikeTitle') : t('posts.card.likeTitle')"
        :title="post.likedByMe ? t('posts.card.unlikeTitle') : t('posts.card.likeTitle')"
        @click="apply(toggleLike)"
      >
        <HandThumbUpSolidIcon v-if="post.likedByMe" class="icon-sm on" />
        <HandThumbUpIcon v-else class="icon-sm" />{{ post.likes }}
      </button>
      <button type="button" class="btn btn-sm" :aria-label="t('posts.card.viewPost')" :title="t('posts.card.viewPost')" @click="open">
        <ChatBubbleLeftIcon class="icon-sm" />{{ post.commentCount }}
      </button>
      <button
        type="button"
        class="btn btn-sm"
        :aria-pressed="!!post.savedByMe"
        :aria-label="post.savedByMe ? t('posts.card.unsave') : t('posts.card.save')"
        :title="post.savedByMe ? t('posts.card.unsave') : t('posts.card.save')"
        @click="apply(toggleSave)"
      >
        <BookmarkSolidIcon v-if="post.savedByMe" class="icon-sm on" />
        <BookmarkIcon v-else class="icon-sm" />
      </button>
    </div>
  </li>
</template>

<style scoped>
.name {
  font-weight: 700;
  font-size: var(--fs-sm);
}
.on {
  color: var(--accent);
}
</style>
