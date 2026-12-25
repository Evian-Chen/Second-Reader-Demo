import { QueryClient } from '@tanstack/vue-query'
import { nextTick } from 'vue'

const SECOND = 1000

/** 多久內直接使用快取、不重抓。超過時先顯示舊資料，同時在背景更新。 */
export const STALE = {
  /** 會被別人改變、影響交易的資料：只用來合併同時發生的請求與預先載入 */
  live: 5 * SECOND,
  /** 市集、貼文、搜尋等列表 */
  list: 30 * SECOND,
  /** 他人公開資料、自己的收藏（自己的操作會主動讓它失效） */
  slow: 60 * SECOND,
}

/** 快取只放在記憶體；重新整理頁面就會重抓 */
export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: STALE.live,
      retry: false, // 失敗立即顯示錯誤；後端喚醒時請求會等待，不會失敗
      refetchOnWindowFocus: false,
      networkMode: 'always', // 離線時直接失敗並顯示錯誤，而不是無限等待
    },
  },
})

let owner: string | null | undefined

/**
 * 快取屬於哪個帳號（null = 未登入）。帳號改變時清空，避免看到前一個人的購物車、訂單或按讚狀態。
 * 第一次確認登入狀態不清：在那之前送出的請求帶的就是同一個身分。
 */
export function setCacheOwner(next: string | null) {
  const changed = owner !== undefined && owner !== next
  owner = next
  if (!changed) return
  // 包含進行中的請求與還顯示在畫面上的資料（例如在另一個分頁登出）
  queryClient.getQueryCache().getAll().forEach((query) => query.reset())
  queryClient.removeQueries({ predicate: (query) => query.getObserversCount() === 0 })
  // 等畫面更新「是否已登入」後再重抓，登出時才不會去抓需要登入的資料
  void nextTick(() => queryClient.refetchQueries({ type: 'active' }))
}
