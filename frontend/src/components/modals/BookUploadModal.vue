<script setup lang="ts">
import { reactive, ref, useTemplateRef, watch } from 'vue'
import { notify } from '@/utils/toast'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { useUiStore } from '@/stores/ui'
import { isDemoMode } from '@/config/demoMode'
import type { GoogleBookResultDto, UploadUserBookPayload } from '@/api/types/secondReader'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'

const { t } = useI18n()

const props = defineProps<{ open: boolean }>()

const emit = defineEmits<{ (e: 'close'): void; (e: 'submitted'): void }>()

const authStore = useAuthStore()
const uiStore = useUiStore()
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

watch(
  () => props.open,
  (open) => {
    if (!open) {
      clearPreview()
      selectedFileName.value = ''
    }
  }
)

const submit = async () => {
  if (isDemoMode) {
    notify.success(t('books.upload.demoSubmitted'))
    uiStore.closeBookUpload()
    emit('submitted')
    return
  }
  if (!authStore.userProfile) return
  if (!form.title.trim() || !form.author.trim()) {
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
    await secondReaderService.uploadBooks([payload])
    notify.success(t('books.upload.success'))
    emit('submitted')
    uiStore.closeBookUpload()
  } catch (err) {
    notify.error(errorMessage(err, 'books.upload.failed'))
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div v-if="open" class="overlay" @click.self="uiStore.closeBookUpload()">
    <section class="modal" role="dialog" aria-modal="true" aria-labelledby="book-upload-title">
      <div class="head">
        <h3 id="book-upload-title">{{ t('books.upload.title') }}</h3>
        <button type="button" class="x" :aria-label="t('books.upload.close')" @click="uiStore.closeBookUpload()">✕</button>
      </div>
      <div class="body">
        <div class="scan">
          <p class="scan-title">{{ t('books.upload.scanTitle') }}</p>
          <i18n-t keypath="books.upload.scanDesc" tag="p" class="scan-desc">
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
          <div class="scan-row">
            <button
              type="button"
              class="scan-btn"
              :disabled="ocrLoading || loading"
              @click="triggerPickImage"
            >
              <span v-if="ocrLoading" class="spin" aria-hidden="true" />
              <span v-else class="icon" aria-hidden="true">📷</span>
              {{ ocrLoading ? t('books.upload.recognizing') : t('books.upload.pickPhoto') }}
            </button>
            <span v-if="selectedFileName" class="fn">{{ selectedFileName }}</span>
          </div>
          <div v-if="lastPreviewUrl" class="thumb">
            <img :src="lastPreviewUrl" :alt="t('books.upload.previewAlt')" />
          </div>
        </div>

        <p class="divider">{{ t('books.upload.orManual') }}</p>

        <div class="grid">
          <input v-model="form.title" :placeholder="t('books.upload.titlePlaceholder')" :disabled="loading" />
          <input v-model="form.author" :placeholder="t('books.upload.authorPlaceholder')" :disabled="loading" />
          <input v-model="form.isbn" :placeholder="t('books.upload.isbnPlaceholder')" :disabled="loading" />
          <input v-model.number="form.price" type="number" min="1" :placeholder="t('books.upload.pricePlaceholder')" :disabled="loading" />
        </div>
        <textarea
          v-model="form.description"
          :placeholder="t('books.upload.descriptionPlaceholder')"
          :disabled="loading"
        />
        <div class="grid">
          <select v-model="form.bookCondition" :disabled="loading">
            <option v-for="c in ['New', 'LikelyNew', 'Good', 'Fair', 'Poor', 'Bad']" :key="c" :value="c">
              {{ t(`books.upload.condition.${c}`) }}
            </option>
          </select>
          <input
            v-model="form.category"
            :placeholder="t('books.upload.categoryPlaceholder')"
            :disabled="loading"
          />
        </div>
        <div class="group">
          <p>{{ t('books.upload.deliveryMethods') }}</p>
          <label
            ><input
              type="checkbox"
              :disabled="loading"
              :checked="form.deliveryMethods.includes('Mail')"
              @change="toggleValue(form.deliveryMethods, 'Mail')"
            />
            {{ t('books.upload.delivery.Mail') }}</label
          >
          <label
            ><input
              type="checkbox"
              :disabled="loading"
              :checked="form.deliveryMethods.includes('FaceToFace')"
              @change="toggleValue(form.deliveryMethods, 'FaceToFace')"
            />
            {{ t('books.upload.delivery.FaceToFace') }}</label
          >
          <label
            ><input
              type="checkbox"
              :disabled="loading"
              :checked="form.deliveryMethods.includes('ConvenienceStore')"
              @change="toggleValue(form.deliveryMethods, 'ConvenienceStore')"
            />
            {{ t('books.upload.delivery.ConvenienceStore') }}</label
          >
        </div>
        <div class="group">
          <p>{{ t('books.upload.payMethods') }}</p>
          <label
            ><input
              type="checkbox"
              :disabled="loading"
              :checked="form.payMethods.includes('Cash')"
              @change="toggleValue(form.payMethods, 'Cash')"
            />
            {{ t('books.upload.pay.Cash') }}</label
          >
          <label
            ><input
              type="checkbox"
              :disabled="loading"
              :checked="form.payMethods.includes('BankTransfer')"
              @change="toggleValue(form.payMethods, 'BankTransfer')"
            />
            {{ t('books.upload.pay.BankTransfer') }}</label
          >
          <label
            ><input
              type="checkbox"
              :disabled="loading"
              :checked="form.payMethods.includes('Other')"
              @change="toggleValue(form.payMethods, 'Other')"
            />
            {{ t('books.upload.pay.Other') }}</label
          >
        </div>
      </div>
      <div class="footer">
        <button type="button" class="ghost" :disabled="loading || ocrLoading" @click="uiStore.closeBookUpload()">
          {{ t('books.upload.cancel') }}
        </button>
        <button type="button" class="primary" :disabled="loading || ocrLoading" @click="submit">
          {{ loading ? t('books.upload.submitting') : t('books.upload.submit') }}
        </button>
      </div>
    </section>
  </div>
</template>

<style scoped>
.overlay {
  position: fixed;
  inset: 0;
  background: rgba(0, 0, 0, 0.35);
  display: grid;
  place-items: center;
  z-index: 1200;
  padding: 12px;
}
.modal {
  width: min(820px, 100%);
  background: var(--surface);
  border-radius: 14px;
  border: 1px solid var(--border);
  max-height: 92vh;
  overflow: auto;
  box-shadow: 0 20px 50px rgba(0, 0, 0, 0.12);
}
.head {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 14px 16px;
  border-bottom: 1px solid var(--border);
  position: sticky;
  top: 0;
  background: var(--surface);
  z-index: 1;
}
.head h3 {
  font-weight: 800;
  font-size: 1.1rem;
  margin: 0;
  color: var(--text);
}
.x {
  border: 0;
  background: transparent;
  cursor: pointer;
  font-size: 1.2rem;
  line-height: 1;
  color: var(--text-muted);
  padding: 4px 8px;
  border-radius: 8px;
}
.x:hover {
  background: var(--surface-2);
  color: var(--text);
}
.body {
  padding: 16px;
  display: grid;
  gap: 12px;
}
.scan {
  border: 1px dashed var(--border-strong);
  border-radius: 12px;
  padding: 14px 14px 12px;
  background: var(--surface-2);
}
.scan-title {
  font-weight: 800;
  font-size: 0.95rem;
  margin: 0 0 0.4rem;
  color: var(--text);
}
.scan-desc {
  font-size: 0.86rem;
  line-height: 1.5;
  color: var(--text-2);
  margin: 0 0 0.75rem;
}
.scan-desc strong {
  color: var(--text);
}
.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  padding: 0;
  margin: -1px;
  overflow: hidden;
  clip: rect(0, 0, 0, 0);
  white-space: nowrap;
  border: 0;
}
.scan-row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 1rem;
}
.scan-btn {
  display: inline-flex;
  align-items: center;
  gap: 0.45rem;
  border: 1px solid var(--accent);
  background: var(--accent);
  color: var(--on-accent);
  border-radius: 999px;
  padding: 0.5rem 1.1rem;
  font-size: 0.9rem;
  font-weight: 700;
  cursor: pointer;
}
.scan-btn:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}
.icon {
  font-size: 1rem;
}
.fn {
  font-size: 0.82rem;
  color: var(--text-muted);
  max-width: 100%;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.thumb {
  margin-top: 10px;
  max-width: 200px;
  border-radius: 8px;
  overflow: hidden;
  border: 1px solid var(--border);
}
.thumb img {
  display: block;
  width: 100%;
  height: auto;
  vertical-align: middle;
}
.spin {
  width: 14px;
  height: 14px;
  border: 2px solid var(--surface-3);
  border-top-color: var(--text);
  border-radius: 50%;
  animation: sp 0.7s linear infinite;
}
@keyframes sp {
  to {
    transform: rotate(360deg);
  }
}
.divider {
  text-align: center;
  font-size: 0.8rem;
  color: var(--text-faint);
  margin: 0.1rem 0 0.2rem;
  position: relative;
}
.divider::before,
.divider::after {
  content: '';
  position: absolute;
  top: 50%;
  width: 38%;
  height: 1px;
  background: var(--surface-3);
}
.divider::before {
  left: 0;
}
.divider::after {
  right: 0;
}
.grid {
  display: grid;
  gap: 10px;
  grid-template-columns: 1fr 1fr;
}
input,
textarea,
select {
  border: 1px solid var(--border-strong);
  border-radius: 8px;
  padding: 10px;
  font: inherit;
}
textarea {
  min-height: 90px;
  resize: vertical;
  line-height: 1.55;
}
.group {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 12px;
}
.group p {
  font-weight: 700;
  margin-right: 6px;
  min-width: 4rem;
  font-size: 0.9rem;
}
.footer {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  padding: 0 16px 16px;
  position: sticky;
  bottom: 0;
  background: linear-gradient(180deg, transparent, var(--surface) 12px);
  padding-top: 8px;
}
.footer button {
  border-radius: 8px;
  padding: 9px 16px;
  cursor: pointer;
  border: 1px solid var(--border-strong);
  background: var(--surface);
  font-weight: 600;
}
.footer .primary {
  background: var(--accent);
  color: var(--on-accent);
  border-color: var(--accent);
}
@media (max-width: 720px) {
  .grid {
    grid-template-columns: 1fr;
  }
}
</style>
