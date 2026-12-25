<script setup lang="ts">
import { BookOpenIcon } from '@heroicons/vue/24/outline'
import { useQuery } from '@tanstack/vue-query'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import BookCard from '@/components/BookCard.vue'
import BookOwnerActions from '@/components/BookOwnerActions.vue'
import LoadingState from '@/components/LoadingState.vue'
import { formatPrice } from '@/i18n/format'
import { useLoadError } from '@/queries/errors'
import { userBooks } from '@/queries/options'
import { useAuthStore } from '@/stores/auth'

const { t, te } = useI18n()
const statusLabel = (s: string) => (te(`books.status.${s}`) ? t(`books.status.${s}`) : s)
const authStore = useAuthStore()
const query = useQuery(computed(() => userBooks(authStore.userProfile?.accountId ?? '')))
const list = query.data
const error = useLoadError(query, 'books.mine.loadFailed')
</script>


<template>
  <p v-if="error" class="error">{{ error }}</p>
  <LoadingState v-else-if="!list" variant="cards" />
  <p v-else-if="!list.length" class="state"><BookOpenIcon class="icon" />{{ t('books.mine.empty') }}</p>
  <ul v-else class="book-grid">
    <li v-for="(book, idx) in list" :key="book.userBookId" class="stack">
      <BookCard
        :title="book.title"
        :author="book.author"
        :price="formatPrice(book.price)"
        :meta="statusLabel(book.userBookStatus)"
        :hue="(idx * 47) % 360"
        :book-id="book.userBookId"
        :cover-image-id="book.coverImageId"
      />
      <BookOwnerActions
        compact
        :user-book-id="book.userBookId"
        :status="book.userBookStatus"
        :title="book.title"
      />
    </li>
  </ul>
</template>
