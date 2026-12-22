<script setup lang="ts">
import { UsersIcon } from '@heroicons/vue/24/outline'
import { watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import { useInfiniteList } from '@/composables/useInfiniteList'
import { secondReaderService } from '@/services/secondReaderService'
import { isDemoMode } from '@/config/demoMode'
import { demoProfileFollowStats, demoPublicProfiles } from '@/data/demoMocks'

/** 粉絲 / 追蹤中名單 */
const props = defineProps<{ accountId: string; kind: 'followers' | 'following' }>()
const { t } = useI18n()

interface Person {
  id: string // accountId
  displayName: string
}

async function fetchPage(page: number, pageSize: number): Promise<Person[]> {
  if (!props.accountId) return []
  if (isDemoMode) {
    const count = demoProfileFollowStats[props.accountId]?.[props.kind] ?? 0
    const all = Object.entries(demoPublicProfiles)
      .filter(([id]) => id !== props.accountId)
      .slice(0, count)
      .map(([id, p]) => ({ id, displayName: p.displayName }))
    return all.slice((page - 1) * pageSize, page * pageSize)
  }
  if (props.kind === 'followers') {
    const { data } = await secondReaderService.getUserFollowers(props.accountId, page, pageSize)
    return data.map((f) => ({ id: f.followerAccountId, displayName: f.followerDisplayName }))
  }
  const { data } = await secondReaderService.getUserFollowings(props.accountId, page, pageSize)
  return data.map((f) => ({ id: f.followedAccountId, displayName: f.followedDisplayName }))
}

const { items, loading, loadingMore, error, failedMore, sentinel, reset, retry } = useInfiniteList<Person>(fetchPage)

watch(() => [props.accountId, props.kind], () => void reset(), { immediate: true })
</script>

<template>
  <section class="stack">
    <h2>{{ t(`profile.list.${kind}`) }}</h2>
    <p v-if="loading" class="state">{{ t('common.state.loading') }}</p>
    <p v-else-if="error" class="error">{{ t('profile.list.loadFailed') }}</p>
    <p v-else-if="!items.length" class="state">
      <UsersIcon class="icon" />{{ t(kind === 'followers' ? 'profile.list.emptyFollowers' : 'profile.list.emptyFollowing') }}
    </p>
    <ul v-else class="list">
      <li v-for="p in items" :key="p.id">
        <RouterLink class="card card-link row person" :to="{ name: 'user-profile', params: { accountId: p.id } }">
          <span class="avatar">{{ p.id.slice(0, 1) }}</span>
          <span class="grow">
            <strong>{{ p.displayName || p.id }}</strong>
            <span class="faint">@{{ p.id }}</span>
          </span>
        </RouterLink>
      </li>
    </ul>
    <div ref="sentinel" class="sentinel" aria-hidden="true"></div>
    <p v-if="loadingMore" class="state">{{ t('common.state.loadingMore') }}</p>
    <button v-else-if="failedMore" type="button" class="btn btn-sm" @click="retry">{{ t('common.state.retryLoad') }}</button>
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
