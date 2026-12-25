import { useQuery } from '@tanstack/vue-query'
import { computed, ref } from 'vue'
import { useRouter } from 'vue-router'
import { errorMessage } from '@/i18n/errors'
import { changed } from '@/queries/changes'
import { queryClient } from '@/queries/client'
import { publicUser } from '@/queries/options'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { demoBlocked } from '@/utils/demo'
import { notify } from '@/utils/toast'

/** 某位使用者的公開資料與追蹤 / 取消追蹤（個人頁與貼文詳情共用） */
export function useFollow(accountId: () => string) {
  const router = useRouter()
  const authStore = useAuthStore()
  const query = useQuery(computed(() => publicUser(accountId())))
  const busy = ref(false)
  const isFollowing = computed(() => !!query.data.value?.isFollowing)

  async function toggle() {
    if (demoBlocked()) return
    if (!authStore.isLoggedIn) {
      void router.push('/login')
      return
    }
    const id = accountId()
    const follow = !isFollowing.value
    busy.value = true
    try {
      if (follow) await secondReaderService.followUser(id)
      else await secondReaderService.unfollowUser(id)
      queryClient.setQueryData(publicUser(id).queryKey, (u) =>
        u && { ...u, isFollowing: follow, followerCount: Math.max(0, u.followerCount + (follow ? 1 : -1)) }
      )
      void changed.follow()
    } catch (err) {
      notify.error(errorMessage(err, 'profile.actionFailed'))
    } finally {
      busy.value = false
    }
  }

  return { user: query.data, error: query.error, loading: query.isLoading, isFollowing, busy, toggle }
}
