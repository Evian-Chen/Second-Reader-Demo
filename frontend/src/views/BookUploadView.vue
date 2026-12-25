<script setup lang="ts">
import { XMarkIcon } from '@heroicons/vue/24/outline'
import { reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { notify } from '@/utils/toast'
import { secondReaderService } from '@/services/secondReaderService'
import BookPhotoScan from '@/components/book/BookPhotoScan.vue'
import BookPhotoPicker from '@/components/book/BookPhotoPicker.vue'
import { useBookPhotos } from '@/composables/useBookPhotos'
import { changed } from '@/queries/changes'
import { demoBlocked } from '@/utils/demo'
import { useAuthStore } from '@/stores/auth'
import type { GoogleBookResultDto, UploadUserBookPayload } from '@/api/types/secondReader'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'

const { t } = useI18n()

const router = useRouter()
const authStore = useAuthStore()
const loading = ref(false)
const ocrLoading = ref(false)
const photos = useBookPhotos()

const form = reactive({
  title: '',
  author: '',
  isbn: '',
  description: '',
  price: 200,
  bookCondition: 'Good' as UploadUserBookPayload['bookCondition'],
  category: 'Mandarin',
  payMethods: ['Cash'] as UploadUserBookPayload['sellerPayMethods'],
  deliveryMethods: ['FaceToFace'] as UploadUserBookPayload['sellerDeliveryMethods'],
})

function applyGoogleResult(data: GoogleBookResultDto) {
  form.title = data.title || form.title
  const authors = data.authors?.length ? data.authors.join(t('books.upload.authorSeparator')) : ''
  if (authors) form.author = authors
  if (data.isbn) form.isbn = data.isbn.replace(/[-\s]/g, '')
  if (data.previewLink) {
    const line = t('books.upload.googleRef', { link: data.previewLink })
    if (!form.description.trim()) {
      form.description = line
    } else {
      form.description = `${form.description.trim()}\n\n${line}`
    }
  }
}

const toggleValue = <T extends string>(arr: T[], value: T) => {
  const idx = arr.indexOf(value)
  if (idx >= 0) arr.splice(idx, 1)
  else arr.push(value)
}

const cancel = () => router.back()

const submit = async () => {
  if (demoBlocked() || !authStore.userProfile) return
  const isbn = form.isbn.replace(/[^0-9a-z]/gi, '')
  if (!form.title.trim() || !form.author.trim() || isbn.length < 10 || isbn.length > 20) {
    notify.warning(t('books.upload.required'))
    return
  }
  loading.value = true
  try {
    const payload: UploadUserBookPayload = {
      bookCondition: form.bookCondition,
      sellerPayMethods: form.payMethods.length ? form.payMethods : ['Cash'],
      sellerDeliveryMethods: form.deliveryMethods.length ? form.deliveryMethods : ['FaceToFace'],
      price: form.price,
      userBookStatus: 'Listed',
      createdAt: new Date().toISOString(),
      book: {
        isbn: form.isbn,
        title: form.title,
        author: form.author,
        description: form.description,
        bookCategory: form.category,
        userBookStatus: 'Listed',
        sellerAccountId: authStore.userProfile.accountId,
        price: form.price,
      },
    }
    const { data } = await secondReaderService.uploadBooks([payload])
    if (data.created.length === 0) {
      // 一次只上架一本：沒有建立代表被略過，留在表單讓使用者修改
      notify.warning(t('books.upload.alreadyListed'))
      return
    }
    try {
      await photos.save(data.created[0]!.userBookId)
      notify.success(t('books.upload.success'))
    } catch (err) {
      // 書已經上架了，照片可以之後再補
      notify.warning(`${t('books.photos.uploadFailed')} ${errorMessage(err, 'books.owner.failed')}`)
    }
    void changed.book()
    await router.push('/me/books')
  } catch (err) {
    notify.error(errorMessage(err, 'books.upload.failed'))
  } finally {
    loading.value = false
  }
}

/** 與後端 BookCategory 一致 */
const BOOK_CATEGORIES = [
  'Mandarin', 'World', 'GenreFic', 'LightNovel', 'Manga', 'Bl', 'Gl', 'History', 'Poem', 'Art', 'Philosophy', 'Religion', 'Biography',
] as const
const deliveryChoices = ['Mail', 'FaceToFace', 'ConvenienceStore'] as const
const payChoices = ['Cash', 'BankTransfer', 'Other'] as const
</script>

<template>
  <div class="page">
    <section class="card stack" aria-labelledby="book-upload-title">
      <div class="page-head">
        <h1 id="book-upload-title">{{ t('books.upload.title') }}</h1>
        <button type="button" class="icon-btn" :aria-label="t('books.upload.close')" @click="cancel()"><XMarkIcon class="icon" /></button>
      </div>
      <div class="stack">
        <BookPhotoScan v-model:busy="ocrLoading" :disabled="loading" @result="applyGoogleResult" />

        <p class="faint divider">{{ t('books.upload.orManual') }}</p>

        <div class="grid">
          <input class="input" v-model="form.title" :placeholder="t('books.upload.titlePlaceholder')" :disabled="loading" />
          <input class="input" v-model="form.author" :placeholder="t('books.upload.authorPlaceholder')" :disabled="loading" />
          <input class="input" v-model="form.isbn" :placeholder="t('books.upload.isbnPlaceholder')" :disabled="loading" />
          <input class="input" v-model.number="form.price" type="number" min="1" :placeholder="t('books.upload.pricePlaceholder')" :disabled="loading" />
        </div>
        <textarea
          class="input"
          rows="4"
          v-model="form.description"
          :placeholder="t('books.upload.descriptionPlaceholder')"
          :disabled="loading"
        />
        <BookPhotoPicker :editor="photos" :disabled="loading" />
        <div class="grid">
          <select class="input" v-model="form.bookCondition" :disabled="loading">
            <option v-for="c in ['New', 'LikelyNew', 'Good', 'Fair', 'Poor', 'Bad']" :key="c" :value="c">
              {{ t(`books.upload.condition.${c}`) }}
            </option>
          </select>
          <select class="input" v-model="form.category" :aria-label="t('books.upload.category')" :disabled="loading">
            <option v-for="c in BOOK_CATEGORIES" :key="c" :value="c">{{ t(`books.category.${c}`) }}</option>
          </select>
        </div>
        <fieldset class="group">
          <legend>{{ t('books.upload.deliveryMethods') }}</legend>
          <label v-for="v in deliveryChoices" :key="v" class="row">
            <input type="checkbox" :disabled="loading" :checked="form.deliveryMethods.includes(v)" @change="toggleValue(form.deliveryMethods, v)" />
            {{ t(`books.upload.delivery.${v}`) }}
          </label>
        </fieldset>
        <fieldset class="group">
          <legend>{{ t('books.upload.payMethods') }}</legend>
          <label v-for="v in payChoices" :key="v" class="row">
            <input type="checkbox" :disabled="loading" :checked="form.payMethods.includes(v)" @change="toggleValue(form.payMethods, v)" />
            {{ t(`books.upload.pay.${v}`) }}
          </label>
        </fieldset>
      </div>
      <div class="row end">
        <button type="button" class="btn" :disabled="loading || ocrLoading" @click="cancel()">
          {{ t('books.upload.cancel') }}
        </button>
        <button type="button" class="btn btn-primary" :disabled="loading || ocrLoading" @click="submit">
          {{ loading ? t('books.upload.submitting') : t('books.upload.submit') }}
        </button>
      </div>
    </section>
  </div>
</template>

<style scoped>
.divider {
  text-align: center;
}
.grid {
  display: grid;
  gap: var(--space-3);
  grid-template-columns: repeat(2, minmax(0, 1fr));
}
.group {
  display: flex;
  flex-wrap: wrap;
  gap: var(--space-2) var(--space-4);
  border: 0;
  padding: 0;
  font-size: var(--fs-sm);
}
.group legend {
  margin-bottom: var(--space-2);
  font-weight: 700;
}
.end {
  justify-content: flex-end;
}
@media (max-width: 768px) {
  .grid {
    grid-template-columns: 1fr;
  }
}
</style>
