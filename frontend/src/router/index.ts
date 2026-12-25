import { isDemoMode } from '@/config/demoMode'
import MainLayout from '@/layouts/MainLayout.vue'
import { useAuthStore } from '@/stores/auth.ts'
import { createRouter, createWebHistory } from 'vue-router'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  // 上一頁 / 下一頁回到原本的捲動位置；換頁從頂端開始；同一頁切換分頁或篩選時不動
  scrollBehavior: (to, from, saved) => saved ?? (to.path === from.path ? false : { top: 0 }),
  routes: [
    {
      path: '/',
      redirect: '/posts',
    },
    {
      path: '/',
      component: MainLayout,
      children: [
        {
          path: 'books',
          name: 'books',
          component: () => import('@/views/BooksView.vue'),
          meta: { title: 'Books' },
        },
        {
          path: 'books/new',
          name: 'book-upload',
          component: () => import('@/views/BookUploadView.vue'),
          meta: { requiresAuth: true, title: 'ListBook' },
        },
        {
          path: 'book/:userBookId',
          name: 'book-detail',
          component: () => import('@/views/BookDetailView.vue'),
          meta: { title: 'Book' },
        },
        {
          path: 'posts',
          name: 'posts',
          component: () => import('@/views/PostsView.vue'),
          meta: { title: 'Posts' },
        },
        {
          path: 'posts/new',
          name: 'post-compose',
          component: () => import('@/views/PostComposeView.vue'),
          meta: { requiresAuth: true, title: 'NewPost' },
        },
        {
          path: 'post/:postId',
          name: 'post-detail',
          component: () => import('@/views/PostDetailView.vue'),
          meta: { title: 'Post' },
        },
        {
          path: 'post/:postId/edit',
          name: 'post-edit',
          component: () => import('@/views/PostComposeView.vue'),
          meta: { requiresAuth: true, title: 'EditPost' },
        },
        {
          path: 'search',
          name: 'search',
          component: () => import('@/views/SearchView.vue'),
          meta: { title: 'Search' },
        },
        {
          path: 'user/:accountId',
          name: 'user-profile',
          component: () => import('@/views/UserProfileView.vue'),
          meta: { title: 'User' },
        },
        {
          path: 'cart',
          name: 'cart',
          component: () => import('@/views/CartView.vue'),
          meta: { requiresAuth: true, title: 'Cart' },
        },
        {
          path: 'me',
          name: 'me',
          component: () => import('@/views/me/MeLayout.vue'),
          meta: { requiresAuth: true, title: 'Me' },
          children: [
            {
              path: '',
              name: 'me-posts',
              component: () => import('@/views/me/MePostsTab.vue'),
            },
            {
              path: 'books',
              name: 'me-books',
              component: () => import('@/views/me/MeBooksTab.vue'),
            },
            {
              path: 'saved-posts',
              name: 'me-saved-posts',
              component: () => import('@/views/me/MeSavedPostsTab.vue'),
            },
            {
              path: 'saved-books',
              name: 'me-saved-books',
              component: () => import('@/views/me/MeSavedBooksTab.vue'),
            },
            {
              path: 'followers',
              name: 'me-followers',
              component: () => import('@/views/me/MeFollowTab.vue'),
              props: { kind: 'followers' },
            },
            {
              path: 'following',
              name: 'me-following',
              component: () => import('@/views/me/MeFollowTab.vue'),
              props: { kind: 'following' },
            },
          ],
        },
        {
          path: 'orders',
          name: 'orders',
          component: () => import('@/views/OrdersView.vue'),
          meta: { requiresAuth: true, title: 'Orders' },
        },
        {
          path: 'sales',
          name: 'sales',
          component: () => import('@/views/SalesView.vue'),
          meta: { requiresAuth: true, title: 'Sales' },
        },
        {
          path: 'notifications',
          name: 'notifications',
          component: () => import('@/views/NotificationsView.vue'),
          meta: { requiresAuth: true, title: 'Notifications' },
        },
      ],
    },
    {
      path: '/login',
      name: 'login',
      component: () => import('../views/Login.vue'),
      meta: { guestOnly: true },
    },
    {
      path: '/:pathMatch(.*)*',
      name: 'NotFound',
      redirect: (to) => {
        return { name: 'books' }
      },
    },
  ],
})

router.beforeEach(async (to, from, next) => {
  const authStore = useAuthStore()
  // 只有需要知道登入狀態的頁面才等；公開頁面直接顯示，登入狀態在背景確認
  if (to.meta.requiresAuth || to.meta.guestOnly || to.matched.length === 0) await authStore.ready()
  if (to.meta.requiresAuth && !authStore.isLoggedIn && !isDemoMode) {
    next({ name: 'login' })
  } else if (to.meta.guestOnly && authStore.isLoggedIn && !isDemoMode) {
    next({ name: 'books' })
  } else if (to.matched.length === 0) {
    if (authStore.isLoggedIn) {
      next({ name: 'books' })
    } else {
      next({ name: 'login' })
    }
  } else next()
})
export default router
