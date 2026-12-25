import { listQuery } from '@/composables/useInfiniteList'
import { queryClient } from './client'
import { bookDetail, bookWaitlist, postComments } from './options'

/** 滑鼠停留一小段時間（或手指按下）就先抓資料，點進去時通常已經準備好；只是滑過不會送請求 */
const HOVER_DELAY = 80

function intent(run: () => void) {
  let timer: ReturnType<typeof setTimeout> | undefined
  return {
    onPointerenter: (e: PointerEvent) => {
      if (e.pointerType === 'mouse') timer = setTimeout(run, HOVER_DELAY)
    },
    onPointerleave: () => clearTimeout(timer),
    onPointerdown: () => {
      clearTimeout(timer)
      run()
    },
  }
}

/** 用法：`v-bind="prefetchBook(id)"` */
export const prefetchBook = (id: string) =>
  intent(() => {
    void queryClient.prefetchQuery(bookDetail(id))
    void queryClient.prefetchQuery(bookWaitlist(id))
  })

/** 貼文內容列表已經有了，要等的是留言 */
export const prefetchPost = (id: string) => intent(() => void queryClient.prefetchInfiniteQuery(listQuery(postComments(id))))
