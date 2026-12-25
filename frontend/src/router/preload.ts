import type { Router } from 'vue-router'

/** 首頁載入完就會用到的頁面；其餘的點進去時才下載 */
const LIKELY = ['posts', 'books', 'post-detail', 'book-detail', 'user-profile', 'search', 'cart', 'notifications', 'me', 'me-posts', 'orders']

let preloading = 0
/** 背景下載失敗不必重新整理頁面（見 main.ts 的 vite:preloadError） */
export const isPreloading = () => preloading > 0

/** 瀏覽器閒置時先下載常用頁面的程式檔，之後切換頁面不用再等 */
export function preloadViews(router: Router) {
  if ((navigator as { connection?: { saveData?: boolean } }).connection?.saveData) return
  const run = async () => {
    for (const name of LIKELY) {
      const component = router.getRoutes().find((r) => r.name === name)?.components?.default
      if (typeof component !== 'function') continue // 已經載入過
      preloading += 1
      try {
        await (component as () => Promise<unknown>)()
      } catch {
        return // 可能斷線或剛部署新版，實際點進去時再處理
      } finally {
        preloading -= 1
      }
    }
  }
  const start = () => void run()
  // Safari 沒有 requestIdleCallback
  if ('requestIdleCallback' in window) window.requestIdleCallback(start, { timeout: 5000 })
  else setTimeout(start, 2000)
}
