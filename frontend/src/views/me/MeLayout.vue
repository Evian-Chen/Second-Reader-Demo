<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, RouterView, useRoute } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import EditProfileModal from '@/components/modals/EditProfileModal.vue'
import { useI18n } from 'vue-i18n'

const authStore = useAuthStore()
const { t } = useI18n()
const route = useRoute()
const me = computed(() => authStore.userProfile)
const showEditProfileModal = ref(false)

const tabClass = (names: string | string[]) => {
  const n = Array.isArray(names) ? names : [names]
  return {
    'tab-link': true,
    'tab-link-active': n.includes(String(route.name)),
  }
}
</script>

<template>
  <section class="page">
    <div class="profile-head">
      <div class="avatar">👤</div>
      <div>
        <h1>{{ me?.userProfile?.displayName || me?.accountId || t('me.defaultName') }}</h1>
        <p class="account">@{{ me?.accountId }}</p>
        <p class="bio">{{ me?.userProfile?.bio || t('me.defaultBio') }}</p>
        <p class="stats">{{ t('me.stats', { posts: 2, followers: 4, following: 2 }) }}</p>
      </div>
      <button class="edit-btn" type="button" @click="showEditProfileModal = true">{{ t('me.editProfile') }}</button>
    </div>
    <nav class="tabs" :aria-label="t('me.tabsLabel')">
      <RouterLink :class="tabClass('me-posts')" to="/me" end>{{ t('me.tabs.posts') }}</RouterLink>
      <RouterLink :class="tabClass('me-books')" to="/me/books">{{ t('me.tabs.books') }}</RouterLink>
      <RouterLink :class="tabClass('me-saved-posts')" to="/me/saved-posts">{{ t('me.tabs.savedPosts') }}</RouterLink>
      <RouterLink :class="tabClass('me-saved-books')" to="/me/saved-books">{{ t('me.tabs.savedBooks') }}</RouterLink>
    </nav>
    <div class="me-tab-panel">
      <RouterView />
    </div>
    <EditProfileModal :open="showEditProfileModal" @close="showEditProfileModal = false" />
  </section>
</template>

<style scoped>
.page { padding: 1rem; }
.profile-head { display: grid; grid-template-columns: 80px 1fr auto; gap: 16px; align-items: start; background: var(--surface); border: 1px solid var(--border); border-radius: 12px; padding: 16px; }
.avatar { width: 80px; height: 80px; border-radius: 999px; background: var(--surface-3); display: grid; place-items: center; font-size: 28px; }
h1 { font-size: 28px; font-weight: 700; }
.account { color: var(--text-muted); }
.bio { margin-top: 8px; }
.stats { margin-top: 10px; font-weight: 600; }
.edit-btn { border: 1px solid var(--border-strong); background: var(--surface); border-radius: 10px; padding: 10px 12px; cursor: pointer; }
.tabs { margin-top: 12px; display: grid; grid-template-columns: repeat(4, 1fr); gap: 8px; }
.tab-link { border: 1px solid var(--border-strong); background: var(--surface); border-radius: 8px; padding: 10px 12px; text-align: center; color: var(--text); font: inherit; cursor: pointer; }
.tab-link:hover { border-color: var(--text-faint); }
.tab-link-active { border-color: var(--accent); font-weight: 700; }
.me-tab-panel { margin-top: 14px; min-height: 120px; }
@media (max-width: 900px) {
  .profile-head { grid-template-columns: 1fr; }
  .tabs { grid-template-columns: 1fr 1fr; }
}
</style>
