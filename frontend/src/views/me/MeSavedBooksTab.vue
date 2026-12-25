<script setup lang="ts">
import { HeartIcon } from '@heroicons/vue/24/outline'
import { useQuery } from '@tanstack/vue-query'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import BookCard from '@/components/BookCard.vue'
import LoadingState from '@/components/LoadingState.vue'
import { formatPrice } from '@/i18n/format'
import { useLoadError } from '@/queries/errors'
import { mySavedBooks } from '@/queries/options'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const authStore = useAuthStore()
const query = useQuery(computed(() => mySavedBooks(authStore.isLoggedIn)))
const list = query.data
const error = useLoadError(query, 'books.saved.loadFailed')
</script>


<template>
  <p v-if="error" class="error">{{ error }}</p>
  <LoadingState v-else-if="!list" variant="cards" />
  <p v-else-if="!list.length" class="state"><HeartIcon class="icon" />{{ t('books.saved.empty') }}</p>
  <ul v-else class="book-grid">
    <li v-for="(item, idx) in list" :key="item.book.userBookId">
      <BookCard
        :title="item.book.title"
        :author="item.book.author"
        :price="formatPrice(item.book.price)"
        :meta="t('books.saved.seller', { id: item.book.sellerAccountId })"
        :hue="(idx * 41) % 360"
        :book-id="item.book.userBookId"
        :cover-image-id="item.book.coverImageId"
      />
    </li>
  </ul>
</template>
