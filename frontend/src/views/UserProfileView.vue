<script setup lang="ts">
import UserAvatar from '@/components/UserAvatar.vue'
import { ArrowLeftIcon, BookOpenIcon, NewspaperIcon } from '@heroicons/vue/24/outline'
import { useQuery } from '@tanstack/vue-query'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import BookCard from '@/components/BookCard.vue'
import FollowList from '@/components/FollowList.vue'
import LoadingState from '@/components/LoadingState.vue'
import PostCard from '@/components/PostCard.vue'
import { useFollow } from '@/composables/useFollow'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { formatPrice } from '@/i18n/format'
import { useLoadError } from '@/queries/errors'
import { userBooks, userPosts } from '@/queries/options'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()

const accountId = computed(() => String(route.params.accountId ?? ''))
const { user, error: userError, isFollowing, busy: followBusy, toggle: toggleFollow } = useFollow(() => accountId.value)
const loadError = useLoadError({ error: userError, data: user }, 'profile.loadFailed')
const error = computed(() => (accountId.value ? loadError.value : t('profile.invalidUser')))

const {
  items: posts,
  loading: postsLoading,
  loadingMore: postsLoadingMore,
  failedMore: postsFailedMore,
  sentinel: postsSentinel,
  loadMore: loadMorePosts,
} = useInfiniteList(() => userPosts(accountId.value))
const { data: books } = useQuery(computed(() => userBooks(accountId.value, 'Listed')))

type Tab = 'posts' | 'books' | 'followers' | 'following'
const tab = computed<Tab>(() => {
  const v = String(route.query.tab ?? '')
  return v === 'books' || v === 'followers' || v === 'following' ? v : 'posts'
})
const setTab = (next: Tab) => void router.replace({ query: { ...route.query, tab: next } })

const isSelf = computed(() => accountId.value === authStore.userProfile?.accountId)
const displayName = computed(() => user.value?.userProfile?.displayName || accountId.value)
const bio = computed(() => user.value?.userProfile?.bio ?? '')
</script>


<template>
  <div class="page">
    <button type="button" class="btn btn-text back" @click="router.back()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>

    <p v-if="error" class="error">{{ error }}</p>
    <LoadingState v-else-if="!user" variant="list" />

    <template v-else>
      <header class="card hero">
        <UserAvatar size="lg" :name="displayName" :image-id="user.avatarImageId" aria-hidden="true" />
        <div class="grow">
          <h1>{{ displayName }}</h1>
          <p class="faint">@{{ accountId }}</p>
          <p v-if="bio" class="bio">{{ bio }}</p>
          <div class="row">
            <button type="button" class="btn btn-text btn-stat" @click="setTab('posts')">{{ t('profile.stats.posts', { n: user.postCount }) }}</button>
            <button type="button" class="btn btn-text btn-stat" @click="setTab('followers')">{{ t('profile.stats.followers', { n: user.followerCount }) }}</button>
            <button type="button" class="btn btn-text btn-stat" @click="setTab('following')">{{ t('profile.stats.following', { n: user.followingCount }) }}</button>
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
        <LoadingState v-if="postsLoading" variant="list" />
        <p v-else-if="!posts.length" class="state"><NewspaperIcon class="icon" />{{ t('profile.noPosts') }}</p>
        <ul v-else class="list">
          <PostCard v-for="p in posts" :key="p.id" :post="p" />
        </ul>
        <div ref="postsSentinel" class="sentinel" aria-hidden="true"></div>
        <p v-if="postsLoadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
        <button v-else-if="postsFailedMore" type="button" class="btn btn-sm" @click="loadMorePosts">{{ t('common.state.retryLoad') }}</button>
      </template>

      <FollowList
        v-if="tab === 'followers' || tab === 'following'"
        :key="`${accountId}-${tab}`"
        :account-id="accountId"
        :kind="tab"
      />

      <ul v-show="tab === 'books'" class="book-grid">
        <li v-for="(b, idx) in books" :key="b.userBookId">
          <BookCard
            :title="b.title"
            :author="b.author"
            :price="formatPrice(b.price)"
            :hue="(idx * 47) % 360"
            :book-id="b.userBookId"
            :cover-image-id="b.coverImageId"
          />
        </li>
      </ul>
      <p v-if="tab === 'books' && books && !books.length" class="state"><BookOpenIcon class="icon" />{{ t('profile.noBooks') }}</p>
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
