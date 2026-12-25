import { queryOptions } from '@tanstack/vue-query'
import type {
  BookSearchResultDto,
  CommentDto,
  NotificationDto,
  PublicUserDto,
  ReadingPostDto,
  UserBookListingDetailDto,
  UserBookSummaryDto,
  UserSearchResultDto,
} from '@/api/types/secondReader'
import type { ListSource } from '@/composables/useInfiniteList'
import { isDemoMode } from '@/config/demoMode'
import { buildDemoBookDetail, demoBooks } from '@/data/demoMocks'
import { secondReaderService as api } from '@/services/secondReaderService'
import { useDemoDataStore } from '@/stores/demoData'
import { findCached, findCachedPost } from './changes'
import { STALE } from './client'
import { keys } from './keys'

/**
 * 所有讀取資料的定義（key、怎麼抓、多久算過期）。示範模式的資料也在這裡替換，頁面不需要分辨。
 */
const dataOf = async <T>(request: Promise<{ data: T }>) => (await request).data
const slice = <T>(items: T[], page: number, size: number) => items.slice((page - 1) * size, page * size)
const has = (text: string, needle: string) => text.toLowerCase().includes(needle.toLowerCase())
const demoPosts = () => useDemoDataStore().posts.map((p) => ({ ...p }))

// ---- 書籍 ----

export const bookList = (keyword: string): ListSource<UserBookSummaryDto> => ({
  queryKey: keys.bookList(keyword),
  staleTime: STALE.list,
  fetchPage: async (page, size) => {
    if (isDemoMode) return slice(demoBooks.filter((b) => [b.title, b.author, b.isbn].some((x) => has(x, keyword))), page, size)
    return dataOf(keyword ? api.searchBooks(keyword, page, size) : api.getBooks(page, size))
  },
})

/** 某人的書；不給 status 代表全部（只有本人看得到未上架的） */
export const userBooks = (accountId: string, status?: string) =>
  queryOptions({
    queryKey: keys.userBooks(accountId, status),
    enabled: !!accountId,
    staleTime: STALE.list,
    queryFn: async () =>
      isDemoMode ? demoBooks.filter((b) => b.sellerAccountId === accountId) : dataOf(api.getBooksByAccountId(accountId, status)),
  })

/** 列表只有摘要：沒有的欄位留空，由頁面隱藏 */
const summaryAsDetail = (b: UserBookSummaryDto): UserBookListingDetailDto => ({
  userBookId: b.userBookId,
  bookCondition: b.bookCondition ?? '',
  sellerPayMethods: [],
  sellerDeliveryMethods: [],
  price: b.price,
  userBookStatus: b.userBookStatus,
  createdAt: '',
  sellerAccountId: b.sellerAccountId,
  photoIds: b.coverImageId ? [b.coverImageId] : [],
  waitingCount: 0,
  savedByMe: false,
  inMyCart: false,
  inMyQueue: false,
  book: b,
})

export const bookDetail = (id: string) =>
  queryOptions({
    queryKey: keys.book(id),
    enabled: !!id,
    queryFn: async (): Promise<UserBookListingDetailDto | null> => {
      if (!isDemoMode) return dataOf(api.getBookById(id))
      const summary = demoBooks.find((b) => b.userBookId === id)
      return summary ? buildDemoBookDetail(summary) : null
    },
    placeholderData: () => {
      const summary = findCached<UserBookSummaryDto>([keys.books, keys.savedBooks], (b) => b.userBookId === id && !!b.title)
      return summary && summaryAsDetail(summary)
    },
  })

// ---- 貼文 ----

export const postFeed = (): ListSource<ReadingPostDto> => ({
  queryKey: keys.feed,
  staleTime: STALE.list,
  fetchPage: async (page, size) => (isDemoMode ? slice(demoPosts(), page, size) : dataOf(api.getPosts(page, size))),
})

export const userPosts = (accountId: string): ListSource<ReadingPostDto> => ({
  queryKey: keys.userPosts(accountId),
  enabled: !!accountId,
  staleTime: STALE.list,
  fetchPage: async (page, size) =>
    isDemoMode
      ? slice(demoPosts().filter((p) => p.accountId === accountId), page, size)
      : dataOf(api.getPostsByAccountId(accountId, page, size)),
})

export const postDetail = (id: string) =>
  queryOptions({
    queryKey: keys.post(id),
    enabled: !!id,
    queryFn: async (): Promise<ReadingPostDto | null> =>
      isDemoMode ? (demoPosts().find((p) => p.id === id) ?? null) : dataOf(api.getPostById(id)),
    placeholderData: () => findCachedPost(id),
  })

export const postComments = (postId: string): ListSource<CommentDto> => ({
  queryKey: keys.rootComments(postId),
  enabled: !!postId,
  fetchPage: async (page, size) => (isDemoMode ? [] : dataOf(api.getPostComments(postId, page, size))),
})

export const commentReplies = (postId: string, rootId: string, enabled: boolean) =>
  queryOptions({
    queryKey: keys.replies(postId, rootId),
    enabled,
    queryFn: () => dataOf(api.getChildComments(rootId)),
  })

// ---- 搜尋 ----

export const searchPosts = (q: string, enabled = true): ListSource<ReadingPostDto> => ({
  queryKey: keys.searchTab('posts', q),
  enabled: enabled && !!q,
  staleTime: STALE.list,
  fetchPage: async (page, size) =>
    isDemoMode ? slice(demoPosts().filter((p) => has(p.title, q) || has(p.content, q)), page, size) : dataOf(api.searchPosts(q, page, size)),
})

/** 示範模式：同一個 ISBN 合併成一筆書目並計算上架數 */
function demoCatalog(q: string) {
  const byIsbn = new Map<string, BookSearchResultDto>()
  for (const b of demoBooks) {
    if (!has(b.title, q)) continue
    const cur = byIsbn.get(b.isbn)
    if (cur) cur.listedCount += 1
    else byIsbn.set(b.isbn, { id: b.isbn, title: b.title, author: b.author, isbn: b.isbn, bookCategory: b.bookCategory, listedCount: 1 })
  }
  return [...byIsbn.values()]
}

export const searchBooks = (q: string, enabled = true): ListSource<BookSearchResultDto> => ({
  queryKey: keys.searchTab('books', q),
  enabled: enabled && !!q,
  staleTime: STALE.list,
  fetchPage: async (page, size) => (isDemoMode ? slice(demoCatalog(q), page, size) : dataOf(api.searchBookCatalog(q, page, size))),
})

export const searchUsers = (q: string, enabled = true): ListSource<UserSearchResultDto> => ({
  queryKey: keys.searchTab('users', q),
  enabled: enabled && !!q,
  staleTime: STALE.list,
  fetchPage: async (page, size) => (isDemoMode ? [] : dataOf(api.searchUsers(q, page, size))),
})

export const searchSummary = (q: string) =>
  queryOptions({
    queryKey: keys.searchSummary(q),
    enabled: !!q,
    staleTime: STALE.list,
    queryFn: async () =>
      isDemoMode
        ? { posts: demoPosts().filter((p) => has(p.title, q) || has(p.content, q)).length, books: demoCatalog(q).length, users: 0 }
        : dataOf(api.getSearchSummary(q)),
  })

// ---- 使用者 ----

export const publicUser = (accountId: string) =>
  queryOptions({
    queryKey: keys.user(accountId),
    enabled: !!accountId,
    staleTime: STALE.slow,
    queryFn: async (): Promise<PublicUserDto> =>
      isDemoMode
        ? {
            accountId,
            createdAt: new Date().toISOString(),
            userProfile: { displayName: accountId, bio: '' },
            postCount: demoPosts().filter((p) => p.accountId === accountId).length,
            followerCount: 0,
            followingCount: 0,
          }
        : dataOf(api.getUserByAccountId(accountId)),
  })

export interface Person {
  id: string // accountId
  displayName: string
  avatarImageId?: string | null
}

export const followList = (accountId: string, kind: 'followers' | 'following'): ListSource<Person> => ({
  queryKey: keys.follow(accountId, kind),
  enabled: !!accountId,
  staleTime: STALE.list,
  fetchPage: async (page, size) => {
    if (isDemoMode) return []
    if (kind === 'followers') {
      const rows = await dataOf(api.getUserFollowers(accountId, page, size))
      return rows.map((f) => ({ id: f.followerAccountId, displayName: f.followerDisplayName, avatarImageId: f.followerAvatarImageId }))
    }
    const rows = await dataOf(api.getUserFollowings(accountId, page, size))
    return rows.map((f) => ({ id: f.followedAccountId, displayName: f.followedDisplayName, avatarImageId: f.followedAvatarImageId }))
  },
})

// ---- 自己的資料（`enabled` 傳入是否已登入） ----

export const myCart = (enabled: boolean) =>
  queryOptions({
    queryKey: keys.cart,
    enabled: enabled && !isDemoMode,
    queryFn: () => dataOf(api.getCart()),
  })

export const mySavedBooks = (enabled: boolean) =>
  queryOptions({
    queryKey: keys.savedBooks,
    enabled,
    staleTime: STALE.slow,
    queryFn: async () => (isDemoMode ? [] : dataOf(api.getSavedBooks())),
  })

export const mySavedPosts = (enabled: boolean) =>
  queryOptions({
    queryKey: keys.savedPosts,
    enabled,
    staleTime: STALE.list,
    queryFn: async () =>
      isDemoMode ? demoPosts().filter((p) => p.savedByMe).map((post) => ({ post, userAccountId: '' })) : dataOf(api.getSavedPosts()),
  })

export const myOrders = (enabled: boolean) =>
  queryOptions({ queryKey: keys.orders, enabled, queryFn: async () => (isDemoMode ? [] : dataOf(api.getOrders())) })

export const mySales = (enabled: boolean, status?: string) =>
  queryOptions({ queryKey: keys.salesBy(status), enabled, queryFn: async () => (isDemoMode ? [] : dataOf(api.getSales(status))) })

export const myWaiting = (enabled: boolean) =>
  queryOptions({ queryKey: keys.waiting, enabled, queryFn: async () => (isDemoMode ? [] : dataOf(api.getMyWaitingBooks())) })

export const myNotifications = (enabled: boolean, unReadOnly: boolean): ListSource<NotificationDto> => ({
  queryKey: keys.notificationList(unReadOnly),
  enabled,
  fetchPage: async (page, size) => (isDemoMode ? [] : dataOf(api.getNotifications(unReadOnly, page, size))),
})
