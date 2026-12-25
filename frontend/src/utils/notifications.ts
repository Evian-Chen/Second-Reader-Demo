import type { RouteLocationRaw } from 'vue-router'
import type { NotificationDto } from '@/api/types/secondReader'
import { encodeRouteGuid } from '@/utils/routeObfuscation'

const str = (v: unknown) => (typeof v === 'string' ? v : '')

/** 有翻譯文案的通知類型（與後端 NotificationType 一致） */
export const KNOWN_NOTIFICATION_TYPES = [
  'OrderCreated',
  'OrderRequest',
  'OrderAccepted',
  'OrderRejected',
  'OrderCompletedBySeller',
  'OrderCompletedByBuyer',
  'WaitlistAccepted',
  'WaitlistCanceled',
  'CartItemExpired',
  'InformPostCreaterNewComment',
  'InformRootCommentCreaterNewComment',
  'WelcomeMsg',
  'PostLiked',
  'UserFollowed',
] as const

/** 通知類型 → 翻譯 key（沒有對應就用 unknown） */
export function notificationTypeKey(n: NotificationDto): string {
  const known = (KNOWN_NOTIFICATION_TYPES as readonly string[]).includes(n.notificationType)
  return `notification.types.${known ? n.notificationType : 'unknown'}`
}

/** 給 i18n 的插值參數 */
export function notificationParams(n: NotificationDto): Record<string, string> {
  const p = n.params ?? {}
  const titles = Array.isArray(p.bookTitles) ? (p.bookTitles as unknown[]).map(str).filter(Boolean) : []
  return {
    actor: n.actorAccountId,
    bookTitle: str(p.bookTitle),
    postTitle: str(p.postTitle),
    books: titles.map((b) => `《${b}》`).join('、'),
  }
}

/** 點擊通知後要前往的頁面；沒有適合的目的地回傳 null */
export function notificationLink(n: NotificationDto): RouteLocationRaw | null {
  const p = n.params ?? {}
  switch (n.notificationType) {
    case 'OrderCreated':
    case 'OrderAccepted':
    case 'OrderRejected':
    case 'OrderCompletedBySeller':
      return { name: 'orders' }
    case 'OrderRequest':
    case 'OrderCompletedByBuyer':
      // 接受 / 拒絕 / 出貨都在訂單頁的「我的銷售」
      return { name: 'orders', query: { tab: 'sell' } }
    case 'WaitlistAccepted':
      return { path: '/cart' }
    case 'WaitlistCanceled':
    case 'CartItemExpired':
      return str(p.userBookId)
        ? { name: 'book-detail', params: { userBookId: encodeRouteGuid(str(p.userBookId)) } }
        : null
    case 'UserFollowed':
      return n.actorAccountId ? { name: 'user-profile', params: { accountId: n.actorAccountId } } : null
    case 'PostLiked':
    case 'InformPostCreaterNewComment':
    case 'InformRootCommentCreaterNewComment':
      return str(p.postId) ? { name: 'post-detail', params: { postId: encodeRouteGuid(str(p.postId)) } } : null
    default:
      return null
  }
}
