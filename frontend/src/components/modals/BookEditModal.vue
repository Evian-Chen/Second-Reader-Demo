<script setup lang="ts">
import { XMarkIcon } from '@heroicons/vue/24/outline'
import { reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { secondReaderService } from '@/services/secondReaderService'
import type { UpdateUserBookPayload } from '@/api/types/secondReader'
import BookPhotoPicker from '@/components/book/BookPhotoPicker.vue'
import { useBookPhotos } from '@/composables/useBookPhotos'
import { isDemoMode } from '@/config/demoMode'
import { demoBlocked } from '@/utils/demo'
import { errorMessage } from '@/i18n/errors'
import { notify } from '@/utils/toast'
import { deliveryMethodOptions, payMethodOptions } from '@/utils/orderDisplay'

const props = defineProps<{ open: boolean; userBookId: string }>()
const emit = defineEmits<{ close: []; saved: [] }>()
const { t } = useI18n()

const CONDITIONS = ['New', 'LikelyNew', 'Good', 'Fair', 'Poor', 'Bad'] as const
const STATUSES = ['Listed', 'Drafted', 'Delisted'] as const

const form = reactive<UpdateUserBookPayload>({
  bookCondition: 'Good',
  sellerPayMethods: [],
  sellerDeliveryMethods: [],
  price: 0,
  userBookStatus: 'Listed',
})
const loading = ref(false)
const ready = ref(false)
const photos = useBookPhotos()

watch(
  () => props.open,
  async (open) => {
    if (!open) return
    ready.value = false
    photos.reset()
    if (isDemoMode) {
      Object.assign(form, { bookCondition: 'Good', sellerPayMethods: ['Cash'], sellerDeliveryMethods: ['FaceToFace'], price: 100, userBookStatus: 'Listed' })
      ready.value = true
      return
    }
    try {
      const { data } = await secondReaderService.getBookById(props.userBookId)
      Object.assign(form, {
        bookCondition: data.bookCondition,
        sellerPayMethods: [...data.sellerPayMethods],
        sellerDeliveryMethods: [...data.sellerDeliveryMethods],
        price: data.price,
        userBookStatus: data.userBookStatus,
      })
      photos.reset(data.photoIds)
      ready.value = true
    } catch (err) {
      notify.error(errorMessage(err, 'books.owner.failed'))
      emit('close')
    }
  },
  { immediate: true }
)

async function submit() {
  if (!form.sellerPayMethods.length || !form.sellerDeliveryMethods.length) {
    notify.warning(t('books.owner.methodsRequired'))
    return
  }
  if (!Number.isInteger(form.price) || form.price < 0 || form.price > 1_000_000) {
    notify.warning(t('books.owner.priceInvalid'))
    return
  }
  if (demoBlocked()) {
    emit('close')
    return
  }
  loading.value = true
  try {
    await secondReaderService.updateBook(props.userBookId, { ...form })
    await photos.save(props.userBookId)
    notify.success(t('books.owner.saved'))
    emit('saved')
    emit('close')
  } catch (err) {
    notify.error(errorMessage(err, 'books.owner.failed'))
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="overlay" @click.self="emit('close')">
      <form class="card dialog stack" @submit.prevent="submit">
        <div class="page-head">
          <h2>{{ t('books.owner.editTitle') }}</h2>
          <button type="button" class="icon-btn" :aria-label="t('common.actions.close')" @click="emit('close')"><XMarkIcon class="icon" /></button>
        </div>
        <p v-if="!ready" class="state">{{ t('common.state.loading') }}</p>
        <template v-else>
          <label class="field">{{ t('books.owner.price') }}
            <input v-model.number="form.price" class="input" type="number" min="0" max="1000000" step="1" required />
          </label>
          <label class="field">{{ t('books.owner.condition') }}
            <select v-model="form.bookCondition" class="input">
              <option v-for="c in CONDITIONS" :key="c" :value="c">{{ t(`books.condition.${c}`) }}</option>
            </select>
          </label>
          <label class="field">{{ t('books.owner.status') }}
            <select v-model="form.userBookStatus" class="input">
              <option v-for="s in STATUSES" :key="s" :value="s">{{ t(`books.status.${s}`) }}</option>
            </select>
          </label>
          <BookPhotoPicker :editor="photos" :disabled="loading" />
          <fieldset class="group">
            <legend>{{ t('books.upload.deliveryMethods') }}</legend>
            <label v-for="o in deliveryMethodOptions" :key="o.value">
              <input v-model="form.sellerDeliveryMethods" type="checkbox" :value="o.value" />{{ o.label }}
            </label>
          </fieldset>
          <fieldset class="group">
            <legend>{{ t('books.upload.payMethods') }}</legend>
            <label v-for="o in payMethodOptions" :key="o.value">
              <input v-model="form.sellerPayMethods" type="checkbox" :value="o.value" />{{ o.label }}
            </label>
          </fieldset>
        </template>
        <div class="row end">
          <button type="button" class="btn" @click="emit('close')">{{ t('common.actions.cancel') }}</button>
          <button type="submit" class="btn btn-primary" :disabled="!ready || loading">{{ t('common.actions.save') }}</button>
        </div>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.group {
  display: flex;
  flex-wrap: wrap;
  gap: var(--space-2) var(--space-4);
  border: 0;
  padding: 0;
  font-size: var(--fs-sm);
}
.group legend {
  margin-bottom: var(--space-1);
  font-weight: 600;
}
.group label {
  display: inline-flex;
  align-items: center;
  gap: var(--space-1);
  min-height: var(--control-sm);
}
.end {
  justify-content: flex-end;
}
</style>
