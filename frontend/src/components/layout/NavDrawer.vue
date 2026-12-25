<script setup lang="ts">
import UserAvatar from '@/components/UserAvatar.vue'
import { XMarkIcon } from '@heroicons/vue/24/outline'
import { onBeforeUnmount, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import LanguageSwitcher from '@/components/LanguageSwitcher.vue'
import { useNavigation } from '@/composables/useNavigation'
import { isDemoMode } from '@/config/demoMode'
import { useAuthStore } from '@/stores/auth'

/** 手機：從右側滑出的選單 */
const open = defineModel<boolean>('open', { required: true })
const { t } = useI18n()
const authStore = useAuthStore()
const { go, displayName, quickItems, browseLinks, accountLinks, logout } = useNavigation()

const navigate = (path: string) => {
  open.value = false
  go(path)
}

const handleLogout = () => {
  open.value = false
  void logout()
}

// 選單開啟時背景不捲動
watch(open, (isOpen) => (document.body.style.overflow = isOpen ? 'hidden' : ''))
onBeforeUnmount(() => (document.body.style.overflow = ''))
</script>

<template>
  <div v-if="open" class="overlay drawer-overlay" @click="open = false"></div>
  <aside :class="['drawer', { open: open }]" :inert="!open">
    <div class="drawer-head">
      <strong>{{ t('nav.sidebar.title') }}</strong>
      <button class="icon-btn" type="button" :aria-label="t('nav.sidebar.close')" @click="open = false">
        <XMarkIcon class="icon" />
      </button>
    </div>

    <div class="drawer-body">
      <div class="row">
        <UserAvatar :name="displayName" :image-id="authStore.userProfile?.avatarImageId" />
        <div class="grow">
          <p class="account-name">{{ displayName }}</p>
          <p class="faint">@{{ authStore.userProfile?.accountId || (isDemoMode ? 'demo' : 'guest') }}</p>
        </div>
      </div>

      <p class="drawer-section">{{ t('nav.sidebar.quick') }}</p>
      <div class="drawer-quick">
        <button v-for="item in quickItems.slice(1)" :key="item.path" type="button" class="btn" @click="navigate(item.path)">
          <component :is="item.icon" class="icon-sm" />{{ item.label }}
        </button>
      </div>

      <p class="drawer-section">{{ t('nav.sidebar.account') }}</p>
      <button v-for="link in accountLinks" :key="link.path" type="button" class="drawer-link" @click="navigate(link.path)">
        {{ link.label }}
      </button>

      <p class="drawer-section">{{ t('nav.sidebar.browse') }}</p>
      <button v-for="link in browseLinks" :key="link.path" type="button" class="drawer-link" @click="navigate(link.path)">
        {{ link.label }}
      </button>

      <div class="drawer-footer stack">
        <LanguageSwitcher />
        <button v-if="authStore.isLoggedIn" type="button" class="btn btn-danger btn-block" @click="handleLogout">
          {{ t('nav.actions.logout') }}
        </button>
        <button v-else type="button" class="btn btn-primary btn-block" @click="navigate('/login')">
          {{ t('nav.actions.login') }}
        </button>
      </div>
    </div>
  </aside>
</template>

<style scoped>
.account-name {
  font-size: var(--fs-sm);
  font-weight: 700;
  overflow: hidden;
  white-space: nowrap;
  text-overflow: ellipsis;
}
.drawer-overlay {
  z-index: 1100;
}
.drawer {
  position: fixed;
  top: 0;
  right: 0;
  z-index: 1101;
  width: min(300px, 100vw);
  height: 100dvh;
  display: flex;
  flex-direction: column;
  background: var(--surface);
  transform: translateX(100%);
  visibility: hidden;
  transition:
    transform 0.25s,
    visibility 0.25s;
}
.drawer.open {
  transform: none;
  visibility: visible;
}
.drawer-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  height: var(--header-h);
  flex-shrink: 0;
  padding: 0 var(--space-4);
  border-bottom: 1px solid var(--border);
}
.drawer-body {
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  display: flex;
  flex-direction: column;
  padding: var(--space-4);
}
.drawer-section {
  margin: var(--space-4) 0 var(--space-2);
  color: var(--text-faint);
  font-size: var(--fs-xs);
  font-weight: 700;
}
.drawer-quick {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: var(--space-2);
}
.drawer-link {
  flex-shrink: 0;
  min-height: var(--control);
  padding: 0 var(--space-2);
  border: 0;
  border-radius: var(--radius-sm);
  background: none;
  text-align: left;
  cursor: pointer;
}
.drawer-link:hover {
  background: var(--surface-2);
}
.drawer-footer {
  margin-top: auto;
  padding-top: var(--space-5);
}
</style>
