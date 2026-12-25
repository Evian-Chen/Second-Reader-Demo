<script setup lang="ts">
import { BookOpenIcon, BookmarkIcon, ChatBubbleLeftIcon, HandThumbUpIcon } from '@heroicons/vue/24/outline'
import { BookmarkIcon as BookmarkSolidIcon, HandThumbUpIcon as HandThumbUpSolidIcon } from '@heroicons/vue/24/solid'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { PublicUserDto, ReadingPostDto } from '@/api/types/secondReader'
import { usePostActions } from '@/composables/usePostActions'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { encodeRouteGuid } from '@/utils/routeObfuscation'
import { formatTimeAgo } from '@/utils/timeFormat'
import { notify } from '@/utils/toast'

/** 貼文詳情的主體：作者、內文、關聯書籍、按讚 / 收藏，以及作者本人的編輯 / 刪除 */
const props = defineProps<{ post: ReadingPostDto }>()
const emit = defineEmits<{ update: [post: ReadingPostDto] }>()

const { t } = useI18n()
const router = useRouter()
const authStore = useAuthStore()

const author = ref<PublicUserDto | null>(null)
const isFollowing = ref(false)
const followBusy = ref(false)

const isSelf = computed(() => props.post.accountId === authStore.userProfile?.accountId)
const displayName = computed(() => author.value?.userProfile?.displayName || props.post.accountId)

// 作者資料在背景補上，不擋內文
watch(
  () => props.post.accountId,
  async (accountId) => {
    author.value = null
    isFollowing.value = false
    if (isDemoMode) return
    try {
      const { data } = await secondReaderService.getUserByAccountId(accountId)
      if (props.post.accountId !== accountId) return
      author.value = data
      isFollowing.value = !!data.isFollowing
    } catch {
      // 拿不到作者資料時顯示帳號即可
    }
  },
  { immediate: true }
)

const { toggleLike, toggleSave } = usePostActions()
const apply = async (action: typeof toggleLike) => {
  const next = await action(props.post)
  if (next) emit('update', next)
}

const toggleFollow = async () => {
  if (demoBlocked()) return
  followBusy.value = true
  try {
    if (isFollowing.value) await secondReaderService.unfollowUser(props.post.accountId)
    else await secondReaderService.followUser(props.post.accountId)
    isFollowing.value = !isFollowing.value
  } catch (err) {
    notify.error(errorMessage(err, 'posts.actionFailed'))
  } finally {
    followBusy.value = false
  }
}

const edit = () => void router.push({ name: 'post-edit', params: { postId: encodeRouteGuid(props.post.id) } })

const remove = async () => {
  if (!window.confirm(t('posts.detail.deletePostConfirm'))) return
  try {
    await secondReaderService.deletePost(props.post.id)
    notify.success(t('posts.detail.postDeleted'))
    void router.push({ name: 'posts' })
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.deleteFailed'))
  }
}

const goProfile = () => void router.push({ name: 'user-profile', params: { accountId: props.post.accountId } })
/** 有人在賣才能前往；前往市集以書名篩選 */
const goLinkedBook = () => void router.push({ name: 'books', query: { keyword: props.post.book!.title } })
</script>

<template>
  <article class="card stack">
    <div class="page-head">
      <div class="row">
        <button type="button" class="avatar" :aria-label="t('posts.card.viewProfile', { name: post.accountId })" @click="goProfile">
          {{ post.accountId.slice(0, 1).toUpperCase() }}
        </button>
        <div>
          <p class="strong">{{ displayName }}</p>
          <p class="faint">@{{ post.accountId }} · {{ formatTimeAgo(post.updatedAt) }}</p>
        </div>
      </div>
      <div v-if="authStore.isLoggedIn" class="row">
        <template v-if="isSelf && !isDemoMode">
          <button type="button" class="btn btn-sm" @click="edit">{{ t('posts.detail.edit') }}</button>
          <button type="button" class="btn btn-sm btn-danger" @click="remove">{{ t('posts.detail.delete') }}</button>
        </template>
        <button v-if="!isSelf" type="button" class="btn btn-sm" :disabled="followBusy" @click="toggleFollow">
          {{ isFollowing ? t('posts.detail.unfollow') : t('posts.detail.follow') }}
        </button>
      </div>
    </div>

    <h1>{{ post.title }}</h1>
    <p class="pre">{{ post.content }}</p>

    <div v-if="post.book" class="embed">
      <BookOpenIcon class="icon" />
      <div class="grow">
        <p class="strong">{{ post.book.title }}</p>
        <p class="faint">{{ post.book.author }}</p>
      </div>
      <button v-if="post.book.listedCount" type="button" class="btn btn-sm" @click="goLinkedBook">
        {{ t('posts.detail.viewBook') }}
      </button>
      <span v-else class="faint">{{ t('posts.detail.nobodySelling') }}</span>
    </div>

    <div class="row muted">
      <button
        type="button"
        class="btn btn-sm"
        :aria-pressed="!!post.likedByMe"
        :aria-label="post.likedByMe ? t('posts.card.unlikeTitle') : t('posts.card.likeTitle')"
        @click="apply(toggleLike)"
      >
        <HandThumbUpSolidIcon v-if="post.likedByMe" class="icon-sm on" />
        <HandThumbUpIcon v-else class="icon-sm" />{{ post.likes }}
      </button>
      <span class="chip"><ChatBubbleLeftIcon class="icon-sm" />{{ post.commentCount }}</span>
      <span class="grow"></span>
      <button type="button" class="btn btn-sm" :aria-pressed="!!post.savedByMe" @click="apply(toggleSave)">
        <BookmarkSolidIcon v-if="post.savedByMe" class="icon-sm on" />
        <BookmarkIcon v-else class="icon-sm" />{{ post.savedByMe ? t('posts.card.unsave') : t('posts.card.save') }}
      </button>
    </div>
  </article>
</template>

<style scoped>
.on {
  color: var(--accent);
}
.strong {
  font-size: var(--fs-sm);
  font-weight: 700;
}
.embed {
  display: flex;
  align-items: center;
  gap: var(--space-3);
  padding: var(--space-3);
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  background: var(--surface-2);
}
</style>
