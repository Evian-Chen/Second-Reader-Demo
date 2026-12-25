<script setup lang="ts">
import { XMarkIcon } from '@heroicons/vue/24/outline'
import { reactive, watch, ref, computed } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { secondReaderService } from '@/services/secondReaderService'
import { isDemoMode } from '@/config/demoMode'
import { notify } from '@/utils/toast'
import { errorMessage } from '@/i18n/errors'
import { changed } from '@/queries/changes'
import { useI18n } from 'vue-i18n'

const props = defineProps<{ open: boolean }>()
const emit = defineEmits<{ (e: 'close'): void; (e: 'updated'): void }>()

const authStore = useAuthStore()
const { t } = useI18n()
const loading = ref(false)
/** 首次設定個人資料：可保留系統產生的 AccountId，或改成自己的；完成後鎖定不可再改 */
const isFirstSetup = computed(() => !isDemoMode && !authStore.userProfile?.userProfile)
const ACCOUNT_ID_PATTERN = /^[a-z0-9_.]{3,30}$/
const form = reactive({
  accountId: '',
  displayName: '',
  bio: '',
  instagram: '',
  threads: '',
})

watch(
  () => props.open,
  (open) => {
    if (open) {
      form.accountId = authStore.userProfile?.accountId || ''
      form.displayName = authStore.userProfile?.userProfile?.displayName || ''
      form.bio = authStore.userProfile?.userProfile?.bio || ''
      form.instagram = authStore.userProfile?.instagramAccount || ''
      form.threads = authStore.userProfile?.threadsAccount || ''
    }
  }
)

const submit = async () => {
  const me = authStore.userProfile
  if (!me) return
  if (isDemoMode) {
    if (!me.userProfile) {
      me.userProfile = { displayName: form.displayName, bio: form.bio }
    } else {
      me.userProfile.displayName = form.displayName
      me.userProfile.bio = form.bio
    }
    me.instagramAccount = form.instagram
    me.threadsAccount = form.threads
    emit('updated')
    emit('close')
    return
  }
  const accountId = isFirstSetup.value ? form.accountId.trim().toLowerCase() : me.accountId
  if (isFirstSetup.value && !ACCOUNT_ID_PATTERN.test(accountId)) {
    notify.warning(t('profile.edit.accountIdInvalid'))
    return
  }
  loading.value = true
  try {
    await secondReaderService.updateMe({
      accountId,
      instagramAccount: form.instagram,
      threadsAccount: form.threads,
      userProfile: {
        bio: form.bio,
        displayName: form.displayName,
      },
    })
    await authStore.checkAuth()
    void changed.profile()
    emit('updated')
    emit('close')
  } catch (e) {
    notify.error(errorMessage(e, 'profile.edit.saveFailed'))
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div v-if="open" class="overlay" @click.self="emit('close')">
    <section class="card dialog stack">
      <div class="page-head">
        <h2>{{ t('profile.edit.title') }}</h2>
        <button type="button" class="icon-btn" :aria-label="t('common.actions.close')" @click="emit('close')"><XMarkIcon class="icon" /></button>
      </div>
      <template v-if="isFirstSetup">
        <input v-model="form.accountId" class="input" :placeholder="t('profile.edit.accountId')" maxlength="30" />
        <p class="faint">{{ t('profile.edit.accountIdHint') }}</p>
      </template>
      <input v-model="form.displayName" class="input" :placeholder="t('profile.edit.displayName')" />
      <textarea v-model="form.bio" class="input" rows="3" :placeholder="t('profile.edit.bio')" maxlength="200" />
      <input v-model="form.instagram" class="input" placeholder="Instagram" />
      <input v-model="form.threads" class="input" placeholder="Threads" />
      <div class="row end">
        <button type="button" class="btn" @click="emit('close')">{{ t('common.actions.cancel') }}</button>
        <button type="button" class="btn btn-primary" :disabled="loading" @click="submit">{{ loading ? t('profile.edit.saving') : t('profile.edit.save') }}</button>
      </div>
    </section>
  </div>
</template>

<style scoped>
.end { justify-content: flex-end; }
</style>
