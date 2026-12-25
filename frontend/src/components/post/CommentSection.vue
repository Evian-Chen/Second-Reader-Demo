<script setup lang="ts">
import UserAvatar from '@/components/UserAvatar.vue'
import { ChatBubbleLeftIcon, PaperAirplaneIcon } from '@heroicons/vue/24/outline'
import type { InfiniteData } from '@tanstack/vue-query'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { CommentDto } from '@/api/types/secondReader'
import LoadingState from '@/components/LoadingState.vue'
import CommentThread from './CommentThread.vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { errorMessage } from '@/i18n/errors'
import { changed } from '@/queries/changes'
import { queryClient } from '@/queries/client'
import { useLoadError } from '@/queries/errors'
import { keys } from '@/queries/keys'
import { postComments } from '@/queries/options'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { notify } from '@/utils/toast'

/** 貼文的留言區。自己載入資料，所以可以和貼文同時開始載入。換貼文時請用 `:key` 重建。 */
const props = defineProps<{ postId: string; count: number }>()

const { t } = useI18n()
const router = useRouter()
const authStore = useAuthStore()

const list = useInfiniteList(() => postComments(props.postId))
const { items: comments, loading, loadingMore, hasMore, loadMore } = list
const error = useLoadError(list, 'posts.detail.loadFailed')
const draft = ref('')
const sending = ref(false)

const submit = async () => {
  const content = draft.value.trim()
  if (!content) {
    notify.warning(t('posts.detail.commentRequired'))
    return
  }
  if (sending.value || demoBlocked()) return
  sending.value = true
  try {
    const { data: created } = await secondReaderService.createComment({ content, postId: props.postId })
    draft.value = ''
    await changed.comments(props.postId)
    // 留言由舊到新分頁：還有下一頁時，剛送出的留言先接在最後，讓自己看得到
    if (!comments.value.some((c) => c.id === created.id)) {
      queryClient.setQueryData<InfiniteData<CommentDto[], number>>(keys.rootComments(props.postId), (data) =>
        data && { ...data, pages: data.pages.map((p, i) => (i === data.pages.length - 1 ? [...p, created] : p)) }
      )
    }
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.commentFailed'))
  } finally {
    sending.value = false
  }
}
</script>


<template>
  <section class="card stack" :aria-label="t('posts.detail.commentsLabel')">
    <h2>{{ t('posts.detail.commentsHeading', { n: count }) }}</h2>
    <div v-if="authStore.isLoggedIn" class="compose">
      <UserAvatar :name="authStore.userProfile?.accountId ?? ''" :image-id="authStore.userProfile?.avatarImageId" />
      <div class="grow stack">
        <textarea v-model="draft" class="input" rows="2" :placeholder="t('posts.detail.commentPlaceholder')" />
        <button type="button" class="btn btn-primary btn-sm send" :disabled="sending" @click="submit">
          {{ t('posts.detail.sendComment') }} <PaperAirplaneIcon class="icon-sm" />
        </button>
      </div>
    </div>
    <p v-else class="muted">
      <button type="button" class="btn btn-text link" @click="router.push('/login')">{{ t('posts.detail.login') }}</button>
      {{ t('posts.detail.loginToComment') }}
    </p>

    <p v-if="error" class="error">{{ error }}</p>
    <LoadingState v-else-if="loading" />
    <ul v-else-if="comments.length" class="list">
      <CommentThread v-for="(c, i) in comments" :key="c.id" :comment="c" :auto-expand="i === 0" />
    </ul>
    <p v-else class="state"><ChatBubbleLeftIcon class="icon" />{{ t('posts.detail.noComments') }}</p>
    <button v-if="hasMore" type="button" class="btn btn-sm" :disabled="loadingMore" @click="loadMore">
      {{ t('posts.detail.loadMoreComments') }}
    </button>
  </section>
</template>

<style scoped>
.compose {
  display: flex;
  align-items: flex-start;
  gap: var(--space-2);
}
.send {
  align-self: flex-end;
}
.link {
  color: var(--info-text);
}
</style>
