/** 快取的 key。前綴相同的可以一起失效，例如 ['books'] 包含所有書籍列表與詳情。 */
export const keys = {
  books: ['books'] as const,
  bookList: (keyword: string) => ['books', 'list', keyword] as const,
  userBooks: (accountId: string, status = '') => ['books', 'user', accountId, status] as const,
  book: (id: string) => ['books', 'detail', id] as const,
  waitlists: ['waitlist'] as const,
  waitlist: (userBookId: string) => ['waitlist', userBookId] as const,

  posts: ['posts'] as const,
  feed: ['posts', 'feed'] as const,
  userPosts: (accountId: string) => ['posts', 'user', accountId] as const,
  post: (id: string) => ['posts', 'detail', id] as const,
  comments: (postId: string) => ['comments', postId] as const,
  rootComments: (postId: string) => ['comments', postId, 'roots'] as const,
  replies: (postId: string, rootId: string) => ['comments', postId, 'replies', rootId] as const,

  search: ['search'] as const,
  searchPosts: ['search', 'posts'] as const,
  searchTab: (tab: 'posts' | 'books' | 'users', q: string) => ['search', tab, q] as const,
  searchSummary: (q: string) => ['search', 'summary', q] as const,

  users: ['users'] as const,
  user: (accountId: string) => ['users', accountId] as const,
  follows: ['follows'] as const,
  follow: (accountId: string, kind: 'followers' | 'following') => ['follows', accountId, kind] as const,

  cart: ['me', 'cart'] as const,
  orders: ['me', 'orders'] as const,
  sales: ['me', 'sales'] as const,
  salesBy: (status = '') => ['me', 'sales', status] as const,
  waiting: ['me', 'waiting'] as const,
  savedBooks: ['me', 'saved-books'] as const,
  savedPosts: ['me', 'saved-posts'] as const,
  notifications: ['me', 'notifications'] as const,
  notificationList: (unReadOnly: boolean) => ['me', 'notifications', unReadOnly] as const,
}
