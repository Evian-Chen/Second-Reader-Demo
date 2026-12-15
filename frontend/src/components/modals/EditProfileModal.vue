<script setup lang="ts">
import { reactive, watch, ref, computed } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { secondReaderService } from '@/services/secondReaderService'
import { isDemoMode } from '@/config/demoMode'
import { notify } from '@/utils/toast'
import { errorMessage } from '@/i18n/errors'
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
    <section class="modal">
      <div class="head">
        <h3>{{ t('profile.edit.title') }}</h3>
        <button :aria-label="t('common.actions.close')" @click="emit('close')">✕</button>
      </div>
      <div class="body">
        <template v-if="isFirstSetup">
          <input v-model="form.accountId" :placeholder="t('profile.edit.accountId')" maxlength="30" />
          <p class="hint">{{ t('profile.edit.accountIdHint') }}</p>
        </template>
        <input v-model="form.displayName" :placeholder="t('profile.edit.displayName')" />
        <textarea v-model="form.bio" :placeholder="t('profile.edit.bio')" maxlength="200" />
        <input v-model="form.instagram" placeholder="Instagram" />
        <input v-model="form.threads" placeholder="Threads" />
      </div>
      <div class="footer">
        <button class="ghost" @click="emit('close')">{{ t('common.actions.cancel') }}</button>
        <button class="primary" :disabled="loading" @click="submit">{{ loading ? t('profile.edit.saving') : t('profile.edit.save') }}</button>
      </div>
    </section>
  </div>
</template>

<style scoped>
.overlay { position: fixed; inset: 0; background: rgba(0, 0, 0, 0.35); display: grid; place-items: center; z-index: 1200; }
.modal { width: min(760px, 94vw); background: var(--surface); border-radius: 14px; border: 1px solid var(--border); }
.head { display: flex; justify-content: space-between; align-items: center; padding: 14px 16px; border-bottom: 1px solid var(--border); }
.head h3 { font-weight: 700; }
.head button { border: 0; background: transparent; cursor: pointer; }
.body { display: grid; gap: 10px; padding: 16px; }
input, textarea { border: 1px solid var(--border-strong); border-radius: 8px; padding: 10px; font: inherit; }
textarea { min-height: 90px; resize: vertical; }
.hint { font-size: 12px; color: var(--text-muted); margin: -4px 0 0; }
.footer { display: flex; justify-content: flex-end; gap: 8px; padding: 0 16px 16px; }
.footer button { border-radius: 8px; padding: 9px 14px; cursor: pointer; border: 1px solid var(--border-strong); background: var(--surface); }
.footer .primary { background: var(--accent); color: var(--on-accent); border-color: var(--accent); }
</style>
