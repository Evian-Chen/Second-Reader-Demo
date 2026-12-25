import { BellIcon, MagnifyingGlassIcon, PencilSquareIcon, ShoppingCartIcon, SquaresPlusIcon } from '@heroicons/vue/24/outline'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import { isDemoMode } from '@/config/demoMode'
import { useAuthStore } from '@/stores/auth'

/** 側欄、抽屜選單共用的導覽項目。需要登入的頁面由路由守衛導向登入頁。 */
export function useNavigation() {
  const { t } = useI18n()
  const route = useRoute()
  const router = useRouter()
  const authStore = useAuthStore()

  const go = (path: string) => void router.push(path)

  const displayName = computed(
    () => authStore.userProfile?.userProfile?.displayName || authStore.userProfile?.accountId || 'User'
  )

  const quickItems = computed(() => [
    { path: '/search', label: t('nav.searchLabel'), icon: MagnifyingGlassIcon, active: route.path.startsWith('/search') },
    { path: '/posts/new', label: t('nav.actions.publishPost'), icon: PencilSquareIcon, active: route.path === '/posts/new' },
    { path: '/books/new', label: t('nav.actions.listBook'), icon: SquaresPlusIcon, active: route.path === '/books/new' },
    { path: '/cart', label: t('nav.actions.cart'), icon: ShoppingCartIcon, active: route.path.startsWith('/cart') },
    { path: '/notifications', label: t('nav.actions.notifications'), icon: BellIcon, active: route.path.startsWith('/notifications') },
  ])

  const visible = (link: { path: string }) =>
    isDemoMode || authStore.isLoggedIn || !router.resolve(link.path).meta.requiresAuth

  const browseLinks = computed(() =>
    [
      { path: '/posts', label: t('nav.links.posts') },
      { path: '/books', label: t('nav.links.books') },
      { path: '/cart', label: t('nav.links.cart') },
      { path: '/notifications', label: t('nav.links.notifications') },
    ].filter(visible)
  )

  const accountLinks = computed(() =>
    [
      { path: '/me', label: t('nav.links.me') },
      { path: '/sales', label: t('nav.links.sales') },
      { path: '/orders', label: t('nav.links.orders') },
    ].filter(visible)
  )

  const logout = async () => {
    await authStore.logout()
    go('/login')
  }

  return { go, displayName, quickItems, browseLinks, accountLinks, logout }
}
