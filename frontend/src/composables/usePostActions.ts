import { useRouter } from 'vue-router'
import { secondReaderService } from '@/services/secondReaderService'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'
import { errorMessage } from '@/i18n/errors'
import { notify } from '@/utils/toast'

/**
 * 按讚與收藏（貼文卡片與詳情頁共用）。回傳更新後的貼文；沒變動回傳 null。
 * 兩個動作互相獨立：按讚還沒回來時也可以收藏，所以各自只更新自己的欄位。
 * 點下去先更新畫面（直接改傳入的 post），不等伺服器；失敗再還原。
 */
export function usePostActions() {
  const router = useRouter()
  const authStore = useAuthStore()
  const demoData = useDemoDataStore()
  const busy = new Set<string>()

  async function run(
    kind: 'like' | 'save',
    post: ReadingPostDto,
    optimistic: Partial<ReadingPostDto>,
    action: () => Promise<Partial<ReadingPostDto> | void>,
    fallback: string
  ) {
    if (!(await authStore.ready())) {
      void router.push('/login')
      return null
    }
    // 同一篇的同一個動作還沒回來就忽略，避免連點讓畫面與後端不一致
    const key = `${kind}:${post.id}`
    if (busy.has(key)) return null
    busy.add(key)
    const before: Partial<ReadingPostDto> =
      kind === 'like' ? { likedByMe: post.likedByMe, likes: post.likes } : { savedByMe: post.savedByMe }
    Object.assign(post, optimistic)
    try {
      Object.assign(post, await action())
      return { ...post }
    } catch (err) {
      Object.assign(post, before)
      notify.error(errorMessage(err, fallback))
      return null
    } finally {
      busy.delete(key)
    }
  }

  function toggleLike(post: ReadingPostDto) {
    if (isDemoMode) return Promise.resolve(demoData.toggleLike(post.id))
    const liked = !post.likedByMe
    const optimistic = { likedByMe: liked, likes: Math.max(0, post.likes + (liked ? 1 : -1)) }
    return run('like', post, optimistic, async () => {
      const { data } = await secondReaderService.likePost(post.id, liked ? 1 : -1)
      return { likedByMe: data.likedByMe, likes: data.likes }
    }, 'posts.actionFailed')
  }

  function toggleSave(post: ReadingPostDto) {
    if (isDemoMode) return Promise.resolve(demoData.toggleSave(post.id))
    const saved = !post.savedByMe
    return run('save', post, { savedByMe: saved }, async () => {
      if (saved) await secondReaderService.savePost(post.id)
      else await secondReaderService.unsavePost(post.id)
    }, 'posts.card.saveFailed')
  }

  return { toggleLike, toggleSave }
}
