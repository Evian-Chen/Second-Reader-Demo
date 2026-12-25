<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { CommentDto } from '@/api/types/secondReader'
import CommentBody from './CommentBody.vue'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { formatTimeAgo } from '@/utils/timeFormat'
import { notify } from '@/utils/toast'

/** 一則根留言與它的回覆 */
const props = defineProps<{ comment: CommentDto; autoExpand?: boolean }>()
/** 留言或回覆有變動，需要重新載入留言列表與貼文計數 */
const emit = defineEmits<{ changed: [] }>()

const { t } = useI18n()
const router = useRouter()
const authStore = useAuthStore()

const expanded = ref(false)
const replies = ref<CommentDto[]>([])
const replying = ref(false)
const replyText = ref('')

const loadReplies = async () => {
  try {
    replies.value = (await secondReaderService.getChildComments(props.comment.id)).data
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.loadFailed'))
  }
}

const expand = async () => {
  expanded.value = true
  await loadReplies()
}

const toggleReplies = () => {
  if (expanded.value) expanded.value = false
  else void expand()
}

const openReply = () => {
  if (!authStore.isLoggedIn) {
    void router.push('/login')
    return
  }
  replying.value = !replying.value
  replyText.value = ''
}

const submitReply = async () => {
  const content = replyText.value.trim()
  if (!content || demoBlocked()) return
  const { id, postId } = props.comment
  try {
    await secondReaderService.createComment({ content, postId, parentId: id, rootId: id })
    replying.value = false
    emit('changed')
    await expand() // 回覆後直接展開，讓自己看得到剛送出的內容
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.replyFailed'))
  }
}

const onReplyChanged = () => {
  emit('changed')
  void loadReplies()
}

const goProfile = () => void router.push({ name: 'user-profile', params: { accountId: props.comment.authorAccountId } })

onMounted(() => {
  if (props.autoExpand && props.comment.childCommentCount > 0) void expand()
})
</script>

<template>
  <li class="comment">
    <button type="button" class="avatar avatar-sm" @click="goProfile">
      {{ comment.authorAccountId.slice(0, 1).toUpperCase() }}
    </button>
    <div class="grow">
      <p class="c-name" @click="goProfile">{{ comment.authorAccountId }}</p>
      <CommentBody :comment="comment" @changed="emit('changed')">
        <template #meta>
          <span>{{ formatTimeAgo(comment.createdAt) }} ·</span>
          <button type="button" class="btn btn-text c-act" @click="openReply">{{ t('posts.detail.reply') }}</button>
        </template>
      </CommentBody>
      <button v-if="comment.childCommentCount > 0" type="button" class="btn btn-text link" @click="toggleReplies">
        {{ expanded ? t('posts.detail.collapseReplies') : t('posts.detail.expandReplies') }}
      </button>
      <ul v-if="expanded && replies.length" class="sublist">
        <li v-for="reply in replies" :key="reply.id">
          <p class="c-name sub">{{ reply.authorAccountId }} · {{ formatTimeAgo(reply.createdAt) }}</p>
          <CommentBody :comment="reply" @changed="onReplyChanged" />
        </li>
      </ul>
      <div v-if="replying" class="replybox">
        <textarea v-model="replyText" rows="2" class="input" :placeholder="t('posts.detail.replyPlaceholder')" />
        <div class="r-actions">
          <button type="button" class="btn btn-sm" @click="replying = false">{{ t('posts.detail.cancel') }}</button>
          <button type="button" class="btn btn-primary btn-sm" @click="submitReply">{{ t('posts.detail.send') }}</button>
        </div>
      </div>
    </div>
  </li>
</template>

<style scoped>
.comment {
  display: flex;
  align-items: flex-start;
  gap: var(--space-2);
}
.c-name {
  margin-bottom: var(--space-1);
  font-size: var(--fs-sm);
  font-weight: 700;
  cursor: pointer;
}
.c-name.sub {
  cursor: default;
  font-size: var(--fs-xs);
}
.c-act {
  font-size: var(--fs-xs);
}
.link {
  color: var(--info-text);
}
.sublist {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
  margin-top: var(--space-2);
  padding-left: var(--space-3);
  border-left: 2px solid var(--border);
}
.replybox {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
  margin-top: var(--space-2);
}
.r-actions {
  display: flex;
  justify-content: flex-end;
  gap: var(--space-2);
}
</style>
