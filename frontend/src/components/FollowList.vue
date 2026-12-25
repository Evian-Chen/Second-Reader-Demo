<script setup lang="ts">
import UserAvatar from '@/components/UserAvatar.vue'
import { UsersIcon } from '@heroicons/vue/24/outline'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import LoadingState from '@/components/LoadingState.vue'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { followList } from '@/queries/options'

/** 粉絲 / 追蹤中名單 */
const props = defineProps<{ accountId: string; kind: 'followers' | 'following' }>()
const { t } = useI18n()
const { items, loading, loadingMore, error, failedMore, sentinel, loadMore } = useInfiniteList(() =>
  followList(props.accountId, props.kind)
)
</script>


<template>
  <section class="stack">
    <h2>{{ t(`profile.list.${kind}`) }}</h2>
    <LoadingState v-if="loading" />
    <p v-else-if="error && !items.length" class="error">{{ t('profile.list.loadFailed') }}</p>
    <p v-else-if="!items.length" class="state">
      <UsersIcon class="icon" />{{ t(kind === 'followers' ? 'profile.list.emptyFollowers' : 'profile.list.emptyFollowing') }}
    </p>
    <ul v-else class="list">
      <li v-for="p in items" :key="p.id">
        <RouterLink class="card card-link row person" :to="{ name: 'user-profile', params: { accountId: p.id } }">
          <UserAvatar :name="p.id" :image-id="p.avatarImageId" />
          <span class="grow">
            <strong>{{ p.displayName || p.id }}</strong>
            <span class="faint">@{{ p.id }}</span>
          </span>
        </RouterLink>
      </li>
    </ul>
    <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
    <p v-if="loadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
    <button v-else-if="failedMore" type="button" class="btn btn-sm" @click="loadMore">{{ t('common.state.retryLoad') }}</button>
  </section>
</template>

<style scoped>
.person {
  color: inherit;
}
.person .grow {
  display: flex;
  flex-direction: column;
}
</style>
