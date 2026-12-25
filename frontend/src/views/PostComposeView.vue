<script setup lang="ts">
import { ArrowLeftIcon, StarIcon } from '@heroicons/vue/24/outline'
import { StarIcon as StarSolidIcon } from '@heroicons/vue/24/solid'
import BookPicker from '@/components/BookPicker.vue'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { changed, patchPost } from '@/queries/changes'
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
const book = ref<NonNullable<ReadingPostDto['book']> | null>(null)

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
    book.value = data.book ?? null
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
      demoData.addPostFromComposer(title.value.trim(), content.value.trim(), rating.value, book.value)
      void changed.post()
      await router.push('/posts')
      return
    }
    if (editingId.value) {
      const { data } = await secondReaderService.updatePost(editingId.value, {
        title: title.value.trim(),
        content: content.value.trim(),
        rating: rating.value,
        bookId: book.value?.id ?? null,
      })
      patchPost(data.id, { title: data.title, content: data.content, rating: data.rating, updatedAt: data.updatedAt })
      void changed.post()
      await router.push({ name: 'post-detail', params: { postId: encodeRouteGuid(editingId.value) } })
      return
    }
    await secondReaderService.createPost({
      title: title.value.trim(),
      content: content.value.trim(),
      rating: rating.value,
      bookId: book.value?.id ?? null,
    })
    void changed.post()
    await router.push('/posts')
  } catch (err) {
    alert(errorMessage(err, isEditing.value ? 'posts.composer.updateFailed' : 'posts.composer.failed'))
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <section class="page">
    <button class="btn btn-text back" type="button" @click="cancel()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>
    <h1>{{ isEditing ? t('posts.composer.editTitle') : t('posts.composer.title') }}</h1>
    <div class="card stack">
      <p v-if="loadError" class="error">{{ loadError }}</p>
      <template v-else>
        <input v-model="title" maxlength="200" class="input" :placeholder="t('posts.composer.titlePlaceholder')" />
        <textarea v-model="content" class="input" rows="10" :placeholder="t('posts.composer.contentPlaceholder')" />
        <div class="row" role="radiogroup" :aria-label="t('posts.composer.rating')">
          <span class="muted">{{ t('posts.composer.rating') }}</span>
          <button
            v-for="n in 5"
            :key="n"
            type="button"
            role="radio"
            class="icon-btn"
            :aria-checked="rating === n"
            :aria-label="t('posts.composer.ratingValue', { n })"
            @click="rating = n"
          >
            <StarSolidIcon v-if="n <= rating" class="icon star" />
            <StarIcon v-else class="icon" />
          </button>
        </div>
        <BookPicker v-model="book" />
      </template>
      <div class="row end">
        <button type="button" class="btn" @click="cancel()">{{ t('posts.composer.cancel') }}</button>
        <button v-if="!loadError" type="button" class="btn btn-primary" :disabled="loading" @click="submit">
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
    </div>
  </section>
</template>

<style scoped>
.star {
  color: var(--accent);
}
.end { justify-content: flex-end; }
</style>
