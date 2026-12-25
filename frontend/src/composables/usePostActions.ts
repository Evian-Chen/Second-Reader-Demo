import { useRouter } from 'vue-router'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { changed, patchPost, pausePostRefreshes } from '@/queries/changes'
import { secondReaderService } from '@/services/secondReaderService'
import { useAuthStore } from '@/stores/auth'
import { useDemoDataStore } from '@/stores/demoData'
import { notify } from '@/utils/toast'

/** 同一篇的同一個動作還沒回來就忽略，避免連點讓畫面與後端不一致 */
const busy = new Set<string>()

/**
 * 按讚與收藏（貼文卡片與詳情頁共用）。
 * 點下去先更新所有快取中的這篇貼文，不等伺服器；失敗再還原。
 * 兩個動作互相獨立：按讚還沒回來時也可以收藏，所以各自只更新自己的欄位。
 */
export function usePostActions() {
  const router = useRouter()
  const authStore = useAuthStore()
  const demoData = useDemoDataStore()

  async function run(
    key: string,
    postId: string,
    before: Partial<ReadingPostDto>,
    optimistic: Partial<ReadingPostDto>,
    action: () => Promise<Partial<ReadingPostDto> | void>,
    fallback: string
  ) {
    if (!(await authStore.ready())) {
      void router.push('/login')
      return
    }
    if (busy.has(key)) return
    busy.add(key)
    const resumeRefreshes = await pausePostRefreshes()
    patchPost(postId, optimistic)
    try {
      patchPost(postId, (await action()) ?? {})
    } catch (err) {
      patchPost(postId, before)
      notify.error(errorMessage(err, fallback))
    } finally {
      busy.delete(key)
      resumeRefreshes()
    }
  }

  async function toggleLike(post: ReadingPostDto) {
    if (isDemoMode) return patchPost(post.id, demoData.toggleLike(post.id) ?? {})
    const { likedByMe, likes } = post
    await run(
      `like:${post.id}`,
      post.id,
      { likedByMe, likes },
      { likedByMe: !likedByMe, likes: Math.max(0, likes + (likedByMe ? -1 : 1)) },
      async () => {
        const { data } = await secondReaderService.likePost(post.id, likedByMe ? -1 : 1)
        return { likedByMe: data.likedByMe, likes: data.likes }
      },
      'posts.actionFailed'
    )
  }

  async function toggleSave(post: ReadingPostDto) {
    if (isDemoMode) {
      patchPost(post.id, demoData.toggleSave(post.id) ?? {})
      return changed.savedPosts()
    }
    const { savedByMe } = post
    await run(
      `save:${post.id}`,
      post.id,
      { savedByMe },
      { savedByMe: !savedByMe },
      async () => {
        if (savedByMe) await secondReaderService.unsavePost(post.id)
        else await secondReaderService.savePost(post.id)
        void changed.savedPosts()
      },
      'posts.card.saveFailed'
    )
  }

  return { toggleLike, toggleSave }
}
