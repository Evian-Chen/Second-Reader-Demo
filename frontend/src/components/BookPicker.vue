<script setup lang="ts">
import { BookOpenIcon, PlusIcon, XMarkIcon } from '@heroicons/vue/24/outline'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { secondReaderService } from '@/services/secondReaderService'
import type { GoogleBookResultDto, ReadingPostDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { demoBooks } from '@/data/demoMocks'
import { errorMessage } from '@/i18n/errors'
import { notify } from '@/utils/toast'

/** 發文時選擇關聯書目：搜尋本站書目；沒有的話可用 ISBN 新增 */
type PickedBook = NonNullable<ReadingPostDto['book']>
const model = defineModel<PickedBook | null>({ required: true })
const { t } = useI18n()

const keyword = ref('')
const results = ref<PickedBook[]>([])
const searching = ref(false)
const searched = ref(false)
const adding = ref(false)
/** Google Books 的搜尋結果；null = 還沒搜尋 */
const external = ref<GoogleBookResultDto[] | null>(null)
const searchingExternal = ref(false)
let timer: ReturnType<typeof setTimeout> | undefined
let token = 0

const isbn = computed(() => {
  const v = keyword.value.replace(/[-\s]/g, '')
  return /^(\d{9}[\dXx]|\d{13})$/.test(v) ? v : ''
})

async function search(q: string) {
  const my = ++token
  searching.value = true
  try {
    let data: PickedBook[]
    if (isDemoMode) {
      const needle = q.toLowerCase()
      data = demoBooks
        .filter((b) => b.title.toLowerCase().includes(needle) || b.author.toLowerCase().includes(needle))
        .map((b) => ({ id: b.userBookId, title: b.title, author: b.author, isbn: b.isbn, listedCount: 1 }))
    } else {
      data = (await secondReaderService.searchCatalogForPost(q, 8)).data
    }
    if (my !== token) return
    results.value = data
    searched.value = true
  } catch (err) {
    if (my === token) notify.error(errorMessage(err, 'posts.composer.bookSearchFailed'))
  } finally {
    if (my === token) searching.value = false
  }
}

watch(keyword, (v) => {
  clearTimeout(timer)
  token++
  searched.value = false
  searching.value = false
  results.value = []
  external.value = null
  searchingExternal.value = false
  const q = v.trim()
  if (q) timer = setTimeout(() => void search(q), 300)
})
onBeforeUnmount(() => clearTimeout(timer))

function pick(book: PickedBook) {
  model.value = book
  keyword.value = ''
}

async function searchGoogle() {
  const q = keyword.value.trim()
  if (!q || searchingExternal.value) return
  const my = token
  searchingExternal.value = true
  try {
    const { data } = await secondReaderService.searchExternalCatalog(q)
    if (my === token) external.value = data
  } catch (err) {
    if (my === token) notify.error(errorMessage(err, 'posts.composer.bookSearchFailed'))
  } finally {
    if (my === token) searchingExternal.value = false
  }
}

async function addByIsbn(value: string) {
  if (!value || adding.value || isDemoMode) return
  adding.value = true
  try {
    const { data } = await secondReaderService.getOrCreateCatalogBook(value)
    pick(data)
  } catch (err) {
    notify.error(errorMessage(err, 'posts.composer.bookAddFailed'))
  } finally {
    adding.value = false
  }
}
</script>

<template>
  <div class="field">
    <span>{{ t('posts.composer.bookLabel') }}</span>
    <div v-if="model" class="picked row">
      <BookOpenIcon class="icon" />
      <div class="grow">
        <p>{{ model.title }}</p>
        <p class="faint">{{ model.author }}</p>
      </div>
      <button type="button" class="icon-btn" :aria-label="t('posts.composer.bookRemove')" @click="model = null">
        <XMarkIcon class="icon" />
      </button>
    </div>
    <template v-else>
      <input
        v-model="keyword"
        type="search"
        class="input"
        maxlength="50"
        :placeholder="t('posts.composer.bookPlaceholder')"
        :aria-label="t('posts.composer.bookPlaceholder')"
        @keydown.enter.prevent
      />
      <p v-if="searching" class="faint">{{ t('posts.composer.bookSearching') }}</p>
      <ul v-else-if="results.length" class="results">
        <li v-for="b in results" :key="b.id">
          <button type="button" class="result" @click="pick(b)">
            <span>{{ b.title }}</span>
            <span class="faint">{{ b.author }} · {{ b.isbn }}</span>
          </button>
        </li>
      </ul>
      <p v-else-if="searched" class="faint">{{ t('posts.composer.bookNone') }}</p>
      <ul v-if="external?.length" class="results">
        <li v-for="b in external" :key="b.isbn">
          <button type="button" class="result" :disabled="adding" @click="addByIsbn(b.isbn)">
            <span>{{ b.title }}</span>
            <span class="faint">{{ b.authors.join(', ') }} · {{ b.isbn }} · Google Books</span>
          </button>
        </li>
      </ul>
      <p v-else-if="external" class="faint">{{ t('posts.composer.bookGoogleNone') }}</p>
      <button v-if="searched && !isbn && !external && !isDemoMode" type="button" class="btn btn-sm add" :disabled="searchingExternal" @click="searchGoogle">
        {{ searchingExternal ? t('posts.composer.bookSearching') : t('posts.composer.bookSearchGoogle') }}
      </button>
      <button v-if="searched && isbn && !results.length && !isDemoMode" type="button" class="btn btn-sm add" :disabled="adding" @click="addByIsbn(isbn)">
        <PlusIcon class="icon-sm" />{{ t('posts.composer.bookAddByIsbn', { isbn }) }}
      </button>
    </template>
  </div>
</template>

<style scoped>
.picked,
.results {
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
}
.picked {
  flex-wrap: nowrap;
  padding: var(--space-2) var(--space-3);
}
.results {
  max-height: 240px;
  overflow-y: auto;
}
.result {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  width: 100%;
  padding: var(--space-2) var(--space-3);
  border: 0;
  background: none;
  color: var(--text);
  font: inherit;
  font-size: var(--fs-sm);
  text-align: left;
  cursor: pointer;
}
.result:hover {
  background: var(--surface-2);
}
.add {
  align-self: flex-start;
}
</style>
