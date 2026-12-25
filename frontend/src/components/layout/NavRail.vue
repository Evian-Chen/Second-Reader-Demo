<script setup lang="ts">
import UserAvatar from '@/components/UserAvatar.vue'
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import { useNavigation } from '@/composables/useNavigation'
import { useAuthStore } from '@/stores/auth'

/** 桌機：左側圖示列與帳號選單 */
const { t } = useI18n()
const route = useRoute()
const authStore = useAuthStore()
const { go, displayName, quickItems, logout } = useNavigation()

const showProfileMenu = ref(false)
const open = (path: string) => {
  showProfileMenu.value = false
  go(path)
}

watch(
  () => route.path,
  () => (showProfileMenu.value = false)
)
</script>

<template>
  <aside class="rail" :aria-label="t('nav.sidebar.title')">
    <button class="rail-brand" type="button" :title="t('common.appName')" @click="open('/posts')">
      <img src="/brand-icon.webp" :alt="t('common.appName')" />
    </button>

    <div class="rail-main">
      <button
        v-for="item in quickItems"
        :key="item.path"
        type="button"
        :class="['icon-btn', 'rail-btn', { active: item.active }]"
        :title="item.label"
        :aria-label="item.label"
        @click="open(item.path)"
      >
        <component :is="item.icon" class="icon" />
      </button>
    </div>

    <UserAvatar
      as="button"
      class="rail-avatar"
      :name="displayName"
      :image-id="authStore.userProfile?.avatarImageId"
      :title="displayName"
      :aria-label="displayName"
      :aria-expanded="showProfileMenu"
      @click="showProfileMenu = !showProfileMenu"
    />
  </aside>

  <div v-if="showProfileMenu" class="menu-backdrop" @click="showProfileMenu = false"></div>
  <div v-if="showProfileMenu" class="card account-menu">
    <p class="account-name">{{ displayName }}</p>
    <p class="faint">@{{ authStore.userProfile?.accountId || 'guest' }}</p>
    <button type="button" class="btn" @click="open('/me')">{{ t('nav.links.me') }}</button>
    <button type="button" class="btn" @click="open('/sales')">{{ t('nav.links.sales') }}</button>
    <button type="button" class="btn" @click="open('/orders')">{{ t('nav.links.orders') }}</button>
    <button v-if="authStore.isLoggedIn" type="button" class="btn btn-danger" @click="logout">{{ t('nav.actions.logout') }}</button>
    <button v-else type="button" class="btn btn-primary" @click="open('/login')">{{ t('nav.actions.login') }}</button>
  </div>
</template>

<style scoped>
.rail {
  position: fixed;
  inset: 0 auto 0 0;
  z-index: 1001;
  width: var(--rail-w);
  display: flex;
  flex-direction: column;
  align-items: center;
  padding: var(--space-2) 0 var(--space-4);
  overflow-y: auto;
  background: var(--surface);
  border-right: 1px solid var(--border);
}
.rail-brand {
  display: grid;
  place-items: center;
  width: var(--control);
  height: var(--control);
  padding: 0;
  border: 0;
  background: transparent;
  cursor: pointer;
  flex-shrink: 0;
}
.rail-brand img {
  height: 28px;
  width: auto;
}
/* logo 有一半是黑色，深色主題墊白底才看得到 */
:root[data-theme='dark'] .rail-brand img {
  padding: 2px;
  border-radius: var(--radius-sm);
  background: #fff;
}
.rail-main {
  flex: 1;
  display: flex;
  flex-direction: column;
  justify-content: center;
  gap: var(--space-2);
}
.rail-btn {
  border-radius: var(--radius);
}
.rail-btn.active {
  background: var(--surface-2);
  box-shadow: inset 0 0 0 1px var(--border-strong);
}
.rail-avatar {
  background: var(--accent);
  color: var(--on-accent);
}
.menu-backdrop {
  position: fixed;
  inset: 0;
  z-index: 1199;
}
.account-menu {
  position: fixed;
  left: calc(var(--rail-w) + var(--space-2));
  bottom: var(--space-4);
  z-index: 1200;
  width: 220px;
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
  box-shadow: 0 8px 24px var(--shadow-color);
}
.account-name {
  font-size: var(--fs-sm);
  font-weight: 700;
  overflow: hidden;
  white-space: nowrap;
  text-overflow: ellipsis;
}
@media (max-width: 768px) {
  .rail,
  .account-menu,
  .menu-backdrop {
    display: none;
  }
}
</style>
