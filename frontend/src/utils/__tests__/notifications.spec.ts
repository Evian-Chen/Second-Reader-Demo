import { describe, expect, it } from 'vitest'
import type { NotificationDto } from '@/api/types/secondReader'
import { decodeRouteGuid } from '../routeObfuscation'
import {
  KNOWN_NOTIFICATION_TYPES,
  notificationLink,
  notificationParams,
  notificationTypeKey,
} from '../notifications'

function note(type: string, params: Record<string, unknown> = {}, actor = 'bob'): NotificationDto {
  return {
    id: 'n1',
    notificationType: type,
    actorAccountId: actor,
    params,
    createdAt: '2026-12-15T00:00:00Z',
    readAt: null,
    unRead: true,
  } as unknown as NotificationDto
}

describe('notificationTypeKey', () => {
  it('maps every known type to its own key', () => {
    for (const t of KNOWN_NOTIFICATION_TYPES) expect(notificationTypeKey(note(t))).toBe(`notification.types.${t}`)
  })

  it('uses the generic key for types this client does not know yet', () => {
    expect(notificationTypeKey(note('SomethingNew'))).toBe('notification.types.unknown')
  })
})

describe('notificationParams', () => {
  it('exposes actor, book title and post title', () => {
    expect(notificationParams(note('OrderRequest', { bookTitle: 'Dune', postTitle: 'Post' }, 'alice'))).toMatchObject({
      actor: 'alice',
      bookTitle: 'Dune',
      postTitle: 'Post',
    })
  })

  it('joins several book titles', () => {
    expect(notificationParams(note('OrderCreated', { bookTitles: ['A', 'B'] })).books).toBe('《A》、《B》')
  })

  it('tolerates missing, empty or wrongly typed params', () => {
    const p = notificationParams(note('OrderCreated', { bookTitle: 42, bookTitles: 'nope' }))
    expect(p.bookTitle).toBe('')
    expect(p.books).toBe('')
    expect(notificationParams({ ...note('WelcomeMsg'), params: undefined } as unknown as NotificationDto).postTitle).toBe('')
  })

  it('drops blank titles', () => {
    expect(notificationParams(note('OrderCreated', { bookTitles: ['A', '', 7, 'C'] })).books).toBe('《A》、《C》')
  })
})

describe('notificationLink', () => {
  it.each(['OrderCreated', 'OrderAccepted', 'OrderRejected', 'OrderCompletedBySeller'])('%s goes to orders', (t) => {
    expect(notificationLink(note(t))).toEqual({ name: 'orders' })
  })

  it.each(['OrderRequest', 'OrderCompletedByBuyer'])('%s goes to the sell tab of orders', (t) => {
    expect(notificationLink(note(t))).toEqual({ name: 'orders', query: { tab: 'sell' } })
  })

  it('a promotion goes to the cart', () => {
    expect(notificationLink(note('WaitlistAccepted'))).toEqual({ path: '/cart' })
  })

  it.each(['WaitlistCanceled', 'CartItemExpired'])('%s goes to the book page with an obfuscated id', (t) => {
    const link = notificationLink(note(t, { userBookId: 'abc-123' })) as { name: string; params: { userBookId: string } }
    expect(link.name).toBe('book-detail')
    expect(decodeRouteGuid(link.params.userBookId)).toBe('abc-123')
  })

  it('has no destination when the id is missing', () => {
    expect(notificationLink(note('CartItemExpired'))).toBeNull()
    expect(notificationLink(note('PostLiked'))).toBeNull()
  })

  it.each(['PostLiked', 'InformPostCreaterNewComment', 'InformRootCommentCreaterNewComment'])('%s goes to the post', (t) => {
    const link = notificationLink(note(t, { postId: 'p-1' })) as { name: string; params: { postId: string } }
    expect(link.name).toBe('post-detail')
    expect(decodeRouteGuid(link.params.postId)).toBe('p-1')
  })

  it('a new follower goes to that follower profile', () => {
    expect(notificationLink(note('UserFollowed', {}, 'carol'))).toEqual({ name: 'user-profile', params: { accountId: 'carol' } })
  })

  it('welcome and unknown types do not navigate', () => {
    expect(notificationLink(note('WelcomeMsg'))).toBeNull()
    expect(notificationLink(note('SomethingNew'))).toBeNull()
  })
})
