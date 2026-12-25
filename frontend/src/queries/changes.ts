import type { QueryKey } from '@tanstack/vue-query'
import type { ReadingPostDto } from '@/api/types/secondReader'
import { queryClient } from './client'
import { keys } from './keys'

/** 讓資料失效：畫面上的立刻重抓（回傳的 Promise 會等它），其他的下次進入時在背景更新 */
const invalidate = (...targets: QueryKey[]) =>
  Promise.all(targets.map((queryKey) => queryClient.invalidateQueries({ queryKey }))).then(() => undefined)

/** 每種操作會影響哪些資料。修改資料的程式只需要呼叫對應的一個函式。 */
export const changed = {
  /** 發文、編輯、刪除貼文（作者的貼文數也會變） */
  post: () => invalidate(keys.posts, keys.search, keys.savedPosts, keys.users),
  savedPosts: () => invalidate(keys.savedPosts),
  /** 留言、回覆、編輯、刪除留言（貼文上有留言數） */
  comments: (postId: string) => invalidate(keys.comments(postId), keys.posts, keys.searchPosts),
  /** 上架、編輯、下架、刪除書籍 */
  book: () => invalidate(keys.books, keys.search, keys.savedBooks),
  savedBook: (userBookId: string) => invalidate(keys.savedBooks, keys.book(userBookId)),
  /** 購物車、排隊、下單與訂單狀態 */
  trade: () => invalidate(keys.books, keys.cart, keys.orders, keys.sales, keys.waiting, keys.notifications),
  notifications: () => invalidate(keys.notifications),
  follow: () => invalidate(keys.users, keys.follows, ['search', 'users']),
  /** 自己的顯示名稱等出現在很多地方，全部更新 */
  profile: () => queryClient.invalidateQueries(),
}

type Entity = Record<string, unknown>

/** 走訪一筆快取資料（單筆、陣列、分頁列表、收藏的 `{ post }` / `{ book }`），套用 `fn`；回傳 null 代表移除 */
function mapEntities(data: unknown, fn: (item: Entity) => Entity | null): unknown {
  if (Array.isArray(data)) return data.map((x) => mapEntities(x, fn)).filter((x) => x !== null)
  if (!data || typeof data !== 'object') return data
  const obj = data as Entity
  if (Array.isArray(obj.pages)) return { ...obj, pages: obj.pages.map((p) => mapEntities(p, fn)) }
  for (const wrapper of ['post', 'book'] as const) {
    if (obj[wrapper] && 'userAccountId' in obj) {
      const inner = fn(obj[wrapper] as Entity)
      return inner && (inner === obj[wrapper] ? obj : { ...obj, [wrapper]: inner })
    }
  }
  return fn(obj)
}

const POST_SOURCES: QueryKey[] = [keys.posts, keys.searchPosts, keys.savedPosts]

/** 更新所有快取（列表、搜尋、收藏、詳情）中的同一篇貼文 */
export function patchPost(id: string, patch: Partial<ReadingPostDto>) {
  for (const queryKey of POST_SOURCES) {
    queryClient.setQueriesData({ queryKey }, (data: unknown) =>
      mapEntities(data, (p) => (p.id === id ? { ...p, ...patch } : p))
    )
  }
}

/**
 * 停止正在背景更新的貼文資料並回傳「重新更新」的函式。
 * 不停的話，操作前就送出的請求晚回來時，會把畫面蓋回操作前的樣子。
 */
export async function pausePostRefreshes() {
  const running = POST_SOURCES.flatMap((queryKey) =>
    queryClient.getQueryCache().findAll({ queryKey, fetchStatus: 'fetching', predicate: (q) => q.state.data !== undefined })
  )
  await Promise.all(running.map((q) => queryClient.cancelQueries({ queryKey: q.queryKey, exact: true })))
  return () => running.forEach((q) => void queryClient.invalidateQueries({ queryKey: q.queryKey, exact: true }))
}

/** 刪除後先從各列表拿掉，不必等重新抓取 */
export const removePost = (id: string) => removeFromLists(POST_SOURCES, 'id', id)
export const removeBook = (userBookId: string) => removeFromLists([keys.books, keys.savedBooks], 'userBookId', userBookId)

function removeFromLists(sources: QueryKey[], idField: string, id: string) {
  for (const queryKey of sources) {
    queryClient.setQueriesData({ queryKey, predicate: (q) => q.queryKey[1] !== 'detail' }, (data: unknown) =>
      mapEntities(data, (x) => (x[idField] === id ? null : x))
    )
  }
}

/** 在已載入的列表中找一筆，讓詳情頁在資料回來前先有內容可以顯示 */
export function findCached<T>(sources: QueryKey[], match: (item: T) => boolean): T | undefined {
  let found: T | undefined
  for (const queryKey of sources) {
    for (const [, data] of queryClient.getQueriesData({ queryKey })) {
      mapEntities(data, (x) => {
        if (!found && match(x as T)) found = x as T
        return x
      })
      if (found) return found
    }
  }
}
export const findCachedPost = (id: string) => findCached<ReadingPostDto>(POST_SOURCES, (p) => p.id === id)
