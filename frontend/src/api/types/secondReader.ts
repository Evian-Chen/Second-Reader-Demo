export interface UserProfileDto {
  displayName?: string
  bio?: string
}

export interface UserDto {
  accountId: string
  avatarImageId?: string | null
  /** 重要通知是否同時寄到 email */
  emailNotifications: boolean
  email: string
  isSuspicious: boolean
  createdAt: string
  instagramAccount: string
  threadsAccount: string
  userProfile?: UserProfileDto | null
}

/** 他人可見的使用者資料（無 email；IG / Threads 僅本人或有買賣關係才有值，否則為 null） */
export interface PublicUserDto {
  accountId: string
  avatarImageId?: string | null
  createdAt: string
  instagramAccount?: string | null
  threadsAccount?: string | null
  userProfile?: UserProfileDto | null
  isFollowing?: boolean
  postCount: number
  followerCount: number
  followingCount: number
}

export interface UserSearchResultDto {
  accountId: string
  avatarImageId?: string | null
  displayName: string
  bio: string
  followerCount: number
  followingCount: number
  isFollowing: boolean
}

export interface BookSearchResultDto {
  id: string
  title: string
  author: string
  isbn: string
  bookCategory: string
  listedCount: number
}

export interface UserFollowDto {
  followerId: string
  followedId: string
  followerAccountId: string
  followedAccountId: string
  followerDisplayName: string
  followedDisplayName: string
  followerAvatarImageId?: string | null
  followedAvatarImageId?: string | null
  createdAt: string
}

export interface UserBookSummaryDto {
  userBookId: string
  isbn: string
  title: string
  author: string
  description: string
  bookCategory: string
  userBookStatus: string
  sellerAccountId: string
  price: number
  /** 第一張書況照片；沒有照片為 null */
  coverImageId?: string | null
  /** 部分列表 API 可帶，用於顯示成新度標籤 */
  bookCondition?: string
}

export interface ReadingPostDto {
  id: string
  title: string
  content: string
  rating: number
  likes: number
  commentCount: number
  createdAt?: string
  updatedAt: string
  accountId: string
  /** 作者的頭像 */
  avatarImageId?: string | null
  /** 目前登入者是否已按讚（後端計算；示範模式沒有） */
  likedByMe?: boolean
  savedByMe?: boolean
  bookId?: string | null
  book?: { id: string; title: string; author: string; isbn: string; listedCount?: number } | null
}

/** 與後端 SavedPostDto 對應 */
export interface SavedPostDto {
  post: ReadingPostDto
  userAccountId: string
}

/** 與後端 SavedBookDto 對應 */
export interface SavedBookDto {
  book: UserBookSummaryDto
  userAccountId: string
}

export type PayMethod = 'Undefined' | 'Cash' | 'BankTransfer' | 'Other'
export type DeliveryMethod = 'Undefined' | 'FaceToFace' | 'Mail' | 'ConvenienceStore' | 'Other'

/** 與後端 UserBookListingDetailDto 對應 */
export interface UserBookListingDetailDto {
  userBookId: string
  bookCondition: string
  sellerPayMethods: PayMethod[]
  sellerDeliveryMethods: DeliveryMethod[]
  price: number
  userBookStatus: string
  createdAt: string
  sellerAccountId: string
  sellerAvatarImageId?: string | null
  /** 書況照片（依顯示順序） */
  photoIds: string[]
  /** 正在排隊的人數 */
  waitingCount: number
  /** 目前登入者的狀態；未登入一律 false */
  savedByMe: boolean
  inMyCart: boolean
  inMyQueue: boolean
  book: UserBookSummaryDto
}

export interface CartItemListingDto {
  cartId: string
  userBookId: string
  price: number
  bookCondition?: string
  /** 若空陣列或缺省，前端顯示全部選項。 */
  sellerPayMethods?: PayMethod[]
  sellerDeliveryMethods?: DeliveryMethod[]
  buyerPayMethod?: PayMethod
  buyerDeliveryMethod?: DeliveryMethod
  /** 保留期限（ISO, UTC） */
  expiresAt?: string
  sellerAccountId: string
  userBookStatus: string
  book: UserBookSummaryDto
}

export interface CheckoutMethods {
  paymentMethod: PayMethod
  deliveryMethod: DeliveryMethod
}

export interface CheckoutCartPayload {
  /** 給賣家的備註（選填，上限 500 字） */
  note?: string
  bookMethodsPair: Record<string, CheckoutMethods>
}

export interface CartDto {
  id: string
  createdAt: string
  accountId: string
  cartItems: CartItemListingDto[]
}

export interface SearchSummaryDto {
  posts: number
  books: number
  users: number
}

export interface CreateReadingPostPayload {
  title: string
  content: string
  rating: number
  /** 關聯書目（可選；來自書目搜尋 /api/books/catalog）。編輯時未帶代表移除關聯。 */
  bookId?: string | null
}

/** 編輯貼文為全覆蓋，與建立相同欄位 */
export type UpdateReadingPostPayload = CreateReadingPostPayload

/** 書目（與後端 CatalogBookDto 對應；欄位名稱 ISBN 全大寫） */
export interface CatalogBookDto {
  id: string
  title: string
  author: string
  isbn: string
  bookCategory: string
}

/** 編輯上架書籍（全覆蓋；注意後端欄位 bookCondition 為小駝峰） */
export interface UpdateUserBookPayload {
  bookCondition: 'New' | 'LikelyNew' | 'Good' | 'Fair' | 'Poor' | 'Bad'
  sellerPayMethods: ('Cash' | 'BankTransfer' | 'Other')[]
  sellerDeliveryMethods: ('FaceToFace' | 'Mail' | 'ConvenienceStore' | 'Other')[]
  price: number
  userBookStatus: 'Listed' | 'Drafted' | 'Delisted'
  createdAt?: string
}

/** 後端 POST /api/books/isbn 回傳，供上架表單預填 */
export interface GoogleBookResultDto {
  title: string
  authors: string[]
  isbn: string
  previewLink: string
}

export interface UploadUserBookPayload {
  bookCondition: 'New' | 'LikelyNew' | 'Good' | 'Fair' | 'Poor' | 'Bad'
  sellerPayMethods: ('Cash' | 'BankTransfer' | 'Other')[]
  sellerDeliveryMethods: ('FaceToFace' | 'Mail' | 'ConvenienceStore' | 'Other')[]
  price: number
  userBookStatus: 'Listed' | 'Drafted'
  createdAt: string
  book: {
    userBookId?: string
    isbn: string
    title: string
    author: string
    description: string
    bookCategory: string
    userBookStatus: string
    sellerAccountId: string
    price: number
  }
}

export interface UploadUserBooksResultDto {
  created: UserBookSummaryDto[]
  skipped: { isbn: string; title: string; reason: 'ALREADY_LISTED' | 'DUPLICATE_IN_REQUEST' }[]
}

export interface UpdateMePayload {
  /** 首次設定可自選（小寫英數、底線、點，3–30 字）；設定後鎖定，之後須與目前的 accountId 相同 */
  accountId: string
  instagramAccount: string
  threadsAccount: string
  /** 沒有帶代表維持原設定 */
  emailNotifications?: boolean
  userProfile: {
    bio: string
    displayName: string
    updatedAt?: string
    followerCount?: number
    followingCount?: number
  }
}

export interface OrderItemDto {
  id: string
  orderId: string
  /** 後端一定會帶；示範資料沒有 */
  userBookId?: string
  orderItemStatus: string
  price: number
  bookCondition: string
  buyerPayMethod: string
  buyerDeliveryMethod: string
  sellerAccountId: string
  bookTitle: string
  bookIsbn: string
  bookAuthor: string
  /** 買家的訂單備註（後端一定會帶；示範資料沒有） */
  note?: string
  /** 交易對方的聯絡方式；雙方成立過買賣才有 */
  contact?: { accountId: string; instagramAccount: string; threadsAccount: string } | null
}

export interface OrderDto {
  orderId: string
  orderItems: OrderItemDto[]
  createdAt: string
}

/** 通知只帶類型與參數；文案與連結由前端依語系組出（見 utils/notifications.ts） */
export interface NotificationDto {
  id: string
  actorAccountId: string
  notificationType: string
  params?: Record<string, unknown>
  createdAt: string
  readAt?: string | null
  unRead: boolean
}

export interface WaitlistDto {
  userBookId: string
  waiterAccountId: string
  createdAt: string
  waitlistStatus: string
}

/** 與後端 MyWaitlistEntryDto 對應 */
export interface MyWaitlistEntryDto {
  userBookId: string
  queuedAt: string
  book: UserBookSummaryDto
}

export interface CommentDto {
  id: string
  content: string
  isDeleted: boolean
  createdAt: string
  postId: string
  parentId?: string | null
  rootId: string
  depth: number
  childCommentCount: number
  authorId: string
  authorAccountId: string
  authorAvatarImageId?: string | null
}
