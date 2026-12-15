<script setup lang="ts">
import LanguageSwitcher from '@/components/LanguageSwitcher.vue'
import ThemeToggle from '@/components/ThemeToggle.vue'
import { isDemoMode } from '@/config/demoMode'
import { useAuthStore } from '@/stores/auth'
import {
  BellIcon,
  MagnifyingGlassIcon,
  PencilSquareIcon,
  ShoppingCartIcon,
  SquaresPlusIcon,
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
  const mainRoute = router.options.routes.find((r) => r.path === '/')
  if (!mainRoute || !mainRoute.children) return []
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
  <aside :class="['rail', 'desktop-only', { expanded: showProfileMenu }]" :aria-label="t('nav.sidebar.title')">
    <button class="rail-brand" type="button" :title="t('common.appName')" @click="navigateTo('/posts')">
      <img class="brand-img brand-img-icon" src="/brand-icon.webp" :alt="t('common.appName')" />
      <img class="brand-img brand-img-logo" src="/brand-logo.webp" :alt="t('common.appName')" />
    </button>

    <div class="rail-main">
      <button
        :class="['rail-btn', { active: route.path.startsWith('/search') }]"
        type="button"
        :title="t('nav.searchLabel')"
        :aria-label="t('nav.searchLabel')"
        @click="openSearchPage"
      >
        <MagnifyingGlassIcon class="rail-icon" />
        <span class="rail-label">{{ t('nav.searchLabel') }}</span>
      </button>
      <button :class="['rail-btn', { active: route.path === '/posts/new' }]" type="button" :title="t('nav.actions.publishPost')" :aria-label="t('nav.actions.publishPost')" @click="openPostPage">
        <PencilSquareIcon class="rail-icon" />
        <span class="rail-label">{{ t('nav.actions.publishPost') }}</span>
      </button>
      <button :class="['rail-btn', { active: route.path === '/books/new' }]" type="button" :title="t('nav.actions.listBook')" :aria-label="t('nav.actions.listBook')" @click="openUploadPage">
        <SquaresPlusIcon class="rail-icon" />
        <span class="rail-label">{{ t('nav.actions.listBook') }}</span>
      </button>
      <button
        :class="['rail-btn', { active: route.path.startsWith('/cart') }]"
        type="button"
        :title="t('nav.actions.cart')"
        :aria-label="t('nav.actions.cart')"
        @click="navigateTo('/cart')"
      >
        <ShoppingCartIcon class="rail-icon" />
        <span class="rail-label">{{ t('nav.actions.cart') }}</span>
      </button>
      <button
        :class="['rail-btn', { active: route.path.startsWith('/notifications') }]"
        type="button"
        :title="t('nav.actions.notifications')"
        :aria-label="t('nav.actions.notifications')"
        @click="openNotificationsPage"
      >
        <BellIcon class="rail-icon" />
        <span class="rail-label">{{ t('nav.actions.notifications') }}</span>
      </button>
      <button class="rail-btn rail-profile" type="button" :title="displayName" :aria-label="displayName" :aria-expanded="showProfileMenu" @click="showProfileMenu = !showProfileMenu">
        <span class="rail-avatar">{{ displayName.slice(0, 1) }}</span>
        <span class="rail-label rail-id">
          <strong>{{ displayName }}</strong>
          <small>@{{ authStore.userProfile?.accountId || 'guest' }}</small>
        </span>
      </button>

      <div v-if="showProfileMenu" class="rail-account">
        <button type="button" @click="navigateTo('/me')">{{ t('nav.links.me') }}</button>
        <button type="button" @click="navigateTo('/sales')">{{ t('nav.links.sales') }}</button>
        <button type="button" @click="navigateTo('/orders')">{{ t('nav.links.orders') }}</button>
        <button v-if="authStore.isLoggedIn" type="button" class="danger" @click="handleLogout">{{ t('nav.actions.logout') }}</button>
        <button v-else type="button" class="primary" @click="navigateTo('/login')">{{ t('nav.actions.login') }}</button>
      </div>
    </div>

    <div class="rail-bottom">
      <ThemeToggle />
      <LanguageSwitcher class="rail-lang" />
    </div>
  </aside>

  <div v-if="showProfileMenu" class="rail-backdrop desktop-only" @click="showProfileMenu = false"></div>

  <nav class="top-navbar">
    <div class="nav-container mobile-only">
      <div class="brand" @click="router.push('/posts')">
        <img class="brand-img brand-img-mobile" src="/brand-logo.webp" :alt="t('common.appName')" />
      </div>

      <input
        v-model="navSearch"
        class="nav-search"
        type="search"
        :placeholder="t('nav.searchPlaceholder')"
        :aria-label="t('nav.searchLabel')"
        maxlength="50"
        @keyup.enter="submitSearch"
      />

      <button class="hamburger-btn" type="button" :aria-label="t('nav.sidebar.title')" @click="toggleSidebar">
        ☰
      </button>
    </div>
    <div class="market-tabs">
      <button
        v-for="tab in marketTabs"
        :key="tab.path"
        :class="['tab-btn', { active: route.path.startsWith(tab.path) }]"
        @click="navigateTo(tab.path)"
      >
        {{ tab.label }}
      </button>
    </div>
  </nav>
  <div v-if="isSidebarOpen" class="sidebar-overlay" @click="closeSidebar"></div>

  <aside :class="['sidebar', { 'is-open': isSidebarOpen }]">
    <div class="sidebar-header">
      <span class="sb-title">{{ t('nav.sidebar.title') }}</span>
      <button class="close-btn" type="button" :aria-label="t('nav.sidebar.close')" @click="closeSidebar">✕</button>
    </div>

    <div class="sidebar-content">
      <div class="sb-profile">
        <div class="sb-avatar">{{ displayName.slice(0, 1) }}</div>
        <div class="sb-id">
          <p class="sb-name">{{ displayName }}</p>
          <p class="sb-handle">@{{ authStore.userProfile?.accountId || (isDemoMode ? 'demo' : 'guest') }}</p>
        </div>
      </div>

      <div class="sb-lang"><LanguageSwitcher /><ThemeToggle /></div>

      <p class="sb-section">{{ t('nav.sidebar.quick') }}</p>
      <div class="sb-quick">
        <button type="button" class="sb-quick-btn" @click="openPostPage">✎ {{ t('nav.sidebar.post') }}</button>
        <button type="button" class="sb-quick-btn" @click="openUploadPage">⊞ {{ t('nav.sidebar.list') }}</button>
        <button type="button" class="sb-quick-btn" @click="goCart">🛒 {{ t('nav.actions.cart') }}</button>
        <button type="button" class="sb-quick-btn" @click="openNotificationsPage">🔔 {{ t('nav.actions.notifications') }}</button>
      </div>

      <p class="sb-section">{{ t('nav.sidebar.account') }}</p>
      <div class="sidebar-links">
        <a
          v-for="link in sidebarAccountLinks"
          :key="`acc-${link.path}`"
          class="sidebar-nav-item"
          @click.prevent="navigateTo(link.path)"
        >
          {{ link.label }}
        </a>
      </div>

      <p class="sb-section">{{ t('nav.sidebar.browse') }}</p>
      <div class="sidebar-links">
        <a
          v-for="link in sidebarBrowseLinks"
          :key="`br-${link.path}`"
          class="sidebar-nav-item"
          @click.prevent="navigateTo(link.path)"
        >
          {{ link.label }}
        </a>
      </div>

      <div class="sb-footer">
        <button
          v-if="authStore.isLoggedIn"
          type="button"
          class="btn-logout w-full"
          @click="handleLogout"
        >
          {{ t('nav.actions.logout') }}
        </button>
        <button
          v-else
          type="button"
          class="btn-login w-full"
          @click="navigateTo('/login')"
        >
          {{ t('nav.actions.login') }}
        </button>
      </div>
    </div>
  </aside>
</template>

<style scoped>
.top-navbar {
  padding-left: var(--rail-w);
  position: sticky;
  top: 0;
  z-index: 1000;
  width: 100%;
  background-color: var(--surface);
  border-bottom: 1px solid var(--border);
}

.nav-container {
  width: 100%;
  max-width: 1220px;
  margin: 0 auto;
  padding: 10px 20px;
  display: flex;
  justify-content: space-between;
  align-items: center;
  position: relative;
}

.brand {
  display: flex;
  gap: 8px;
  align-items: center;
  cursor: pointer;
}

.nav-search {
  flex: 1;
  min-width: 0;
  max-width: 320px;
  margin: 0 1rem;
  border: 1px solid var(--border);
  border-radius: 999px;
  padding: 0.4rem 0.9rem;
  font-size: 0.9rem;
  outline: none;
}
.nav-search:focus {
  border-color: var(--accent);
}

.actions {
  display: flex;
  align-items: center;
  gap: 8px;
}

.icon-btn,
.avatar-btn {
  border: 1px solid transparent;
  background: transparent;
  width: 34px;
  height: 34px;
  border-radius: 999px;
  cursor: pointer;
}

.icon-btn:hover,
.avatar-btn:hover {
  background: var(--surface-2);
}

.avatar-btn {
  background: var(--accent);
  color: var(--on-accent);
  font-weight: 700;
}

.market-tabs {
  max-width: 1220px;
  margin: 0 auto;
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 8px;
  padding: 10px 20px;
}

.tab-btn {
  border: 1px solid var(--border-strong);
  background: var(--surface);
  padding: 10px 12px;
  font-size: 16px;
  cursor: pointer;
}

.tab-btn.active {
  border-color: var(--accent);
  font-weight: 700;
}

.hamburger-btn,
.close-btn {
  background: transparent;
  border: none;
  cursor: pointer;
  color: var(--brand);
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 0.5rem;
}

.sidebar-overlay {
  position: fixed;
  top: 0;
  left: 0;
  width: 100vw;
  height: 100vh;
  background-color: rgba(0, 0, 0, 0.4);
  z-index: 1100;
}

.sidebar {
  position: fixed;
  top: 0;
  right: -280px;
  width: 280px;
  max-width: min(280px, 100vw);
  height: 100vh;
  background-color: var(--surface);
  box-shadow: -4px 0 15px rgba(0, 0, 0, 0.1);
  z-index: 1101;
  transition: right 0.3s ease-in-out;
  display: flex;
  flex-direction: column;
}

.sidebar-links {
  display: grid;
}

.sidebar.is-open {
  right: 0;
}

.sb-title {
  font-size: 16px;
  font-weight: 700;
  color: var(--text);
}

.sidebar-header {
  flex-shrink: 0;
  height: 56px;
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 0 1.25rem;
  border-bottom: 1px solid var(--border);
  background: var(--surface);
}

.sidebar-content {
  padding: 1rem 1rem 1.25rem;
  display: flex;
  flex-direction: column;
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  -webkit-overflow-scrolling: touch;
}

.sb-profile {
  display: flex;
  gap: 0.75rem;
  align-items: center;
  margin-bottom: 1rem;
  padding-bottom: 1rem;
  border-bottom: 1px solid var(--border-soft);
}
.sb-avatar {
  width: 48px;
  height: 48px;
  border-radius: 999px;
  background: var(--accent);
  color: var(--on-accent);
  font-weight: 800;
  display: grid;
  place-items: center;
  flex-shrink: 0;
  font-size: 1.1rem;
}
.sb-id {
  min-width: 0;
}
.sb-name {
  font-weight: 700;
  font-size: 0.95rem;
  color: var(--text);
  margin: 0;
  line-height: 1.2;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.sb-handle {
  font-size: 0.8rem;
  color: var(--text-muted);
  margin: 0.2rem 0 0;
}

.sb-section {
  font-size: 0.75rem;
  font-weight: 700;
  color: var(--text-faint);
  text-transform: uppercase;
  letter-spacing: 0.04em;
  margin: 0.75rem 0 0.4rem;
}
.sb-section:first-of-type {
  margin-top: 0;
}

.sb-quick {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 8px;
  margin-bottom: 0.25rem;
}
.sb-quick-btn {
  border: 1px solid var(--border);
  background: var(--surface-2);
  border-radius: 10px;
  padding: 0.55rem 0.4rem;
  font-size: 0.85rem;
  font-weight: 600;
  color: var(--text);
  cursor: pointer;
  text-align: center;
}
.sb-quick-btn:hover {
  border-color: var(--accent);
  background: var(--surface);
}

.sb-lang {
  margin-bottom: 0.75rem;
}
.sb-lang {
  display: flex;
  gap: 8px;
  align-items: center;
}
.sb-lang :deep(.lang) {
  flex: 1;
}

.sb-footer {
  margin-top: auto;
  padding-top: 1.25rem;
  border-top: 1px solid var(--border-soft);
}

.sidebar-nav-item {
  display: block;
  width: 100%;
  color: var(--brand);
  font-weight: 500;
  cursor: pointer;
  padding: 0.75rem 0.5rem;
  text-decoration: none;
  transition: background-color 0.2s;
}

.sidebar-nav-item:hover {
  background-color: var(--surface-2);
  border-radius: 8px;
}

.btn-logout,
.btn-login {
  border-radius: 10px;
  padding: 0.6rem 1rem;
  font-size: 0.95rem;
  font-weight: 600;
  cursor: pointer;
  width: 100%;
}
.btn-logout {
  border: 1px solid var(--danger-border);
  background: var(--surface);
  color: var(--danger);
}
.btn-login {
  border: 1px solid var(--accent);
  background: var(--accent);
  color: var(--on-accent);
}
.w-full {
  width: 100%;
}

.mobile-only {
  display: none;
}

/* ===== 桌機：左側圖示列 ===== */
.rail {
  position: fixed;
  top: 0;
  left: 0;
  bottom: 0;
  width: var(--rail-w);
  z-index: 1001;
  background: var(--surface);
  border-right: 1px solid var(--border);
  display: flex;
  flex-direction: column;
  align-items: center;
  padding: 16px 0;
  overflow-x: hidden;
  overflow-y: auto;
  transition: width 0.2s ease;
}
.rail.expanded {
  width: 240px;
  z-index: 1201;
  align-items: stretch;
  padding-left: 12px;
  padding-right: 12px;
  box-shadow: 8px 0 24px var(--shadow-color);
}
.rail-brand {
  border: 0;
  background: transparent;
  padding: 4px;
  width: 48px;
  height: 48px;
  border-radius: 12px;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
}
.brand-img {
  height: 32px;
  width: auto;
  object-fit: contain;
  display: block;
}
/* 側欄收合：只顯示圖示；展開：顯示完整 logo */
.brand-img-logo {
  display: none;
}
.rail.expanded .brand-img-icon {
  display: none;
}
.rail.expanded .rail-brand {
  position: relative;
  display: block;
  width: 240px;
  height: 79px;
  margin: 0 -12px;
  padding: 0;
  border-radius: 0;
  overflow: hidden;
  flex-shrink: 0;
}
.rail.expanded .brand-img-logo {
  display: block;
  position: absolute;
  width: 345px;
  height: 194px;
  max-width: none;
  left: -52px;
  top: -58px;
}
.brand-img-mobile {
  height: 30px;
}
.rail-brand:hover {
  background: var(--surface-2);
}
.rail-main {
  flex: 1;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 8px;
}
.rail-btn {
  border: 0;
  background: transparent;
  color: var(--text);
  width: 48px;
  height: 48px;
  border-radius: 12px;
  display: flex;
  align-items: center;
  justify-content: center;
  cursor: pointer;
  flex-shrink: 0;
}
.rail-label {
  display: none;
  font-size: 0.95rem;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
  text-align: left;
}
.rail.expanded .rail-btn {
  width: 100%;
  justify-content: flex-start;
  gap: 14px;
  padding: 0 11px;
}
.rail.expanded .rail-label {
  display: block;
}
.rail.expanded .rail-main {
  align-items: stretch;
  /* 展開時靠上對齊，避免置中時內容溢出被上方裁掉；搜尋按鈕與 logo 之間留空間 */
  justify-content: flex-start;
  padding-top: 20px;
}
.rail-id {
  display: grid !important;
  line-height: 1.25;
}
.rail:not(.expanded) .rail-id {
  display: none !important;
}
.rail-id small {
  color: var(--text-muted);
  font-size: 0.78rem;
}
.rail-account {
  display: grid;
  gap: 6px;
  margin: 8px 0 0 0;
  padding-top: 12px;
  border-top: 1px solid var(--border-soft);
}
.rail-account button {
  border: 1px solid var(--border);
  background: var(--surface);
  color: var(--text);
  text-align: left;
  border-radius: 10px;
  padding: 10px 12px;
  cursor: pointer;
  font: inherit;
}
.rail-account button:hover {
  background: var(--surface-2);
}
.rail-account .danger {
  text-align: center;
  color: var(--danger);
}
.rail-account .primary {
  text-align: center;
  background: var(--accent);
  color: var(--on-accent);
  border-color: var(--accent);
}
.rail-btn:hover {
  background: var(--surface-2);
}
.rail-btn.active {
  background: var(--surface-2);
  box-shadow: inset 0 0 0 1px var(--border-strong);
}
.rail-icon {
  width: 26px;
  height: 26px;
}
.rail-avatar {
  width: 34px;
  height: 34px;
  border-radius: 999px;
  background: var(--accent);
  color: var(--on-accent);
  font-weight: 700;
  display: grid;
  place-items: center;
  flex-shrink: 0;
}
.rail-profile {
  margin-top: 8px;
}
.rail-bottom {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 10px;
  padding-top: 12px;
}
.rail-bottom :deep(.lang) {
  width: 62px;
  padding: 0.25rem 0.1rem;
  font-size: 0.68rem;
  background: var(--surface);
  color: var(--text);
}
.rail-backdrop {
  position: fixed;
  inset: 0;
  z-index: 1199;
}


@media (max-width: 768px) {
  .nav-container.mobile-only {
    display: flex;
    padding: 10px 1rem;
  }
  .market-tabs {
    padding: 0 10px 10px;
  }

  .desktop-only {
    display: none;
  }

  .hamburger-btn {
    display: flex;
  }
}
</style>
