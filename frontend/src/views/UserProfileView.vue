<script setup lang="ts">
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
    <button type="button" class="back" @click="router.back()">← {{ t('common.actions.back') }}</button>

    <p v-if="error" class="err">{{ error }}</p>
    <p v-else-if="loading" class="muted">{{ t('common.state.loading') }}</p>

    <template v-else-if="user || isDemoMode">
      <header class="hero">
        <div class="big-av" aria-hidden="true">{{ (displayName || accountId).slice(0, 1) }}</div>
        <div class="hero-text">
          <h1 class="h1">{{ displayName }}</h1>
          <p class="handle">@{{ accountId }}</p>
          <p v-if="bio" class="bio">{{ bio }}</p>
          <div class="stats">
            <span class="s">{{ t('profile.stats.posts', { n: posts.length }) }}</span>
            <span class="s">{{ t('profile.stats.followers', { n: followerCount }) }}</span>
            <span class="s">{{ t('profile.stats.following', { n: followingCount }) }}</span>
          </div>
        </div>
        <div class="actions">
          <button
            v-if="!isSelf"
            type="button"
            class="follow"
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
          :class="['tab', { on: tab === 'posts' }]"
          @click="tab = 'posts'"
        >
          {{ t('profile.tabs.posts') }}
        </button>
        <button
          type="button"
          :class="['tab', { on: tab === 'books' }]"
          @click="tab = 'books'"
        >
          {{ t('profile.tabs.books') }}
        </button>
      </div>

      <ul v-show="tab === 'posts'" class="feed">
        <li
          v-for="p in posts"
          :key="p.id"
          class="pcard"
          @click="goPost(p)"
        >
          <div class="p-row" @click.stop>
            <button
              type="button"
              class="s-av"
              @click="router.push({ name: 'user-profile', params: { accountId: p.accountId } })"
            >
              {{ p.accountId.slice(0, 1).toUpperCase() }}
            </button>
            <div>
              <p class="p-meta">
                <span class="n">{{ displayName }}</span> · {{ formatTimeAgo(p.updatedAt) }}
              </p>
            </div>
          </div>
          <p class="pex">{{ p.content.slice(0, 180) }}{{ p.content.length > 180 ? '…' : '' }}</p>
          <div class="p-foot">
            <span>♥ {{ p.likes }}</span>
            <span>💬 {{ p.commentCount }}</span>
          </div>
        </li>
      </ul>
      <p v-show="tab === 'posts' && !posts.length" class="empty">{{ t('profile.noPosts') }}</p>

      <div v-show="tab === 'books'" class="book-grid">
        <article v-for="b in books" :key="b.userBookId" class="b-card" @click="goBook(b.userBookId)">
          <div class="bc">📕</div>
          <h3 class="bt">{{ b.title }}</h3>
          <p class="ba">{{ b.author }}</p>
          <p class="bp">NT$ {{ b.price }}</p>
        </article>
      </div>
      <p v-show="tab === 'books' && !books.length" class="empty">{{ t('profile.noBooks') }}</p>
    </template>
  </div>
</template>

<style scoped>
.page {
  max-width: 720px;
  margin: 0 auto;
  padding: 0 0 2rem;
}
.back {
  border: 0;
  background: none;
  color: var(--text-2);
  font-size: 0.95rem;
  margin-bottom: 0.6rem;
  cursor: pointer;
  padding: 0;
}
.err {
  color: var(--danger);
}
.muted {
  color: var(--text-muted);
}
.hero {
  display: flex;
  flex-wrap: wrap;
  gap: 1rem 1.25rem;
  align-items: flex-start;
  margin-bottom: 1rem;
  padding: 0.2rem 0 1rem;
  border-bottom: 1px solid var(--border);
}
.big-av {
  width: 80px;
  height: 80px;
  border-radius: 999px;
  background: var(--surface-3);
  display: grid;
  place-items: center;
  font-size: 1.6rem;
  font-weight: 800;
  color: var(--text);
  flex-shrink: 0;
}
.hero-text {
  flex: 1;
  min-width: 0;
}
.h1 {
  margin: 0 0 0.15rem;
  font-size: 1.4rem;
  font-weight: 800;
  color: var(--text);
}
.handle {
  margin: 0 0 0.35rem;
  color: var(--text-faint);
  font-size: 0.9rem;
}
.bio {
  color: var(--text-2);
  font-size: 0.92rem;
  line-height: 1.5;
  margin: 0 0 0.5rem;
}
.stats {
  display: flex;
  gap: 1rem;
  font-size: 0.88rem;
  color: var(--text-2);
}
.s {
  font-weight: 600;
}
.actions {
  margin-left: auto;
}
.follow {
  border: 1px solid var(--accent);
  background: var(--surface);
  color: var(--text);
  border-radius: 999px;
  padding: 0.4rem 1rem;
  font-size: 0.88rem;
  font-weight: 700;
  cursor: pointer;
  white-space: nowrap;
}
.tabs {
  display: flex;
  gap: 0.5rem;
  margin-bottom: 0.9rem;
}
.tab {
  border: 1px solid var(--border);
  background: var(--surface);
  border-radius: 10px;
  padding: 0.45rem 1rem;
  font-size: 0.95rem;
  font-weight: 700;
  cursor: pointer;
  color: var(--text-muted);
}
.tab.on {
  border-color: var(--accent);
  color: var(--text);
}
.feed {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}
.pcard {
  background: var(--surface);
  border: 1px solid var(--border);
  border-radius: 14px;
  padding: 0.9rem 1rem;
  cursor: pointer;
  text-align: left;
}
.p-row {
  display: flex;
  gap: 0.5rem;
  align-items: center;
  margin-bottom: 0.4rem;
}
.s-av {
  width: 32px;
  height: 32px;
  border-radius: 999px;
  background: var(--surface-2);
  font-size: 0.75rem;
  font-weight: 800;
  border: 0;
  cursor: pointer;
  flex-shrink: 0;
}
.p-meta {
  font-size: 0.8rem;
  color: var(--text-faint);
  margin: 0;
}
.n {
  color: var(--text);
  font-weight: 700;
}
.pex {
  color: var(--text-2);
  font-size: 0.92rem;
  line-height: 1.5;
  margin: 0 0 0.4rem;
  display: -webkit-box;
  -webkit-line-clamp: 4;
  -webkit-box-orient: vertical;
  overflow: hidden;
}
.p-foot {
  display: flex;
  gap: 0.8rem;
  font-size: 0.8rem;
  color: var(--text-muted);
}
.empty {
  color: var(--text-faint);
  padding: 0.5rem 0 1rem;
  font-size: 0.92rem;
}
.book-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));
  gap: 0.75rem;
}
.b-card {
  border: 1px solid var(--border);
  border-radius: 12px;
  padding: 0.65rem;
  background: var(--surface);
  cursor: pointer;
  text-align: left;
}
.bc {
  height: 100px;
  background: var(--surface-2);
  border-radius: 8px;
  display: grid;
  place-items: center;
  font-size: 1.5rem;
  margin-bottom: 0.4rem;
}
.bt {
  font-size: 0.88rem;
  font-weight: 800;
  margin: 0 0 0.2rem;
  line-height: 1.25;
  color: var(--text);
}
.ba {
  font-size: 0.75rem;
  color: var(--text-muted);
  margin: 0 0 0.2rem;
}
.bp {
  font-size: 0.88rem;
  font-weight: 800;
  margin: 0;
  color: var(--text);
}
</style>
