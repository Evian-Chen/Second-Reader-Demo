<script setup lang="ts">
import BookCard from '@/components/BookCard.vue'
import { HeartIcon } from '@heroicons/vue/24/outline'
import { onMounted, ref } from 'vue'
import { secondReaderService } from '@/services/secondReaderService'
import type { SavedBookDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { demoSavedBooks } from '@/data/demoMocks'
import { encodeRouteGuid } from '@/utils/routeObfuscation'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { formatPrice } from '@/i18n/format'

const { t } = useI18n()

const list = ref<SavedBookDto[]>([])
const loading = ref(false)
const error = ref('')

const load = async () => {
  if (isDemoMode) {
    list.value = [...demoSavedBooks]
    return
  }
  loading.value = true
  error.value = ''
  try {
    const { data } = await secondReaderService.getSavedBooks()
    list.value = data
  } catch (err) {
    list.value = []
    error.value = errorMessage(err, 'books.saved.loadFailed')
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  void load()
})
</script>

<template>
  <p v-if="error" class="error">{{ error }}</p>
  <p v-else-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>
  <p v-else-if="!list.length" class="state"><HeartIcon class="icon" />{{ t('books.saved.empty') }}</p>
  <ul v-else class="book-grid">
    <li v-for="(item, idx) in list" :key="item.book.userBookId">
      <BookCard
        :title="item.book.title"
        :author="item.book.author"
        :price="formatPrice(item.book.price)"
        :meta="t('books.saved.seller', { id: item.book.sellerAccountId })"
        :hue="(idx * 41) % 360"
        :to="{ name: 'book-detail', params: { userBookId: encodeRouteGuid(item.book.userBookId) } }"
      />
    </li>
  </ul>
</template>
