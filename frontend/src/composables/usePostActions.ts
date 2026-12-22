import { useRouter } from 'vue-router'
import { secondReaderService } from '@/services/secondReaderService'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { notify } from '@/utils/toast'

/** 按讚與收藏（貼文卡片與詳情頁共用）。回傳更新後的貼文；沒變動回傳 null。 */
export function usePostActions() {
  const router = useRouter()
  const authStore = useAuthStore()
  const demoData = useDemoDataStore()
  const busy = new Set<string>()

  async function run(post: ReadingPostDto, action: () => Promise<ReadingPostDto>, fallback: string) {
    if (!authStore.isLoggedIn) {
      void router.push('/login')
      return null
    }
    // 同一篇的上一個請求還沒回來就忽略，避免連點讓畫面與後端不一致
    if (busy.has(post.id)) return null
    busy.add(post.id)
    try {
      return await action()
    } catch (err) {
      notify.error(errorMessage(err, fallback))
      return null
    } finally {
      busy.delete(post.id)
    }
  }

  function toggleLike(post: ReadingPostDto) {
    if (isDemoMode) return Promise.resolve(demoData.toggleLike(post.id))
    return run(post, async () => {
      const { data } = await secondReaderService.likePost(post.id, post.likedByMe ? -1 : 1)
      return data
    }, 'posts.actionFailed')
  }

  function toggleSave(post: ReadingPostDto) {
    if (isDemoMode) return Promise.resolve(demoData.toggleSave(post.id))
    return run(post, async () => {
      if (post.savedByMe) await secondReaderService.unsavePost(post.id)
      else await secondReaderService.savePost(post.id)
      return { ...post, savedByMe: !post.savedByMe }
    }, 'posts.card.saveFailed')
  }

  return { toggleLike, toggleSave }
}
