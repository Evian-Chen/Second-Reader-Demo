<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type { CommentDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { changed } from '@/queries/changes'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { notify } from '@/utils/toast'

/** 一則留言的內文與本人的編輯 / 刪除（根留言與回覆共用）。`meta` 插槽放時間與回覆按鈕。 */
const props = defineProps<{ comment: CommentDto }>()
defineSlots<{ meta?(): unknown }>()

const { t } = useI18n()
const authStore = useAuthStore()
const editing = ref(false)
const text = ref('')

const isOwn = computed(() => !isDemoMode && props.comment.authorAccountId === authStore.userProfile?.accountId)

const startEdit = () => {
  text.value = props.comment.content
  editing.value = true
}

const save = async () => {
  const content = text.value.trim()
  if (!content) {
    notify.warning(t('posts.detail.commentRequired'))
    return
  }
  try {
    await secondReaderService.updateComment(props.comment.id, content)
    await changed.comments(props.comment.postId)
    editing.value = false
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.editFailed'))
  }
}

const remove = async () => {
  if (!window.confirm(t('posts.detail.deleteCommentConfirm'))) return
  try {
    await secondReaderService.deleteComment(props.comment.id)
    notify.success(t('posts.detail.commentDeleted'))
    void changed.comments(props.comment.postId)
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.deleteFailed'))
  }
}
</script>

<template>
  <div v-if="editing" class="replybox">
    <textarea v-model="text" rows="2" class="input" />
    <div class="r-actions">
      <button type="button" class="btn btn-sm" @click="editing = false">{{ t('posts.detail.cancel') }}</button>
      <button type="button" class="btn btn-primary btn-sm" @click="save">{{ t('posts.detail.save') }}</button>
    </div>
  </div>
  <div v-else class="bubble">
    <p class="c-txt">{{ comment.content }}</p>
  </div>
  <p v-if="$slots.meta || (isOwn && !editing)" class="row faint">
    <slot name="meta" />
    <template v-if="isOwn && !editing">
      <span v-if="$slots.meta">·</span>
      <button type="button" class="btn btn-text c-act" @click="startEdit">{{ t('posts.detail.edit') }}</button>
      <span>·</span>
      <button type="button" class="btn btn-text btn-danger c-act" @click="remove">{{ t('posts.detail.delete') }}</button>
    </template>
  </p>
</template>

<style scoped>
.bubble {
  padding: var(--space-2) var(--space-3);
  border-radius: var(--radius);
  background: var(--surface-2);
}
.c-txt {
  font-size: var(--fs-sm);
  white-space: pre-wrap;
  word-break: break-word;
}
.c-act {
  font-size: var(--fs-xs);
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
