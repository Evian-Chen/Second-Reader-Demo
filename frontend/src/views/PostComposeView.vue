<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import { isDemoMode } from '@/config/demoMode'
import { useDemoDataStore } from '@/stores/demoData'

const { t } = useI18n()
const demoData = useDemoDataStore()
const router = useRouter()
const title = ref('')
const content = ref('')
const rating = ref(5)
const loading = ref(false)

const cancel = () => router.back()

const submit = async () => {
  if (!title.value.trim() || !content.value.trim()) return
  loading.value = true
  try {
    if (isDemoMode) {
      demoData.addPostFromComposer(title.value.trim(), content.value.trim(), rating.value)
      await router.push('/posts')
      return
    }
    await secondReaderService.createPost({
      title: title.value.trim(),
      content: content.value.trim(),
      rating: rating.value,
    })
    await router.push('/posts')
  } catch (err) {
    alert(errorMessage(err, 'posts.composer.failed'))
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <section class="compose-page">
    <div class="head">
      <button class="back" type="button" @click="cancel()">← {{ t('posts.composer.cancel') }}</button>
      <h1>{{ t('posts.composer.title') }}</h1>
    </div>
    <div class="body">
      <input v-model="title" :placeholder="t('posts.composer.titlePlaceholder')" />
      <textarea v-model="content" :placeholder="t('posts.composer.contentPlaceholder')" />
      <input v-model.number="rating" type="number" min="1" max="10" />
    </div>
    <div class="footer">
      <button class="ghost" @click="cancel()">{{ t('posts.composer.cancel') }}</button>
      <button class="primary" :disabled="loading" @click="submit">{{ loading ? t('posts.composer.publishing') : t('posts.composer.publish') }}</button>
    </div>
  </section>
</template>

<style scoped>
.compose-page { max-width: 700px; margin: 0 auto; background: var(--surface); border-radius: 14px; border: 1px solid var(--border); }
.head { display: flex; align-items: center; gap: 12px; padding: 14px 16px; border-bottom: 1px solid var(--border); }
.head h1 { font-weight: 700; font-size: 1.15rem; }
.back { border: 0; background: transparent; cursor: pointer; color: var(--text-muted); }
.body { display: grid; gap: 10px; padding: 16px; }
input, textarea { border: 1px solid var(--border-strong); border-radius: 8px; padding: 10px; }
textarea { min-height: 220px; resize: vertical; }
.footer { display: flex; justify-content: flex-end; gap: 8px; padding: 0 16px 16px; }
.footer button { border-radius: 8px; padding: 9px 14px; cursor: pointer; border: 1px solid var(--border-strong); background: var(--surface); }
.footer .primary { background: var(--accent); color: var(--on-accent); border-color: var(--accent); }
</style>
