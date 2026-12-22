<script setup lang="ts">
import BookCard from '@/components/BookCard.vue'
import { ArrowLeftIcon, BookOpenIcon, ChatBubbleLeftIcon, HeartIcon, NewspaperIcon } from '@heroicons/vue/24/outline'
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
import { formatTimeAgo } from '@/utils/timeFormat'
import { encodeRouteGuid } from '@/utils/routeObfuscation'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()
const demoData = useDemoDataStore()
const { posts: demoPosts } = storeToRefs(demoData)

const accountId = computed(() => String(route.params.accountId ?? ''))

const user = ref<PublicUserDto | null>(null)
const posts = ref<ReadingPostDto[]>([])
const books = ref<UserBookSummaryDto[]>([])
const followerCount = ref(0)
const followingCount = ref(0)
const loading = ref(true)
const error = ref('')
const tab = ref<'posts' | 'books'>('posts')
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
      }
      posts.value = demoPosts.value.filter((p) => p.accountId === id)
      books.value = demoBooks.filter((b) => b.sellerAccountId === id)
      if (books.value.length === 0 && id === 'bookworm_ming') {
        books.value = [...demoMyListedBooks]
      }
      const st = demoProfileFollowStats[id]
      followerCount.value = st?.followers ?? 0
      followingCount.value = st?.following ?? 0
      isFollowing.value = true
    } else {
      const [uRes, pRes, bRes, fol, fing] = await Promise.all([
        secondReaderService.getUserByAccountId(id),
        secondReaderService.getPostsByAccountId(id),
        secondReaderService.getBooksByAccountId(id, 'Listed'),
        secondReaderService.getUserFollowers(id),
        secondReaderService.getUserFollowings(id),
      ])
      user.value = uRes.data
      posts.value = pRes.data
      books.value = bRes.data
      followerCount.value = fol.data.length
      followingCount.value = fing.data.length
      await refreshFollow()
    }
  } catch (e) {
    error.value = errorMessage(e, 'profile.loadFailed')
  } finally {
    loading.value = false
  }
}

async function refreshFollow() {
  if (isDemoMode || isSelf.value || !authStore.userProfile) {
    isFollowing.value = isDemoMode && !isSelf.value
    return
  }
  try {
    const { data } = await secondReaderService.getUserFollowings(authStore.userProfile.accountId)
    isFollowing.value = data.some((f) => f.followedAccountId === accountId.value)
  } catch {
    isFollowing.value = false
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
  } catch (e) {
    notify.error(errorMessage(e, 'profile.actionFailed'))
  } finally {
    followBusy.value = false
  }
}

const goPost = (p: ReadingPostDto) => {
  void router.push({ name: 'post-detail', params: { postId: encodeRouteGuid(p.id) } })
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
          <div class="row muted">
            <span class="s">{{ t('profile.stats.posts', { n: posts.length }) }}</span>
            <span class="s">{{ t('profile.stats.followers', { n: followerCount }) }}</span>
            <span class="s">{{ t('profile.stats.following', { n: followingCount }) }}</span>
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
          @click="tab = 'posts'"
        >
          {{ t('profile.tabs.posts') }}
        </button>
        <button
          type="button"
          :class="['tab', { active: tab === 'books' }]"
          @click="tab = 'books'"
        >
          {{ t('profile.tabs.books') }}
        </button>
      </div>

      <ul v-show="tab === 'posts'" class="list">
        <li
          v-for="p in posts"
          :key="p.id"
          class="card card-link stack"
          @click="goPost(p)"
        >
          <div class="row" @click.stop>
            <button
              type="button"
              class="avatar avatar-sm"
              @click="router.push({ name: 'user-profile', params: { accountId: p.accountId } })"
            >
              {{ p.accountId.slice(0, 1).toUpperCase() }}
            </button>
            <div>
              <p class="faint">
                <span class="n">{{ displayName }}</span> · {{ formatTimeAgo(p.updatedAt) }}
              </p>
            </div>
          </div>
          <p class="pre clamp-3">{{ p.content.slice(0, 180) }}{{ p.content.length > 180 ? '…' : '' }}</p>
          <div class="row muted">
            <span class="chip"><HeartIcon class="icon-sm" />{{ p.likes }}</span>
            <span class="chip"><ChatBubbleLeftIcon class="icon-sm" />{{ p.commentCount }}</span>
          </div>
        </li>
      </ul>
      <p v-show="tab === 'posts' && !posts.length" class="state"><NewspaperIcon class="icon" />{{ t('profile.noPosts') }}</p>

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
