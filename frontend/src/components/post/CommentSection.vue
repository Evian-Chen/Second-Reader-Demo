<script setup lang="ts">
import { ChatBubbleLeftIcon, PaperAirplaneIcon } from '@heroicons/vue/24/outline'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { CommentDto } from '@/api/types/secondReader'
import CommentThread from './CommentThread.vue'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { notify } from '@/utils/toast'

/** 貼文的留言區。自己載入資料，所以可以和貼文同時開始載入。換貼文時請用 `:key` 重建。 */
const props = defineProps<{ postId: string; count: number }>()
/** 留言數量可能變了，請重新載入貼文 */
const emit = defineEmits<{ changed: [] }>()

const PAGE_SIZE = 20
const { t } = useI18n()
const router = useRouter()
const authStore = useAuthStore()

const comments = ref<CommentDto[]>([])
const pageCount = ref(1)
const hasMore = ref(false)
const loading = ref(true)
const loadingMore = ref(false)
const error = ref('')
const draft = ref('')
const sending = ref(false)

const fetchPage = async (page: number) => (await secondReaderService.getPostComments(props.postId, page, PAGE_SIZE)).data

/** 重新載入目前已展開的所有頁 */
const reload = async () => {
  if (!isDemoMode) {
    try {
      const pages = await Promise.all(Array.from({ length: pageCount.value }, (_, i) => fetchPage(i + 1)))
      comments.value = pages.flat()
      hasMore.value = pages[pages.length - 1]!.length === PAGE_SIZE
      error.value = ''
    } catch (err) {
      error.value = errorMessage(err, 'posts.detail.loadFailed')
    }
  }
  loading.value = false
}

const loadMore = async () => {
  if (loadingMore.value) return
  loadingMore.value = true
  try {
    const data = await fetchPage(pageCount.value + 1)
    const seen = new Set(comments.value.map((c) => c.id))
    comments.value = [...comments.value, ...data.filter((c) => !seen.has(c.id))]
    pageCount.value += 1
    hasMore.value = data.length === PAGE_SIZE
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.loadFailed'))
  } finally {
    loadingMore.value = false
  }
}

const onChanged = async () => {
  emit('changed')
  await reload()
}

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
    await onChanged()
    // 留言由舊到新分頁：還有下一頁時，剛送出的留言先接在最後，讓自己看得到
    if (!comments.value.some((c) => c.id === created.id)) comments.value.push(created)
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.commentFailed'))
  } finally {
    sending.value = false
  }
}

void reload()
</script>

<template>
  <section class="card stack" :aria-label="t('posts.detail.commentsLabel')">
    <h2>{{ t('posts.detail.commentsHeading', { n: count }) }}</h2>
    <div v-if="authStore.isLoggedIn" class="compose">
      <div class="avatar">{{ (authStore.userProfile?.accountId || '?').slice(0, 1).toUpperCase() }}</div>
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
    <p v-else-if="loading" class="state">{{ t('common.state.loading') }}</p>
    <ul v-else-if="comments.length" class="list">
      <CommentThread v-for="(c, i) in comments" :key="c.id" :comment="c" :auto-expand="i === 0" @changed="onChanged" />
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
