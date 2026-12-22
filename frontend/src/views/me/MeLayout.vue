<script setup lang="ts">
import { UserIcon } from '@heroicons/vue/24/outline'
import { computed, ref, watch } from 'vue'
import { secondReaderService } from '@/services/secondReaderService'
import { isDemoMode } from '@/config/demoMode'
import { demoProfileFollowStats } from '@/data/demoMocks'
import { useDemoDataStore } from '@/stores/demoData'
import { RouterLink, RouterView, useRoute } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import EditProfileModal from '@/components/modals/EditProfileModal.vue'
import { useI18n } from 'vue-i18n'

const authStore = useAuthStore()
const { t } = useI18n()
const route = useRoute()
const me = computed(() => authStore.userProfile)
const showEditProfileModal = ref(false)

const demoData = useDemoDataStore()
/** null = 還沒載入或載入失敗，畫面顯示「–」 */
const stats = ref<{ posts: number; followers: number; following: number } | null>(null)

// 換分頁時重新讀取，刪文 / 追蹤後數字才會跟上
watch(
  [() => me.value?.accountId, () => route.name],
  async ([accountId]) => {
    if (!accountId) return
    if (isDemoMode) {
      stats.value = {
        posts: demoData.posts.filter((p) => p.accountId === accountId).length,
        followers: demoProfileFollowStats[accountId]?.followers ?? 0,
        following: demoProfileFollowStats[accountId]?.following ?? 0,
      }
      return
    }
    try {
      const { data } = await secondReaderService.getUserByAccountId(accountId)
      stats.value = { posts: data.postCount, followers: data.followerCount, following: data.followingCount }
    } catch {
      stats.value = null
    }
  },
  { immediate: true }
)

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
      <div class="avatar avatar-lg"><UserIcon class="icon" /></div>
      <div class="grow">
        <h1>{{ me?.userProfile?.displayName || me?.accountId || t('me.defaultName') }}</h1>
        <p class="faint">@{{ me?.accountId }}</p>
        <p class="bio">{{ me?.userProfile?.bio || t('me.defaultBio') }}</p>
        <div class="row">
          <RouterLink class="btn btn-text btn-stat" to="/me">{{ t('profile.stats.posts', { n: stats?.posts ?? '–' }) }}</RouterLink>
          <RouterLink class="btn btn-text btn-stat" to="/me/followers">{{ t('profile.stats.followers', { n: stats?.followers ?? '–' }) }}</RouterLink>
          <RouterLink class="btn btn-text btn-stat" to="/me/following">{{ t('profile.stats.following', { n: stats?.following ?? '–' }) }}</RouterLink>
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
