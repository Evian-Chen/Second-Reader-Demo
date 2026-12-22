<script setup lang="ts">
import LanguageSwitcher from '@/components/LanguageSwitcher.vue'
import ThemeToggle from '@/components/ThemeToggle.vue'
import { isDemoMode } from '@/config/demoMode'
import { useAuthStore } from '@/stores/auth'
import {
  Bars3Icon,
  BellIcon,
  MagnifyingGlassIcon,
  PencilSquareIcon,
  ShoppingCartIcon,
  SquaresPlusIcon,
  XMarkIcon,
} from '@heroicons/vue/24/outline'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'

const { t, te } = useI18n()
const authStore = useAuthStore()
const router = useRouter()
const route = useRoute()

const isSidebarOpen = ref(false)
const showProfileMenu = ref(false)
const navSearch = ref('')
const submitSearch = () => {
  const text = navSearch.value.trim()
  if (!text) return
  void router.push({ path: '/search', query: { q: text, tab: 'posts' } })
  closeSidebar()
}

const navLinks = computed(() => {
  // 有兩個 '/'：一個只做 redirect，要找有子路由的那個
  const mainRoute = router.options.routes.find((r) => r.path === '/' && r.children)
  if (!mainRoute?.children) return []
  return mainRoute.children
    .filter((route) => route.meta?.showInNav)
    .filter(
      (route) => isDemoMode || !route.meta?.requiresAuth || authStore.isLoggedIn
    )
    .map((route) => ({
      name: (route.meta?.title as string) || route.name,
      path: route.path === '' ? '/' : `/${route.path}`,
    }))
})

const toggleSidebar = () => {
  isSidebarOpen.value = !isSidebarOpen.value
}

const closeSidebar = () => {
  isSidebarOpen.value = false
}

const navigateTo = (path: string) => {
  router.push(path)
  closeSidebar()
  showProfileMenu.value = false
}

const handleLogout = async () => {
  closeSidebar()
  await authStore.logout()
  void router.push('/login')
}

const displayName = computed(() => {
  return authStore.userProfile?.userProfile?.displayName || authStore.userProfile?.accountId || 'User'
})

const marketTabs = computed(() => [
  { label: t('nav.tabs.posts'), path: '/posts' },
  { label: t('nav.tabs.books'), path: '/books' },
])

const requireLoginThen = (path: string) => {
  if (!isDemoMode && !authStore.isLoggedIn) return navigateTo('/login')
  navigateTo(path)
}
const openPostPage = () => requireLoginThen('/posts/new')
const openUploadPage = () => requireLoginThen('/books/new')
const openNotificationsPage = () => requireLoginThen('/notifications')
const openSearchPage = () => navigateTo('/search')

const navKeyByPath: Record<string, string> = {
  '/books': 'nav.links.books',
  '/posts': 'nav.links.posts',
  '/cart': 'nav.links.cart',
  '/me': 'nav.links.me',
  '/orders': 'nav.links.orders',
  '/sales': 'nav.links.sales',
  '/notifications': 'nav.links.notifications',
}

const translateLink = (path: string, fallback: string | symbol | undefined) => {
  const key = navKeyByPath[path]
  return key && te(key) ? t(key) : String(fallback ?? '')
}

const navLinksDisplay = computed(() =>
  navLinks.value.map((l) => ({
    ...l,
    label: translateLink(l.path, l.name),
  }))
)

const browseOrder = ['/posts', '/books', '/cart', '/notifications'] as const
const accountOrder = ['/me', '/sales', '/orders'] as const

const sidebarBrowseLinks = computed(() => {
  const map = new Map(navLinksDisplay.value.map((l) => [l.path, l] as const))
  return browseOrder.map((p) => map.get(p)).filter((x): x is NonNullable<typeof x> => Boolean(x))
})
const sidebarAccountLinks = computed(() => {
  const map = new Map(navLinksDisplay.value.map((l) => [l.path, l] as const))
  return accountOrder.map((p) => map.get(p)).filter((x): x is NonNullable<typeof x> => Boolean(x))
})

const goCart = () => navigateTo('/cart')

const railItems = computed(() => [
  { label: t('nav.searchLabel'), icon: MagnifyingGlassIcon, active: route.path.startsWith('/search'), go: openSearchPage },
  { label: t('nav.actions.publishPost'), icon: PencilSquareIcon, active: route.path === '/posts/new', go: openPostPage },
  { label: t('nav.actions.listBook'), icon: SquaresPlusIcon, active: route.path === '/books/new', go: openUploadPage },
  { label: t('nav.actions.cart'), icon: ShoppingCartIcon, active: route.path.startsWith('/cart'), go: goCart },
  { label: t('nav.actions.notifications'), icon: BellIcon, active: route.path.startsWith('/notifications'), go: openNotificationsPage },
])

watch(
  () => route.path,
  () => (showProfileMenu.value = false)
)

watch(
  isSidebarOpen,
  (open) => {
    if (typeof document === 'undefined') return
    document.body.style.overflow = open ? 'hidden' : ''
    if (open) showProfileMenu.value = false
  },
  { immediate: true }
)

onBeforeUnmount(() => {
  if (typeof document !== 'undefined') document.body.style.overflow = ''
})
</script>

<template>
  <!-- 桌機：左側圖示列 -->
  <aside class="rail" :aria-label="t('nav.sidebar.title')">
    <button class="rail-brand" type="button" :title="t('common.appName')" @click="navigateTo('/posts')">
      <img src="/brand-icon.webp" :alt="t('common.appName')" />
    </button>

    <div class="rail-main">
      <button
        v-for="item in railItems"
        :key="item.label"
        type="button"
        :class="['icon-btn', 'rail-btn', { active: item.active }]"
        :title="item.label"
        :aria-label="item.label"
        @click="item.go()"
      >
        <component :is="item.icon" class="icon" />
      </button>
    </div>

    <button
      class="avatar rail-avatar"
      type="button"
      :title="displayName"
      :aria-label="displayName"
      :aria-expanded="showProfileMenu"
      @click="showProfileMenu = !showProfileMenu"
    >
      {{ displayName.slice(0, 1) }}
    </button>
  </aside>

  <div v-if="showProfileMenu" class="menu-backdrop" @click="showProfileMenu = false"></div>
  <div v-if="showProfileMenu" class="card account-menu">
    <p class="account-name">{{ displayName }}</p>
    <p class="faint">@{{ authStore.userProfile?.accountId || 'guest' }}</p>
    <button type="button" class="btn" @click="navigateTo('/me')">{{ t('nav.links.me') }}</button>
    <button type="button" class="btn" @click="navigateTo('/sales')">{{ t('nav.links.sales') }}</button>
    <button type="button" class="btn" @click="navigateTo('/orders')">{{ t('nav.links.orders') }}</button>
    <button v-if="authStore.isLoggedIn" type="button" class="btn btn-danger" @click="handleLogout">{{ t('nav.actions.logout') }}</button>
    <button v-else type="button" class="btn btn-primary" @click="navigateTo('/login')">{{ t('nav.actions.login') }}</button>
  </div>

  <!-- 頂部列：主題按鈕固定在右上角 -->
  <header class="app-header">
    <div class="header-row">
      <button class="header-logo mobile-only" type="button" @click="navigateTo('/posts')">
        <img src="/brand-icon.webp" :alt="t('common.appName')" />
      </button>

      <form class="search-box mobile-only" role="search" @submit.prevent="submitSearch">
        <MagnifyingGlassIcon class="icon-sm" />
        <input
          v-model="navSearch"
          class="input input-pill"
          type="search"
          :placeholder="t('nav.searchLabel')"
          :aria-label="t('nav.searchLabel')"
          maxlength="50"
        />
      </form>

      <nav class="market-tabs">
        <button
          v-for="tab in marketTabs"
          :key="tab.path"
          type="button"
          :class="['tab', { active: route.path.startsWith(tab.path) }]"
          @click="navigateTo(tab.path)"
        >
          {{ tab.label }}
        </button>
      </nav>

      <div class="header-actions">
        <LanguageSwitcher class="desktop-only" />
        <button class="icon-btn mobile-only" type="button" :aria-label="t('nav.sidebar.title')" @click="toggleSidebar">
          <Bars3Icon class="icon" />
        </button>
        <ThemeToggle />
      </div>
    </div>
  </header>

  <!-- 手機：抽屜選單 -->
  <div v-if="isSidebarOpen" class="overlay drawer-overlay" @click="closeSidebar"></div>
  <aside :class="['drawer', { open: isSidebarOpen }]" :inert="!isSidebarOpen">
    <div class="drawer-head">
      <strong>{{ t('nav.sidebar.title') }}</strong>
      <button class="icon-btn" type="button" :aria-label="t('nav.sidebar.close')" @click="closeSidebar">
        <XMarkIcon class="icon" />
      </button>
    </div>

    <div class="drawer-body">
      <div class="row">
        <span class="avatar">{{ displayName.slice(0, 1) }}</span>
        <div class="grow">
          <p class="account-name">{{ displayName }}</p>
          <p class="faint">@{{ authStore.userProfile?.accountId || (isDemoMode ? 'demo' : 'guest') }}</p>
        </div>
      </div>

      <p class="drawer-section">{{ t('nav.sidebar.quick') }}</p>
      <div class="drawer-quick">
        <button v-for="item in railItems.slice(1)" :key="item.label" type="button" class="btn" @click="item.go()">
          <component :is="item.icon" class="icon-sm" />{{ item.label }}
        </button>
      </div>

      <p class="drawer-section">{{ t('nav.sidebar.account') }}</p>
      <button v-for="link in sidebarAccountLinks" :key="link.path" type="button" class="drawer-link" @click="navigateTo(link.path)">
        {{ link.label }}
      </button>

      <p class="drawer-section">{{ t('nav.sidebar.browse') }}</p>
      <button v-for="link in sidebarBrowseLinks" :key="link.path" type="button" class="drawer-link" @click="navigateTo(link.path)">
        {{ link.label }}
      </button>

      <div class="drawer-footer stack">
        <LanguageSwitcher />
        <button v-if="authStore.isLoggedIn" type="button" class="btn btn-danger btn-block" @click="handleLogout">
          {{ t('nav.actions.logout') }}
        </button>
        <button v-else type="button" class="btn btn-primary btn-block" @click="navigateTo('/login')">
          {{ t('nav.actions.login') }}
        </button>
      </div>
    </div>
  </aside>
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
.rail-brand,
.header-logo {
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
.rail-brand img,
.header-logo img {
  height: 28px;
  width: auto;
}
/* logo 有一半是黑色，深色主題墊白底才看得到 */
:root[data-theme='dark'] .rail-brand img,
:root[data-theme='dark'] .header-logo img {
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

.app-header {
  position: sticky;
  top: 0;
  z-index: 1000;
  padding-left: var(--rail-w);
  background: var(--surface);
  border-bottom: 1px solid var(--border);
}
.header-row {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: var(--space-2);
  height: var(--header-h);
  padding: 0 var(--space-4);
}
.market-tabs {
  position: absolute;
  left: 50%;
  transform: translateX(-50%);
  display: flex;
  width: 320px;
  height: 100%;
}
.header-actions {
  display: flex;
  align-items: center;
  gap: var(--space-2);
}
.mobile-only {
  display: none;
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

@media (max-width: 768px) {
  .rail,
  .account-menu,
  .menu-backdrop,
  .desktop-only {
    display: none;
  }
  .mobile-only {
    display: grid;
  }
  form.mobile-only {
    display: block;
  }
  .header-row {
    flex-wrap: wrap;
    height: auto;
    padding: var(--space-2) var(--space-4) 0;
    row-gap: var(--space-1);
  }
  .header-actions {
    gap: 0;
  }
  .market-tabs {
    position: static;
    transform: none;
    order: 1;
    width: 100%;
    height: var(--control);
  }
}
</style>
