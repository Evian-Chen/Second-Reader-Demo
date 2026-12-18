<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { isDemoMode } from '@/config/demoMode'
import { useDemoDataStore } from '@/stores/demoData'
import { decodeRouteGuid, encodeRouteGuid } from '@/utils/routeObfuscation'

const { t } = useI18n()
const demoData = useDemoDataStore()
const route = useRoute()
const router = useRouter()
const title = ref('')
const content = ref('')
const rating = ref(5)
const loading = ref(false)
const loadError = ref('')
/** 編輯時保留原本的書目關聯（後端是全覆蓋更新，沒帶 bookId 會被移除） */
const bookId = ref<string | null>(null)

/** 有 postId 路由參數代表編輯模式 */
const editingId = computed(() => {
  const raw = route.params.postId
  return raw ? decodeRouteGuid(String(raw)) : null
})
const isEditing = computed(() => !!editingId.value)

const cancel = () => router.back()

onMounted(async () => {
  if (!editingId.value) return
  // 離線預覽模式沒有編輯 API，直接回到列表
  if (isDemoMode) {
    void router.replace({ name: 'posts' })
    return
  }
  loading.value = true
  try {
    const { data } = await secondReaderService.getPostById(editingId.value)
    title.value = data.title
    content.value = data.content
    rating.value = data.rating
    bookId.value = data.bookId ?? null
  } catch (err) {
    loadError.value = errorMessage(err, 'posts.composer.loadFailed')
  } finally {
    loading.value = false
  }
})

const submit = async () => {
  if (!title.value.trim() || !content.value.trim()) return
  loading.value = true
  try {
    if (isDemoMode) {
      demoData.addPostFromComposer(title.value.trim(), content.value.trim(), rating.value)
      await router.push('/posts')
      return
    }
    if (editingId.value) {
      await secondReaderService.updatePost(editingId.value, {
        title: title.value.trim(),
        content: content.value.trim(),
        rating: rating.value,
        bookId: bookId.value,
      })
      await router.push({ name: 'post-detail', params: { postId: encodeRouteGuid(editingId.value) } })
      return
    }
    await secondReaderService.createPost({
      title: title.value.trim(),
      content: content.value.trim(),
      rating: rating.value,
    })
    await router.push('/posts')
  } catch (err) {
    alert(errorMessage(err, isEditing.value ? 'posts.composer.updateFailed' : 'posts.composer.failed'))
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <section class="compose-page">
    <div class="head">
      <button class="back" type="button" @click="cancel()">← {{ t('posts.composer.cancel') }}</button>
      <h1>{{ isEditing ? t('posts.composer.editTitle') : t('posts.composer.title') }}</h1>
    </div>
    <p v-if="loadError" class="err">{{ loadError }}</p>
    <div v-else class="body">
      <input v-model="title" :placeholder="t('posts.composer.titlePlaceholder')" />
      <textarea v-model="content" :placeholder="t('posts.composer.contentPlaceholder')" />
      <input v-model.number="rating" type="number" min="1" max="5" />
    </div>
    <div class="footer">
      <button class="ghost" @click="cancel()">{{ t('posts.composer.cancel') }}</button>
      <button v-if="!loadError" class="primary" :disabled="loading" @click="submit">
        {{
          loading
            ? isEditing
              ? t('posts.composer.saving')
              : t('posts.composer.publishing')
            : isEditing
              ? t('posts.composer.save')
              : t('posts.composer.publish')
        }}
      </button>
    </div>
  </section>
</template>

<style scoped>
.compose-page { max-width: 700px; margin: 0 auto; background: var(--surface); border-radius: 14px; border: 1px solid var(--border); }
.head { display: flex; align-items: center; gap: 12px; padding: 14px 16px; border-bottom: 1px solid var(--border); }
.head h1 { font-weight: 700; font-size: 1.15rem; }
.back { border: 0; background: transparent; cursor: pointer; color: var(--text-muted); }
.body { display: grid; gap: 10px; padding: 16px; }
.err { padding: 16px; color: var(--danger, #c0392b); }
input, textarea { border: 1px solid var(--border-strong); border-radius: 8px; padding: 10px; }
textarea { min-height: 220px; resize: vertical; }
.footer { display: flex; justify-content: flex-end; gap: 8px; padding: 0 16px 16px; }
.footer button { border-radius: 8px; padding: 9px 14px; cursor: pointer; border: 1px solid var(--border-strong); background: var(--surface); }
.footer .primary { background: var(--accent); color: var(--on-accent); border-color: var(--accent); }
</style>
