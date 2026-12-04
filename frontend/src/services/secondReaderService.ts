import api from '@/api/axiosInstance'
import type {
  CartDto,
  CheckoutCartPayload,
  CommentDto,
  CreateReadingPostPayload,
  GoogleBookResultDto,
  MyWaitlistEntryDto,
  NotificationDto,
  OrderDto,
  OrderItemDto,
  ReadingPostDto,
  SavedBookDto,
  SavedPostDto,
  UpdateMePayload,
  UploadUserBookPayload,
  UserBookListingDetailDto,
  UserBookSummaryDto,
  UserDto,
  PublicUserDto,
  UserSearchResultDto,
  BookSearchResultDto,
  UserFollowDto,
  WaitlistDto,
} from '@/api/types/secondReader'

export const secondReaderService = {
  getMe() {
    return api.get<UserDto>('/api/me')
  },

  /** 公開使用者基本資料（後端 GET /api/users/{accountId}） */
  getUserByAccountId(accountId: string) {
    return api.get<PublicUserDto>(`/api/users/${encodeURIComponent(accountId)}`)
  },

  getUserFollowers(accountId: string) {
    return api.get<UserFollowDto[]>(`/api/users/${encodeURIComponent(accountId)}/followers`)
  },

  getUserFollowings(accountId: string) {
    return api.get<UserFollowDto[]>(`/api/users/${encodeURIComponent(accountId)}/followings`)
  },

  followUser(accountId: string) {
    return api.post<UserFollowDto>(`/api/me/${encodeURIComponent(accountId)}/follow`)
  },

  unfollowUser(accountId: string) {
    return api.delete(`/api/me/${encodeURIComponent(accountId)}/follow`)
  },

  getBooks(pageNum = 1, pageSize = 10) {
    return api.get<UserBookSummaryDto[]>('/api/books', { params: { pageNum, pageSize } })
  },

  /** Guid 專用。勿與 getBooksByAccountId（帳號字串）混淆。 */
  getBookById(userBookId: string) {
    return api.get<UserBookListingDetailDto>(`/api/books/${userBookId}`)
  },

  /** 取得特定使用者上架的書（市集個人層、個人頁「書籍」分頁） */
  getBooksByAccountId(accountId: string, status?: string) {
    return api.get<UserBookSummaryDto[]>(`/api/books/${encodeURIComponent(accountId)}`, {
      params: status ? { Status: status } : undefined,
    })
  },

  searchBooks(keyword: string) {
    return api.get<UserBookSummaryDto[]>('/api/books/search', { params: { keyword } })
  },

  searchPosts(keyword: string, pageNum = 1, pageSize = 20) {
    return api.get<ReadingPostDto[]>('/api/reading-posts/search', { params: { keyword, pageNum, pageSize } })
  },

  searchBookCatalog(q: string, pageNum = 1, pageSize = 20) {
    return api.get<BookSearchResultDto[]>('/api/books/catalog/search', { params: { q, pageNum, pageSize } })
  },

  searchUsers(q: string, pageNum = 1, pageSize = 20) {
    return api.get<UserSearchResultDto[]>('/api/users/search', { params: { q, pageNum, pageSize } })
  },

  getPosts(pageNum = 1, pageSize = 20) {
    return api.get<ReadingPostDto[]>('/api/reading-posts', { params: { pageNum, pageSize } })
  },

  /** 單則貼文（路徑為 Guid，勿與帳號列表混淆） */
  getPostById(postId: string) {
    return api.get<ReadingPostDto>(`/api/reading-posts/${postId}`)
  },

  getPostsByAccountId(accountId: string) {
    return api.get<ReadingPostDto[]>(`/api/reading-posts/${encodeURIComponent(accountId)}`)
  },

  getSavedPosts() {
    return api.get<SavedPostDto[]>('/api/me/saved/posts')
  },

  getSavedBooks() {
    return api.get<SavedBookDto[]>('/api/me/saved/books')
  },

  saveBook(userBookId: string) {
    return api.post(`/api/me/saved/books/${userBookId}`)
  },

  unsaveBook(userBookId: string) {
    return api.delete(`/api/me/saved/books/${userBookId}`)
  },

  createPost(payload: CreateReadingPostPayload) {
    return api.post<ReadingPostDto>('/api/reading-posts', payload)
  },

  uploadBooks(payload: UploadUserBookPayload[]) {
    return api.post<UserBookSummaryDto[]>('/api/books', payload)
  },

  /**
   * 上傳 ISBN/條碼照片，後端以 OCR 取 ISBN 並向 Google Books 查書目後回傳預填用欄位。
   * 表單欄位名稱需為 `Img`（見後端 OcrIsbnForm）。
   */
  prefillBookFromIsbnImage(file: File) {
    const data = new FormData()
    data.append('Img', file)
    return api.post<GoogleBookResultDto>('/api/books/isbn', data)
  },

  likePost(postId: string, delta: 1 | -1) {
    // 後端改為冪等：PUT = 按讚、DELETE = 取消讚（不再傳增減量）
    return delta === 1
      ? api.put<ReadingPostDto>(`/api/reading-posts/${postId}/like`)
      : api.delete<ReadingPostDto>(`/api/reading-posts/${postId}/like`)
  },

  getCart() {
    return api.get<CartDto>('/api/me/cart')
  },

  addToCart(userBookId: string) {
    return api.post('/api/me/cart/items', null, { params: { userBookId } })
  },

  removeCartItem(userBookId: string) {
    return api.delete(`/api/me/cart/items/${userBookId}`)
  },

  checkoutCart(payload: CheckoutCartPayload) {
    return api.post<OrderDto>('/api/me/cart/checkout', payload)
  },

  updateMe(payload: UpdateMePayload) {
    return api.put<UserDto>('/api/me', payload)
  },

  getOrders() {
    return api.get<OrderDto[]>('/api/me/order')
  },

  getMyWaitingBooks() {
    return api.get<MyWaitlistEntryDto[]>('/api/me/waiting/books')
  },

  getOrderById(orderId: string) {
    return api.get<OrderDto>(`/api/me/order/${orderId}`)
  },

  completePurchaseOrderItem(orderItemId: string) {
    return api.post<OrderItemDto>(`/api/me/order/${orderItemId}/complete`)
  },

  getSales(status?: string) {
    return api.get<OrderItemDto[]>('/api/me/sales', { params: { status } })
  },

  acceptSaleItem(orderItemId: string) {
    return api.post<OrderItemDto>(`/api/me/sales/${orderItemId}/accept`)
  },

  rejectSaleItem(orderItemId: string) {
    return api.post<OrderItemDto>(`/api/me/sales/${orderItemId}/reject`)
  },

  completeSaleItem(orderItemId: string) {
    return api.post<OrderItemDto>(`/api/me/sales/${orderItemId}/complete`)
  },

  getNotifications(unReadOnly = false, pageNum = 1, pageSize = 20) {
    return api.get<NotificationDto[]>('/api/me/notification', { params: { unReadOnly, pageNum, pageSize } })
  },

  markNotificationRead(id: string) {
    return api.post<NotificationDto>(`/api/me/notification/${id}/read`)
  },

  readAllNotifications() {
    return api.post('/api/me/notification/read-all')
  },

  getWaitlist(userBookId: string) {
    return api.get<WaitlistDto[]>(`/api/waitlist/${userBookId}`)
  },

  toggleWaitlist(userBookId: string, addToWaitlist: boolean) {
    return api.post<WaitlistDto>(`/api/waitlist/${userBookId}`, null, { params: { addToWaitlist } })
  },

  getPostComments(postId: string) {
    return api.get<CommentDto[]>(`/api/reading-posts/${postId}/comments`)
  },

  getChildComments(rootId: string) {
    return api.get<CommentDto[]>(`/api/comments/${rootId}/child-comments`)
  },

  createComment(payload: { content: string; postId: string; parentId?: string; rootId?: string }) {
    return api.post<CommentDto>('/api/comments', payload)
  },
}
