<script setup lang="ts">
import { Bars3Icon, MagnifyingGlassIcon } from '@heroicons/vue/24/outline'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import LanguageSwitcher from '@/components/LanguageSwitcher.vue'
import ThemeToggle from '@/components/ThemeToggle.vue'
import NavDrawer from './NavDrawer.vue'
import NavRail from './NavRail.vue'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()

const drawerOpen = ref(false)
const navSearch = ref('')
const go = (path: string) => void router.push(path)

const submitSearch = () => {
  const text = navSearch.value.trim()
  if (text) void router.push({ path: '/search', query: { q: text, tab: 'posts' } })
}

const marketTabs = computed(() => [
  { label: t('nav.tabs.posts'), path: '/posts' },
  { label: t('nav.tabs.books'), path: '/books' },
])
</script>

<template>
  <NavRail />

  <!-- 頂部列：主題按鈕固定在右上角 -->
  <header class="app-header">
    <div class="header-row">
      <button class="header-logo mobile-only" type="button" @click="go('/posts')">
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
          @click="go(tab.path)"
        >
          {{ tab.label }}
        </button>
      </nav>

      <div class="header-actions">
        <LanguageSwitcher class="desktop-only" />
        <button class="icon-btn mobile-only" type="button" :aria-label="t('nav.sidebar.title')" @click="drawerOpen = true">
          <Bars3Icon class="icon" />
        </button>
        <ThemeToggle />
      </div>
    </div>
  </header>

  <NavDrawer v-model:open="drawerOpen" />
</template>

<style scoped>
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
.header-logo img {
  height: 28px;
  width: auto;
}
/* logo 有一半是黑色，深色主題墊白底才看得到 */
:root[data-theme='dark'] .header-logo img {
  padding: 2px;
  border-radius: var(--radius-sm);
  background: #fff;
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
@media (max-width: 768px) {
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
