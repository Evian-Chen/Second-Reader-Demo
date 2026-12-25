import { QueryObserver } from '@tanstack/vue-query'
import { beforeEach, describe, expect, it, vi } from 'vitest'

vi.mock('@/config/demoMode', () => ({ isDemoMode: false }))

import type { ReadingPostDto, UserBookListingDetailDto } from '@/api/types/secondReader'
import { changed, findCachedPost, patchPost, removeBook, removePost } from '../changes'
import { queryClient, setCacheOwner } from '../client'
import { keys } from '../keys'
import { bookDetail } from '../options'

const page = (...items: unknown[]) => ({ pages: [items], pageParams: [1] })
const stale = (key: readonly unknown[]) => queryClient.getQueryState(key)!.isInvalidated
const seed = (...list: (readonly unknown[])[]) => list.forEach((k) => queryClient.setQueryData(k, {}))

beforeEach(() => queryClient.clear())

describe('switching accounts', () => {
  it('keeps the cache while the first sign-in check finishes, then drops it whenever the account changes', () => {
    seed(keys.feed)
    setCacheOwner('alice')
    expect(queryClient.getQueryData(keys.feed)).toBeDefined()

    seed(keys.cart, keys.orders)
    setCacheOwner('alice') // 重新確認登入狀態：同一個人，不清
    expect(queryClient.getQueryData(keys.cart)).toBeDefined()

    setCacheOwner(null) // 登出
    expect(queryClient.getQueryCache().getAll()).toHaveLength(0)

    seed(keys.feed)
    setCacheOwner('bob') // 訪客看到的按讚狀態不屬於 bob
    expect(queryClient.getQueryCache().getAll()).toHaveLength(0)
  })
})

describe('signing out while a page is open', () => {
  it('blanks what is on screen and ignores the answer to the old account’s request', async () => {
    setCacheOwner('carol')
    let finish!: (v: string) => void
    const queryFn = vi
      .fn()
      .mockResolvedValueOnce('carol’s data')
      .mockReturnValueOnce(new Promise((r) => (finish = r)))
      .mockResolvedValueOnce('guest data')
    const observer = new QueryObserver(queryClient, { queryKey: ['x'], queryFn })
    const stop = observer.subscribe(() => undefined)
    await vi.waitFor(() => expect(observer.getCurrentResult().data).toBe('carol’s data'))
    void observer.refetch() // carol 的更新還在路上

    setCacheOwner(null)
    expect(observer.getCurrentResult().data).toBeUndefined()
    finish('carol’s data')
    await vi.waitFor(() => expect(observer.getCurrentResult().data).toBe('guest data'))
    stop()
  })
})

describe('invalidation after a change', () => {
  it('a trade refreshes books, queue, cart, orders and notifications but not posts', async () => {
    const affected = [keys.book('b'), keys.bookList(''), keys.waitlist('b'), keys.cart, keys.orders, keys.salesBy('Completed'), keys.waiting, keys.notificationList(true)]
    seed(...affected, keys.feed, keys.savedBooks)
    await changed.trade()
    expect(affected.map(stale)).toEqual(affected.map(() => true))
    expect(stale(keys.feed)).toBe(false)
    expect(stale(keys.savedBooks)).toBe(false)
  })

  it('a comment refreshes that post only for comments, plus the lists that show the count', async () => {
    seed(keys.rootComments('p'), keys.replies('p', 'r'), keys.rootComments('other'), keys.feed)
    await changed.comments('p')
    expect([keys.rootComments('p'), keys.replies('p', 'r'), keys.feed].map(stale)).toEqual([true, true, true])
    expect(stale(keys.rootComments('other'))).toBe(false)
  })

  it('posting changes the author’s post count too', async () => {
    seed(keys.userPosts('alice'), keys.user('alice'), keys.cart)
    await changed.post()
    expect([keys.userPosts('alice'), keys.user('alice'), keys.cart].map(stale)).toEqual([true, true, false])
  })
})

describe('editing cached entities', () => {
  const post = (id: string) => ({ id, title: id, likes: 0 }) as unknown as ReadingPostDto

  it('patches a post in lists, saved posts and detail', () => {
    queryClient.setQueryData(keys.feed, page(post('a'), post('b')))
    queryClient.setQueryData(keys.savedPosts, [{ post: post('a'), userAccountId: 'me' }])
    queryClient.setQueryData(keys.post('a'), post('a'))
    patchPost('a', { likes: 7 })
    expect(queryClient.getQueryData(keys.feed)).toMatchObject(page({ id: 'a', likes: 7 }, { id: 'b', likes: 0 }))
    expect(queryClient.getQueryData(keys.savedPosts)).toMatchObject([{ post: { likes: 7 }, userAccountId: 'me' }])
    expect(findCachedPost('a')?.likes).toBe(7)
  })

  it('a post linked to a book is not mistaken for a saved entry', () => {
    queryClient.setQueryData(keys.feed, page({ ...post('a'), book: { id: 'bk', title: '書' } }))
    patchPost('a', { likes: 1 })
    expect(queryClient.getQueryData(keys.feed)).toMatchObject(page({ id: 'a', likes: 1, book: { id: 'bk' } }))
  })

  it('removes deleted items from lists', () => {
    queryClient.setQueryData(keys.feed, page(post('a'), post('b')))
    queryClient.setQueryData(keys.userBooks('me'), [{ userBookId: 'x' }, { userBookId: 'y' }])
    queryClient.setQueryData(keys.savedBooks, [{ book: { userBookId: 'x' }, userAccountId: 'me' }])
    removePost('a')
    removeBook('x')
    expect(queryClient.getQueryData(keys.feed)).toEqual(page(post('b')))
    expect(queryClient.getQueryData(keys.userBooks('me'))).toEqual([{ userBookId: 'y' }])
    expect(queryClient.getQueryData(keys.savedBooks)).toEqual([])
  })
})

describe('book detail placeholder', () => {
  const placeholder = (id: string) => (bookDetail(id).placeholderData as () => UserBookListingDetailDto | undefined)()

  it('uses the summary already loaded by a list', () => {
    queryClient.setQueryData(keys.bookList(''), page({ userBookId: 'x', title: '挪威的森林', price: 180, userBookStatus: 'Listed', sellerAccountId: 's' }))
    expect(placeholder('x')).toMatchObject({ userBookId: 'x', price: 180, sellerAccountId: 's', book: { title: '挪威的森林' } })
  })

  it('is empty when the book has never been seen', () => {
    expect(placeholder('unknown')).toBeUndefined()
  })
})
