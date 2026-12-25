import api from '@/api/axiosInstance'
import type {
  CartDto,
  CatalogBookDto,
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
  UpdateReadingPostPayload,
  UpdateUserBookPayload,
  UploadUserBookPayload,
  UploadUserBooksResultDto,
  UserBookListingDetailDto,
  UserBookSummaryDto,
  UserDto,
  PublicUserDto,
  UserSearchResultDto,
  BookSearchResultDto,
  SearchSummaryDto,
  UserFollowDto,
  WaitlistDto,
} from '@/api/types/secondReader'

const imageForm = (image: Blob) => {
  const form = new FormData()
  form.append('Image', image, 'image.jpg')
  return form
}

export const secondReaderService = {
  getMe() {
    return api.get<UserDto>('/api/me')
  },

  /** 公開使用者基本資料（後端 GET /api/users/{accountId}） */
  getUserByAccountId(accountId: string) {
    return api.get<PublicUserDto>(`/api/users/${encodeURIComponent(accountId)}`)
  },

  getUserFollowers(accountId: string, pageNum = 1, pageSize = 20) {
    return api.get<UserFollowDto[]>(`/api/users/${encodeURIComponent(accountId)}/followers`, { params: { pageNum, pageSize } })
  },

  getUserFollowings(accountId: string, pageNum = 1, pageSize = 20) {
    return api.get<UserFollowDto[]>(`/api/users/${encodeURIComponent(accountId)}/followings`, { params: { pageNum, pageSize } })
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

  searchBooks(keyword: string, pageNum = 1, pageSize = 20) {
    return api.get<UserBookSummaryDto[]>('/api/books/search', { params: { keyword, pageNum, pageSize } })
  },

  /** 發文選書用：依關鍵字找書目（Book 表），回傳最多 limit 筆 */
  searchCatalogForPost(keyword: string, limit = 20) {
    return api.get<CatalogBookDto[]>('/api/books/catalog', { params: { keyword, limit } })
  },

  /** 本站書目找不到時，用關鍵字搜尋 Google Books（只含有 ISBN 的書） */
  searchExternalCatalog(keyword: string, limit = 8) {
    return api.get<GoogleBookResultDto[]>('/api/books/catalog/external', { params: { keyword, limit } })
  },

  /** 以 ISBN 取得書目；資料庫沒有時後端會向 Google Books 查詢並建立（冪等） */
  getOrCreateCatalogBook(isbn: string) {
    return api.post<CatalogBookDto>('/api/books/catalog', { isbn })
  },

  /** 編輯上架書籍（全覆蓋，僅賣家） */
  updateBook(userBookId: string, payload: UpdateUserBookPayload) {
    return api.put<UserBookListingDetailDto>(`/api/books/${userBookId}`, payload)
  },

  /** 下架書籍；hard = true 時連同資料庫書籍資料一併刪除 */
  deleteBook(userBookId: string, hard = false) {
    return api.delete<UserBookSummaryDto>(`/api/books/${userBookId}`, { params: hard ? { hard } : undefined })
  },

  /** 加一張書況照片；回傳這本書目前所有照片的 id（新的在最後） */
  addBookPhoto(userBookId: string, image: Blob) {
    return api.post<string[]>(`/api/books/${userBookId}/photos`, imageForm(image))
  },

  deleteBookPhoto(userBookId: string, photoId: string) {
    return api.delete<string[]>(`/api/books/${userBookId}/photos/${photoId}`)
  },

  setAvatar(image: Blob) {
    return api.put<UserDto>('/api/me/avatar', imageForm(image))
  },

  removeAvatar() {
    return api.delete<UserDto>('/api/me/avatar')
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

  getSearchSummary(q: string) {
    return api.get<SearchSummaryDto>('/api/search/summary', { params: { q } })
  },

  getPosts(pageNum = 1, pageSize = 20) {
    return api.get<ReadingPostDto[]>('/api/reading-posts', { params: { pageNum, pageSize } })
  },

  /** 單則貼文（路徑為 Guid，勿與帳號列表混淆） */
  getPostById(postId: string) {
    return api.get<ReadingPostDto>(`/api/reading-posts/${postId}`)
  },

  getPostsByAccountId(accountId: string, pageNum = 1, pageSize = 20) {
    return api.get<ReadingPostDto[]>(`/api/reading-posts/${encodeURIComponent(accountId)}`, { params: { pageNum, pageSize } })
  },

  /** 與某本書目關聯的貼文 */
  getPostsByBookId(bookId: string) {
    return api.get<ReadingPostDto[]>(`/api/reading-posts/book/${bookId}`)
  },

  /** 編輯貼文（全覆蓋，僅作者；未帶 bookId 代表移除書目關聯） */
  updatePost(postId: string, payload: UpdateReadingPostPayload) {
    return api.put<ReadingPostDto>(`/api/reading-posts/${postId}`, payload)
  },

  deletePost(postId: string) {
    return api.delete(`/api/reading-posts/${postId}`)
  },

  savePost(postId: string) {
    return api.post(`/api/me/saved/posts/${postId}`)
  },

  unsavePost(postId: string) {
    return api.delete(`/api/me/saved/posts/${postId}`)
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
    return api.post<UploadUserBooksResultDto>('/api/books', payload)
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

  /** 清空購物車（購物車本來就是空的時後端回 404 CART_EMPTY） */
  clearCart() {
    return api.delete('/api/me/cart')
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

  getOrderItemById(orderItemId: string) {
    return api.get<OrderItemDto>(`/api/me/order/item/${orderItemId}`)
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

  getSaleItemById(orderItemId: string) {
    return api.get<OrderItemDto>(`/api/me/sales/${orderItemId}`)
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

  /** 只讀取，不改變已讀狀態 */
  getNotificationById(id: string) {
    return api.get<NotificationDto>(`/api/me/notification/${id}`)
  },

  markNotificationRead(id: string) {
    return api.post<NotificationDto>(`/api/me/notification/${id}/read`)
  },

  readAllNotifications() {
    return api.post('/api/me/notification/read-all')
  },

  toggleWaitlist(userBookId: string, addToWaitlist: boolean) {
    return api.post<WaitlistDto>(`/api/waitlist/${userBookId}`, null, { params: { addToWaitlist } })
  },

  getPostComments(postId: string, pageNum = 1, pageSize = 20) {
    return api.get<CommentDto[]>(`/api/reading-posts/${postId}/comments`, { params: { pageNum, pageSize } })
  },

  getChildComments(rootId: string) {
    return api.get<CommentDto[]>(`/api/comments/${rootId}/child-comments`)
  },

  createComment(payload: { content: string; postId: string; parentId?: string; rootId?: string }) {
    return api.post<CommentDto>('/api/comments', payload)
  },

  /** 編輯留言內容（僅作者；已刪除的留言不可編輯） */
  updateComment(commentId: string, content: string) {
    return api.put<CommentDto>(`/api/comments/${commentId}`, { content })
  },

  /** 軟刪除留言（僅作者；回 204） */
  deleteComment(commentId: string) {
    return api.delete(`/api/comments/${commentId}`)
  },
}
