<script setup lang="ts">
import BookCard from '@/components/BookCard.vue'
import FollowList from '@/components/FollowList.vue'
import PostCard from '@/components/PostCard.vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { ArrowLeftIcon, BookOpenIcon, NewspaperIcon } from '@heroicons/vue/24/outline'
import { formatPrice } from '@/i18n/format'
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { storeToRefs } from 'pinia'
import { notify } from '@/utils/toast'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import type { PublicUserDto, ReadingPostDto, UserBookSummaryDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'
import { demoPublicProfiles, demoProfileFollowStats, demoBooks, demoMyListedBooks } from '@/data/demoMocks'
import { encodeRouteGuid } from '@/utils/routeObfuscation'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()
const demoData = useDemoDataStore()
const { posts: demoPosts } = storeToRefs(demoData)

const accountId = computed(() => String(route.params.accountId ?? ''))

const user = ref<PublicUserDto | null>(null)
const {
  items: posts,
  loading: postsLoading,
  loadingMore: postsLoadingMore,
  failedMore: postsFailedMore,
  sentinel: postsSentinel,
  reset: resetPosts,
  retry: retryPosts,
} = useInfiniteList<ReadingPostDto>(async (page, pageSize) => {
  if (isDemoMode) {
    return page === 1 ? demoPosts.value.filter((p) => p.accountId === accountId.value) : []
  }
  return (await secondReaderService.getPostsByAccountId(accountId.value, page, pageSize)).data
})
const books = ref<UserBookSummaryDto[]>([])
const followerCount = ref(0)
const followingCount = ref(0)
const postCount = ref(0)
const followVersion = ref(0)
const loading = ref(true)
const error = ref('')
type Tab = 'posts' | 'books' | 'followers' | 'following'
const tab = computed<Tab>(() => {
  const v = String(route.query.tab ?? '')
  return v === 'books' || v === 'followers' || v === 'following' ? v : 'posts'
})
const setTab = (next: Tab) => void router.replace({ query: { ...route.query, tab: next } })
const isFollowing = ref(false)
const followBusy = ref(false)

const isSelf = computed(
  () => authStore.userProfile && accountId.value === authStore.userProfile.accountId
)

const displayName = computed(() => {
  if (isDemoMode) {
    return demoPublicProfiles[accountId.value]?.displayName ?? accountId.value
  }
  return user.value?.userProfile?.displayName || user.value?.accountId || accountId.value
})

const bio = computed(() => {
  if (isDemoMode) {
    return demoPublicProfiles[accountId.value]?.bio ?? ''
  }
  return user.value?.userProfile?.bio ?? ''
})

const load = async () => {
  const id = accountId.value
  if (!id) {
    error.value = t('profile.invalidUser')
    loading.value = false
    return
  }
  loading.value = true
  error.value = ''
  try {
    if (isDemoMode) {
      user.value = {
        accountId: id,
        createdAt: new Date().toISOString(),
        instagramAccount: '',
        threadsAccount: '',
        userProfile: {
          displayName: demoPublicProfiles[id]?.displayName ?? id,
          bio: demoPublicProfiles[id]?.bio ?? '',
        },
        postCount: 0,
        followerCount: 0,
        followingCount: 0,
      }
      void resetPosts()
      postCount.value = demoPosts.value.filter((p) => p.accountId === id).length
      books.value = demoBooks.filter((b) => b.sellerAccountId === id)
      if (books.value.length === 0 && id === 'bookworm_ming') {
        books.value = [...demoMyListedBooks]
      }
      const st = demoProfileFollowStats[id]
      followerCount.value = st?.followers ?? 0
      followingCount.value = st?.following ?? 0
      isFollowing.value = true
    } else {
      void resetPosts()
      const [uRes, bRes] = await Promise.all([
        secondReaderService.getUserByAccountId(id),
        secondReaderService.getBooksByAccountId(id, 'Listed'),
      ])
      user.value = uRes.data
      books.value = bRes.data
      postCount.value = uRes.data.postCount
      followerCount.value = uRes.data.followerCount
      followingCount.value = uRes.data.followingCount
      isFollowing.value = !!uRes.data.isFollowing
    }
  } catch (e) {
    error.value = errorMessage(e, 'profile.loadFailed')
  } finally {
    loading.value = false
  }
}

const toggleFollow = async () => {
  if (isSelf.value) return
  if (isDemoMode) {
    isFollowing.value = !isFollowing.value
    followerCount.value += isFollowing.value ? 1 : -1
    notify.success(isFollowing.value ? t('profile.demoFollowed') : t('profile.demoUnfollowed'))
    return
  }
  if (!authStore.isLoggedIn) {
    void router.push('/login')
    return
  }
  followBusy.value = true
  try {
    if (isFollowing.value) {
      await secondReaderService.unfollowUser(accountId.value)
      isFollowing.value = false
      followerCount.value = Math.max(0, followerCount.value - 1)
    } else {
      await secondReaderService.followUser(accountId.value)
      isFollowing.value = true
      followerCount.value += 1
    }
    followVersion.value += 1 // 重新載入粉絲名單
  } catch (e) {
    notify.error(errorMessage(e, 'profile.actionFailed'))
  } finally {
    followBusy.value = false
  }
}

const replacePost = (next: ReadingPostDto) => {
  const i = posts.value.findIndex((p) => p.id === next.id)
  if (i >= 0) posts.value[i] = next
}

const goBook = (bookId: string) => {
  void router.push({ name: 'book-detail', params: { userBookId: encodeRouteGuid(bookId) } })
}

watch(
  () => route.params.accountId,
  () => {
    void load()
  }
)

onMounted(() => {
  void load()
})
</script>

<template>
  <div class="page">
    <button type="button" class="btn btn-text back" @click="router.back()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>

    <p v-if="error" class="error">{{ error }}</p>
    <p v-else-if="loading" class="state">{{ t('common.state.loading') }}</p>

    <template v-else-if="user || isDemoMode">
      <header class="card hero">
        <div class="avatar avatar-lg" aria-hidden="true">{{ (displayName || accountId).slice(0, 1) }}</div>
        <div class="grow">
          <h1>{{ displayName }}</h1>
          <p class="faint">@{{ accountId }}</p>
          <p v-if="bio" class="bio">{{ bio }}</p>
          <div class="row">
            <button type="button" class="btn btn-text btn-stat" @click="setTab('posts')">{{ t('profile.stats.posts', { n: postCount }) }}</button>
            <button type="button" class="btn btn-text btn-stat" @click="setTab('followers')">{{ t('profile.stats.followers', { n: followerCount }) }}</button>
            <button type="button" class="btn btn-text btn-stat" @click="setTab('following')">{{ t('profile.stats.following', { n: followingCount }) }}</button>
          </div>
        </div>
        <div>
          <button
            v-if="!isSelf"
            type="button"
            class="btn btn-sm"
            :disabled="followBusy"
            @click="toggleFollow"
          >
            {{ isFollowing ? t('profile.unfollow') : t('profile.follow') }}
          </button>
        </div>
      </header>

      <div class="tabs">
        <button
          type="button"
          :class="['tab', { active: tab === 'posts' }]"
          @click="setTab('posts')"
        >
          {{ t('profile.tabs.posts') }}
        </button>
        <button
          type="button"
          :class="['tab', { active: tab === 'books' }]"
          @click="setTab('books')"
        >
          {{ t('profile.tabs.books') }}
        </button>
      </div>

      <template v-if="tab === 'posts'">
        <p v-if="postsLoading" class="state">{{ t('common.state.loading') }}</p>
        <p v-else-if="!posts.length" class="state"><NewspaperIcon class="icon" />{{ t('profile.noPosts') }}</p>
        <ul v-else class="list">
          <PostCard v-for="p in posts" :key="p.id" :post="p" @update="replacePost" />
        </ul>
        <div ref="postsSentinel" class="sentinel" aria-hidden="true"></div>
        <p v-if="postsLoadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
        <button v-else-if="postsFailedMore" type="button" class="btn btn-sm" @click="retryPosts">{{ t('common.state.retryLoad') }}</button>
      </template>

      <FollowList
        v-if="tab === 'followers' || tab === 'following'"
        :key="`${accountId}-${tab}-${followVersion}`"
        :account-id="accountId"
        :kind="tab"
      />

      <ul v-show="tab === 'books'" class="book-grid">
        <li v-for="(b, idx) in books" :key="b.userBookId">
          <BookCard
            class="card-link"
            :title="b.title"
            :author="b.author"
            :price="formatPrice(b.price)"
            :hue="(idx * 47) % 360"
            @click="goBook(b.userBookId)"
          />
        </li>
      </ul>
      <p v-show="tab === 'books' && !books.length" class="state"><BookOpenIcon class="icon" />{{ t('profile.noBooks') }}</p>
    </template>
  </div>
</template>

<style scoped>
.hero {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  gap: var(--space-4);
}
.hero .grow {
  flex-basis: 200px;
}
.bio {
  margin: var(--space-2) 0;
  font-size: var(--fs-sm);
}
.n {
  color: var(--text);
  font-weight: 700;
}
</style>
