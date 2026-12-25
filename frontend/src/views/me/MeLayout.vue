<script setup lang="ts">
import UserAvatar from '@/components/UserAvatar.vue'
import { useQuery } from '@tanstack/vue-query'
import { computed, ref } from 'vue'
import { publicUser } from '@/queries/options'
import { RouterLink, RouterView, useRoute } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import EditProfileModal from '@/components/modals/EditProfileModal.vue'
import { useI18n } from 'vue-i18n'

const authStore = useAuthStore()
const { t } = useI18n()
const route = useRoute()
const me = computed(() => authStore.userProfile)
const showEditProfileModal = ref(false)

/** 還沒載入或載入失敗時，畫面顯示「–」 */
const { data: stats } = useQuery(computed(() => publicUser(me.value?.accountId ?? '')))

const tabClass = (names: string | string[]) => {
  const n = Array.isArray(names) ? names : [names]
  return {
    'tab': true,
    'active': n.includes(String(route.name)),
  }
}
</script>

<template>
  <section class="page">
    <div class="card profile-head">
      <UserAvatar size="lg" :name="me?.userProfile?.displayName || me?.accountId || ''" :image-id="me?.avatarImageId" />
      <div class="grow">
        <h1>{{ me?.userProfile?.displayName || me?.accountId || t('me.defaultName') }}</h1>
        <p class="faint">@{{ me?.accountId }}</p>
        <p class="bio">{{ me?.userProfile?.bio || t('me.defaultBio') }}</p>
        <div class="row">
          <RouterLink class="btn btn-text btn-stat" to="/me">{{ t('profile.stats.posts', { n: stats?.postCount ?? '–' }, stats?.postCount ?? 2) }}</RouterLink>
          <RouterLink class="btn btn-text btn-stat" to="/me/followers">{{ t('profile.stats.followers', { n: stats?.followerCount ?? '–' }, stats?.followerCount ?? 2) }}</RouterLink>
          <RouterLink class="btn btn-text btn-stat" to="/me/following">{{ t('profile.stats.following', { n: stats?.followingCount ?? '–' }) }}</RouterLink>
        </div>
      </div>
      <button class="btn btn-sm" type="button" @click="showEditProfileModal = true">{{ t('me.editProfile') }}</button>
    </div>
    <nav class="tabs" :aria-label="t('me.tabsLabel')">
      <RouterLink :class="tabClass('me-posts')" to="/me" end>{{ t('me.tabs.posts') }}</RouterLink>
      <RouterLink :class="tabClass('me-books')" to="/me/books">{{ t('me.tabs.books') }}</RouterLink>
      <RouterLink :class="tabClass('me-saved-posts')" to="/me/saved-posts">{{ t('me.tabs.savedPosts') }}</RouterLink>
      <RouterLink :class="tabClass('me-saved-books')" to="/me/saved-books">{{ t('me.tabs.savedBooks') }}</RouterLink>
    </nav>
    <RouterView />
    <EditProfileModal :open="showEditProfileModal" @close="showEditProfileModal = false" />
  </section>
</template>

<style scoped>
.profile-head {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  gap: var(--space-4);
}
.profile-head .grow {
  flex-basis: 200px;
}
.bio {
  margin: var(--space-2) 0;
  font-size: var(--fs-sm);
}
</style>
