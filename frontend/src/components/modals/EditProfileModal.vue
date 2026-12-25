<script setup lang="ts">
import { XMarkIcon } from '@heroicons/vue/24/outline'
import { reactive, watch, ref, computed, onBeforeUnmount, useTemplateRef } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { secondReaderService } from '@/services/secondReaderService'
import { isDemoMode } from '@/config/demoMode'
import { notify } from '@/utils/toast'
import { errorMessage } from '@/i18n/errors'
import { changed } from '@/queries/changes'
import { useI18n } from 'vue-i18n'
import UserAvatar from '@/components/UserAvatar.vue'
import ImageCropModal from '@/components/modals/ImageCropModal.vue'
import { AVATAR } from '@/utils/image'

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
  emailNotifications: true,
})

// 頭像：選好先預覽，按「儲存變更」才送出
const avatarInput = useTemplateRef<HTMLInputElement>('avatarInput')
const newAvatar = ref<{ blob: Blob; url: string } | null>(null)
const avatarRemoved = ref(false)
/** 選的原始檔；留著才能再次調整 */
const avatarSource = ref<File | null>(null)
const croppingAvatar = ref<File | null>(null)
const hasAvatar = computed(() => !!newAvatar.value || (!!authStore.userProfile?.avatarImageId && !avatarRemoved.value))
function resetAvatar(removed = false) {
  if (newAvatar.value) URL.revokeObjectURL(newAvatar.value.url)
  newAvatar.value = null
  avatarSource.value = null
  avatarRemoved.value = removed
}
onBeforeUnmount(() => resetAvatar())

function pickAvatar(ev: Event) {
  const input = ev.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (file) croppingAvatar.value = file
}
function applyAvatar(blob: Blob) {
  resetAvatar()
  newAvatar.value = { blob, url: URL.createObjectURL(blob) }
  avatarSource.value = croppingAvatar.value
  croppingAvatar.value = null
}

watch(
  () => props.open,
  (open) => {
    if (open) {
      form.accountId = authStore.userProfile?.accountId || ''
      form.displayName = authStore.userProfile?.userProfile?.displayName || ''
      form.bio = authStore.userProfile?.userProfile?.bio || ''
      form.instagram = authStore.userProfile?.instagramAccount || ''
      form.threads = authStore.userProfile?.threadsAccount || ''
      form.emailNotifications = authStore.userProfile?.emailNotifications ?? true
      resetAvatar()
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
      emailNotifications: form.emailNotifications,
      userProfile: {
        bio: form.bio,
        displayName: form.displayName,
      },
    })
    try {
      if (newAvatar.value) await secondReaderService.setAvatar(newAvatar.value.blob)
      else if (avatarRemoved.value) await secondReaderService.removeAvatar()
    } finally {
      // 即使頭像失敗，其他資料已經存好了
      await authStore.checkAuth()
    }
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
      <div v-if="!isDemoMode" class="row avatar-row">
        <span v-if="newAvatar" class="avatar avatar-lg"><img :src="newAvatar.url" :alt="t('profile.edit.avatarPreview')" /></span>
        <UserAvatar v-else size="lg" :name="form.displayName || form.accountId" :image-id="avatarRemoved ? null : authStore.userProfile?.avatarImageId" />
        <button type="button" class="btn btn-sm" :disabled="loading" @click="avatarInput?.click()">{{ t('profile.edit.avatarPick') }}</button>
        <button v-if="avatarSource" type="button" class="btn btn-sm" :disabled="loading" @click="croppingAvatar = avatarSource">{{ t('common.crop.action') }}</button>
        <button v-if="hasAvatar" type="button" class="btn btn-sm" :disabled="loading" @click="resetAvatar(true)">{{ t('profile.edit.avatarRemove') }}</button>
        <input ref="avatarInput" type="file" accept="image/*" hidden data-testid="avatar" @change="pickAvatar" />
      </div>
      <template v-if="isFirstSetup">
        <input v-model="form.accountId" class="input" :placeholder="t('profile.edit.accountId')" maxlength="30" />
        <p class="faint">{{ t('profile.edit.accountIdHint') }}</p>
      </template>
      <input v-model="form.displayName" class="input" :placeholder="t('profile.edit.displayName')" />
      <textarea v-model="form.bio" class="input" rows="3" :placeholder="t('profile.edit.bio')" maxlength="200" />
      <input v-model="form.instagram" class="input" placeholder="Instagram" />
      <input v-model="form.threads" class="input" placeholder="Threads" />
      <label v-if="!isDemoMode" class="check">
        <input v-model="form.emailNotifications" type="checkbox" />
        <span>{{ t('profile.edit.emailNotifications') }}<span class="faint hint">{{ t('profile.edit.emailNotificationsHint', { email: authStore.userProfile?.email ?? '' }) }}</span></span>
      </label>
      <div class="row end">
        <button type="button" class="btn" @click="emit('close')">{{ t('common.actions.cancel') }}</button>
        <button type="button" class="btn btn-primary" :disabled="loading" @click="submit">{{ loading ? t('profile.edit.saving') : t('profile.edit.save') }}</button>
      </div>
    </section>
    <ImageCropModal v-if="croppingAvatar" :source="croppingAvatar" :aspect="1" round :output="AVATAR" @close="croppingAvatar = null" @done="applyAvatar" />
  </div>
</template>

<style scoped>
.avatar-row { flex-wrap: wrap; }
.end { justify-content: flex-end; }
.check { display: flex; align-items: flex-start; gap: var(--space-2); font-size: var(--fs-sm); }
.hint { display: block; overflow-wrap: anywhere; }
</style>
