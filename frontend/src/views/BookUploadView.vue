<script setup lang="ts">
import { CameraIcon, XMarkIcon } from '@heroicons/vue/24/outline'
import { onBeforeUnmount, reactive, ref, useTemplateRef } from 'vue'
import { useRouter } from 'vue-router'
import { notify } from '@/utils/toast'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { isDemoMode } from '@/config/demoMode'
import type { GoogleBookResultDto, UploadUserBookPayload } from '@/api/types/secondReader'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'

const { t } = useI18n()

const router = useRouter()
const authStore = useAuthStore()
const loading = ref(false)
const ocrLoading = ref(false)
const fileInputRef = useTemplateRef<HTMLInputElement>('fileInput')
const lastPreviewUrl = ref<string | null>(null)
const selectedFileName = ref('')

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

function clearPreview() {
  if (lastPreviewUrl.value) {
    URL.revokeObjectURL(lastPreviewUrl.value)
    lastPreviewUrl.value = null
  }
}

function normalizeGooglePayload(raw: unknown): GoogleBookResultDto {
  const o = raw as Record<string, unknown> & { Title?: string; Authors?: string[]; ISBN?: string; PreviewLink?: string }
  const authors = (o.authors ?? o.Authors ?? []) as string[]
  return {
    title: String(o.title ?? o.Title ?? ''),
    authors: Array.isArray(authors) ? authors : [],
    isbn: String(o.isbn ?? o.ISBN ?? ''),
    previewLink: String(o.previewLink ?? o.PreviewLink ?? ''),
  }
}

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

const triggerPickImage = () => {
  if (ocrLoading.value || loading.value) return
  fileInputRef.value?.click()
}

const onFileInputChange = (ev: Event) => {
  const input = ev.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  if (!file.type.startsWith('image/')) {
    notify.warning(t('books.upload.pickImage'))
    return
  }
  selectedFileName.value = file.name
  clearPreview()
  lastPreviewUrl.value = URL.createObjectURL(file)
  void runPrefillFromImage(file, input)
}

const runPrefillFromImage = async (file: File, input: HTMLInputElement) => {
  ocrLoading.value = true
  try {
    if (isDemoMode) {
      await new Promise((r) => setTimeout(r, 700))
      applyGoogleResult({
        title: t('books.upload.demoTitle'),
        authors: [t('books.upload.demoAuthorA'), t('books.upload.demoAuthorB')],
        isbn: '9789570000000',
        previewLink: 'https://books.google.com/',
      })
      notify.success(t('books.upload.demoPrefilled'))
    } else {
      const { data } = await secondReaderService.prefillBookFromIsbnImage(file)
      applyGoogleResult(normalizeGooglePayload(data))
      notify.success(t('books.upload.prefilled'))
    }
  } catch (err) {
    notify.error(
      isDemoMode
        ? t('books.upload.demoPrefillFailed')
        : errorMessage(err, 'books.upload.prefillFailed')
    )
  } finally {
    ocrLoading.value = false
    input.value = ''
  }
}

onBeforeUnmount(clearPreview)

const cancel = () => router.back()

const submit = async () => {
  if (isDemoMode) {
    notify.success(t('books.upload.demoSubmitted'))
    await router.push('/books')
    return
  }
  if (!authStore.userProfile) return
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
    notify.success(t('books.upload.success'))
    await router.push('/me/books')
  } catch (err) {
    notify.error(errorMessage(err, 'books.upload.failed'))
  } finally {
    loading.value = false
  }
}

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
        <div class="scan stack">
          <h3>{{ t('books.upload.scanTitle') }}</h3>
          <i18n-t keypath="books.upload.scanDesc" tag="p" class="muted">
            <template #isbn
              ><strong>{{ t('books.upload.scanDescIsbn') }}</strong></template
            >
          </i18n-t>
          <input
            ref="fileInput"
            type="file"
            class="sr-only"
            accept="image/*"
            capture="environment"
            :disabled="ocrLoading || loading"
            @change="onFileInputChange"
          />
          <div class="row">
            <button
              type="button"
              class="btn btn-primary"
              :disabled="ocrLoading || loading"
              @click="triggerPickImage"
            >
              <span v-if="ocrLoading" class="spin" aria-hidden="true" />
              <CameraIcon v-else class="icon-sm" />
              {{ ocrLoading ? t('books.upload.recognizing') : t('books.upload.pickPhoto') }}
            </button>
            <span v-if="selectedFileName" class="faint">{{ selectedFileName }}</span>
          </div>
          <div v-if="lastPreviewUrl" class="thumb">
            <img :src="lastPreviewUrl" :alt="t('books.upload.previewAlt')" />
          </div>
        </div>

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
        <div class="grid">
          <select class="input" v-model="form.bookCondition" :disabled="loading">
            <option v-for="c in ['New', 'LikelyNew', 'Good', 'Fair', 'Poor', 'Bad']" :key="c" :value="c">
              {{ t(`books.upload.condition.${c}`) }}
            </option>
          </select>
          <input
            class="input"
            v-model="form.category"
            :placeholder="t('books.upload.categoryPlaceholder')"
            :disabled="loading"
          />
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
.scan {
  padding: var(--space-4);
  border: 1px dashed var(--border-strong);
  border-radius: var(--radius);
  background: var(--surface-2);
}
.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0, 0, 0, 0);
  white-space: nowrap;
}
.thumb {
  max-width: 200px;
  overflow: hidden;
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
}
.thumb img {
  display: block;
  width: 100%;
}
.spin {
  width: var(--icon-sm);
  height: var(--icon-sm);
  border: 2px solid var(--surface-3);
  border-top-color: var(--text);
  border-radius: var(--radius-full);
  animation: sp 0.7s linear infinite;
}
@keyframes sp {
  to {
    transform: rotate(360deg);
  }
}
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
