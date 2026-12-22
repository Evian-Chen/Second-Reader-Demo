import type {
  CartDto,
  CartItemListingDto,
  CommentDto,
  MyWaitlistEntryDto,
  NotificationDto,
  OrderDto,
  OrderItemDto,
  ReadingPostDto,
  SavedBookDto,
  SavedPostDto,
  UserBookListingDetailDto,
  UserBookSummaryDto,
  UserDto,
} from '@/api/types/secondReader'

function uid() {
  return crypto.randomUUID()
}

export const demoUser: UserDto = {
  accountId: 'bookworm_ming',
  email: 'ming@example.com',
  isSuspicious: false,
  createdAt: new Date().toISOString(),
  instagramAccount: 'ming_reads',
  threadsAccount: 'ming',
  userProfile: {
    displayName: '書蟲小明',
    bio: '熱愛閱讀與分享 | 文學愛好者 | 交換好書，交流好想法',
  },
}

const now = new Date().toISOString()

/** 市集與詳情頁共用的上架書（多賣家） */
export const demoBooks: UserBookSummaryDto[] = [
  {
    userBookId: '00000000-0000-0000-0000-000000000001',
    isbn: '9789571234560',
    title: '百年孤寂',
    author: '加西亞·馬奎斯',
    description: '魔幻寫實經典，馬奎斯代表作。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: 'miss_reader',
    price: 280,
    bookCondition: 'Good',
  },
  {
    userBookId: '00000000-0000-0000-0000-000000000002',
    isbn: '9789571234561',
    title: '挪威的森林',
    author: '村上春樹',
    description: '成長與失落，深夜讀特別有感。',
    bookCategory: 'Mandarin',
    userBookStatus: 'Listed',
    sellerAccountId: 'hua_literary',
    price: 220,
    bookCondition: 'LikelyNew',
  },
  {
    userBookId: '00000000-0000-0000-0000-000000000003',
    isbn: '9789571234562',
    title: '人類大歷史',
    author: '哈拉瑞',
    description: '從認知革命到科學革命，宏觀敘事。',
    bookCategory: 'History',
    userBookStatus: 'Listed',
    sellerAccountId: 'book_hunter',
    price: 350,
    bookCondition: 'New',
  },
  {
    userBookId: '00000000-0000-0000-0000-000000000004',
    isbn: '9789571345670',
    title: '嫌疑犯X的獻身',
    author: '東野圭吾',
    description: '本格推理與人性的交錯，結局震撼。',
    bookCategory: 'Mandarin',
    userBookStatus: 'Listed',
    sellerAccountId: 'miss_reader',
    price: 200,
    bookCondition: 'Good',
  },
  {
    userBookId: '00000000-0000-0000-0000-000000000005',
    isbn: '9789571345671',
    title: '解憂雜貨店',
    author: '東野圭吾',
    description: '暖心短篇連作，回信改變人生。',
    bookCategory: 'Mandarin',
    userBookStatus: 'Listed',
    sellerAccountId: 'hua_literary',
    price: 230,
    bookCondition: 'Fair',
  },
  {
    userBookId: '00000000-0000-0000-0000-000000000006',
    isbn: '9789571345672',
    title: '夏天、花火與我的屍體',
    author: '乙一',
    description: '乙一早期傑作，夏之氣息與不安並存。',
    bookCategory: 'Mandarin',
    userBookStatus: 'Listed',
    sellerAccountId: 'book_hunter',
    price: 180,
    bookCondition: 'Good',
  },
  {
    userBookId: '00000000-0000-0000-0000-000000000007',
    isbn: '9789861234567',
    title: '呼吸',
    author: '姜峯珠',
    description: '韓國文學獲獎短篇集，冷冽而溫柔。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: 'night_reader',
    price: 260,
    bookCondition: 'LikelyNew',
  },
  {
    userBookId: '00000000-0000-0000-0000-000000000008',
    isbn: '9789861234568',
    title: '刺殺騎士團長（上）',
    author: '村上春樹',
    description: '長篇二部曲，隱喻與現實交織。',
    bookCategory: 'Mandarin',
    userBookStatus: 'Listed',
    sellerAccountId: 'night_reader',
    price: 300,
    bookCondition: 'Good',
  },
  {
    userBookId: '00000000-0000-0000-0000-000000000009',
    isbn: '9789571234999',
    title: '被討厭的勇氣',
    author: '岸見一郎',
    description: '阿德勒心理學入門，對話體好讀。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: 'shelf_lover',
    price: 240,
    bookCondition: 'Good',
  },
  {
    userBookId: '00000000-0000-0000-0000-00000000000a',
    isbn: '9789863840001',
    title: '平面國',
    author: '艾德溫·A·艾勃特',
    description: '數學／哲學寓言，維度思考經典。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: 'ink_studio',
    price: 190,
    bookCondition: 'Fair',
  },
  {
    userBookId: '00000000-0000-0000-0000-00000000000b',
    isbn: '9789571234888',
    title: '動物農莊',
    author: '喬治·歐威爾',
    description: '諷刺寓言，薄冊重讀很多次。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: 'classic_corner',
    price: 150,
    bookCondition: 'Poor',
  },
  {
    userBookId: '00000000-0000-0000-0000-00000000000c',
    isbn: '9789571234777',
    title: '憂鬱的熱帶',
    author: '克勞德·李維史陀',
    description: '人類學經典，略重但值得收藏。',
    bookCategory: 'History',
    userBookStatus: 'Listed',
    sellerAccountId: 'book_hunter',
    price: 420,
    bookCondition: 'LikelyNew',
  },
  {
    userBookId: '00000000-0000-0000-0000-00000000000d',
    isbn: '9789862345678',
    title: '設計的心理學',
    author: '唐納德·諾曼',
    description: 'UX 與日常物體，前後印多版仍實用。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: 'shelf_lover',
    price: 320,
    bookCondition: 'New',
  },
  {
    userBookId: '00000000-0000-0000-0000-00000000000e',
    isbn: '9789570000111',
    title: '銀河鐵道之夜',
    author: '宮澤賢治',
    description: '童話與詩意，床邊讀物。',
    bookCategory: 'Mandarin',
    userBookStatus: 'Listed',
    sellerAccountId: 'ink_studio',
    price: 160,
    bookCondition: 'Good',
  },
]

const defaultSellerPay = ['Cash', 'BankTransfer', 'Other'] as const
const defaultSellerDelivery = ['FaceToFace', 'Mail', 'ConvenienceStore', 'Other'] as const

function cartItem(
  b: UserBookSummaryDto,
  price: number,
  seller: string,
  bookCondition: string
): CartItemListingDto {
  return {
    cartId: 'c0000000-0000-0000-0000-000000000001',
    userBookId: b.userBookId,
    price,
    bookCondition,
    sellerPayMethods: [...defaultSellerPay],
    sellerDeliveryMethods: [...defaultSellerDelivery],
    buyerPayMethod: 'Undefined',
    buyerDeliveryMethod: 'Undefined',
    expiresAt: new Date(Date.now() + 23 * 3_600_000).toISOString(),
    sellerAccountId: seller,
    userBookStatus: 'Reserved',
    book: b,
  }
}

export const demoCart: CartDto = {
  id: 'c0000000-0000-0000-0000-000000000001',
  createdAt: now,
  accountId: demoUser.accountId,
  cartItems: [
    cartItem(demoBooks[0]!, 280, 'miss_reader', 'Good'),
    cartItem(demoBooks[3]!, 200, 'miss_reader', 'Good'),
    cartItem(demoBooks[6]!, 260, 'night_reader', 'LikelyNew'),
    cartItem(demoBooks[9]!, 190, 'ink_studio', 'Fair'),
  ],
}

export const demoOrders: OrderDto[] = [
  {
    orderId: 'a0000000-0000-0000-0000-000000000001',
    createdAt: '2024-02-14T10:00:00.000Z',
    orderItems: [
      {
        contact: { accountId: 'miss_reader', instagramAccount: 'miss.reader', threadsAccount: 'miss.reader' },
        id: 'b0000000-0000-0000-0000-000000000001',
        orderId: 'a0000000-0000-0000-0000-000000000001',
        orderItemStatus: 'SellerSent',
        price: 200,
        bookCondition: 'Good',
        buyerPayMethod: 'Cash',
        buyerDeliveryMethod: 'FaceToFace',
        sellerAccountId: 'miss_reader',
        bookTitle: '嫌疑犯X的獻身',
        bookIsbn: '9789571345670',
        bookAuthor: '東野圭吾',
      },
      {
        id: 'b0000000-0000-0000-0000-000000000011',
        orderId: 'a0000000-0000-0000-0000-000000000001',
        orderItemStatus: 'Pending',
        price: 230,
        bookCondition: 'Fair',
        buyerPayMethod: 'BankTransfer',
        buyerDeliveryMethod: 'Mail',
        sellerAccountId: 'hua_literary',
        bookTitle: '解憂雜貨店',
        bookIsbn: '9789571345671',
        bookAuthor: '東野圭吾',
      },
    ],
  },
  {
    orderId: 'a0000000-0000-0000-0000-000000000002',
    createdAt: '2024-02-10T10:00:00.000Z',
    orderItems: [
      {
        id: 'b0000000-0000-0000-0000-000000000002',
        orderId: 'a0000000-0000-0000-0000-000000000002',
        orderItemStatus: 'Completed',
        price: 240,
        bookCondition: 'LikelyNew',
        buyerPayMethod: 'BankTransfer',
        buyerDeliveryMethod: 'Mail',
        sellerAccountId: 'shelf_lover',
        bookTitle: '被討厭的勇氣',
        bookIsbn: '9789571234999',
        bookAuthor: '岸見一郎',
      },
    ],
  },
  {
    orderId: 'a0000000-0000-0000-0000-000000000004',
    createdAt: '2024-01-22T08:30:00.000Z',
    orderItems: [
      {
        id: 'b0000000-0000-0000-0000-000000000003',
        orderId: 'a0000000-0000-0000-0000-000000000004',
        orderItemStatus: 'Completed',
        price: 350,
        bookCondition: 'New',
        buyerPayMethod: 'Cash',
        buyerDeliveryMethod: 'ConvenienceStore',
        sellerAccountId: 'book_hunter',
        bookTitle: '人類大歷史',
        bookIsbn: '9789571234562',
        bookAuthor: '哈拉瑞',
      },
      {
        id: 'b0000000-0000-0000-0000-000000000014',
        orderId: 'a0000000-0000-0000-0000-000000000004',
        orderItemStatus: 'Completed',
        price: 150,
        bookCondition: 'Poor',
        buyerPayMethod: 'Other',
        buyerDeliveryMethod: 'FaceToFace',
        sellerAccountId: 'classic_corner',
        bookTitle: '動物農莊',
        bookIsbn: '9789571234888',
        bookAuthor: '喬治·歐威爾',
      },
    ],
  },
  {
    orderId: 'a0000000-0000-0000-0000-000000000005',
    createdAt: '2023-12-01T12:00:00.000Z',
    orderItems: [
      {
        id: 'b0000000-0000-0000-0000-000000000015',
        orderId: 'a0000000-0000-0000-0000-000000000005',
        orderItemStatus: 'Completed',
        price: 280,
        bookCondition: 'Good',
        buyerPayMethod: 'BankTransfer',
        buyerDeliveryMethod: 'Mail',
        sellerAccountId: 'miss_reader',
        bookTitle: '百年孤寂',
        bookIsbn: '9789571234560',
        bookAuthor: '加西亞·馬奎斯',
      },
    ],
  },
]

export const demoSales: OrderItemDto[] = [
  {
    contact: { accountId: 'lit_fan', instagramAccount: 'lit_fan.reads', threadsAccount: '' },
    id: 's0000000-0000-0000-0000-000000000001',
    orderId: 'a0000000-0000-0000-0000-000000000003',
    orderItemStatus: 'Pending',
    price: 300,
    bookCondition: 'Good',
    buyerPayMethod: 'Cash',
    buyerDeliveryMethod: 'FaceToFace',
    sellerAccountId: demoUser.accountId,
    bookTitle: '買家下單的書（DEMO）',
    bookIsbn: '9789570000001',
    bookAuthor: '某作者',
  },
  {
    id: 's0000000-0000-0000-0000-000000000002',
    orderId: 'a0000000-0000-0000-0000-000000000010',
    orderItemStatus: 'Accepted',
    price: 250,
    bookCondition: 'LikelyNew',
    buyerPayMethod: 'BankTransfer',
    buyerDeliveryMethod: 'Mail',
    sellerAccountId: demoUser.accountId,
    bookTitle: '深度工作力',
    bookIsbn: '9789863840928',
    bookAuthor: '卡爾·紐波特',
  },
  {
    id: 's0000000-0000-0000-0000-000000000003',
    orderId: 'a0000000-0000-0000-0000-000000000011',
    orderItemStatus: 'SellerSent',
    price: 280,
    bookCondition: 'Good',
    buyerPayMethod: 'Cash',
    buyerDeliveryMethod: 'FaceToFace',
    sellerAccountId: demoUser.accountId,
    bookTitle: '原子習慣',
    bookIsbn: '9789862139267',
    bookAuthor: '詹姆斯·克利爾',
  },
  {
    id: 's0000000-0000-0000-0000-000000000004',
    orderId: 'a0000000-0000-0000-0000-000000000012',
    orderItemStatus: 'Pending',
    price: 199,
    bookCondition: 'Fair',
    buyerPayMethod: 'Other',
    buyerDeliveryMethod: 'ConvenienceStore',
    sellerAccountId: demoUser.accountId,
    bookTitle: 'DEMO 二手隨筆',
    bookIsbn: '9789000000002',
    bookAuthor: '匿名',
  },
  {
    id: 's0000000-0000-0000-0000-000000000005',
    orderId: 'a0000000-0000-0000-0000-000000000013',
    orderItemStatus: 'Completed',
    price: 400,
    bookCondition: 'New',
    buyerPayMethod: 'BankTransfer',
    buyerDeliveryMethod: 'Mail',
    sellerAccountId: demoUser.accountId,
    bookTitle: '已完成的歷史書訂單',
    bookIsbn: '9789000000003',
    bookAuthor: '史學人',
  },
]

export const demoNotifications: NotificationDto[] = [
  {
    id: 'n0000000-0000-0000-0000-000000000001',
    actorAccountId: 'night_reader',
    notificationType: 'OrderRequest',
    params: { bookTitle: '深度工作力' },
    createdAt: now,
    readAt: null,
    unRead: true,
  },
  {
    id: 'n0000000-0000-0000-0000-000000000002',
    actorAccountId: 'miss_reader',
    notificationType: 'InformPostCreaterNewComment',
    params: { postTitle: '剛看完這本《百年孤寂》' },
    createdAt: now,
    readAt: null,
    unRead: true,
  },
  {
    id: 'n0000000-0000-0000-0000-000000000003',
    actorAccountId: 'System',
    notificationType: 'WelcomeMsg',
    params: {},
    createdAt: now,
    readAt: now,
    unRead: false,
  },
  {
    id: 'n0000000-0000-0000-0000-000000000004',
    actorAccountId: 'System',
    notificationType: 'WaitlistAccepted',
    params: { bookTitle: '人類大歷史' },
    createdAt: now,
    readAt: null,
    unRead: true,
  },
  {
    id: 'n0000000-0000-0000-0000-000000000005',
    actorAccountId: 'hua_literary',
    notificationType: 'InformRootCommentCreaterNewComment',
    params: {},
    createdAt: now,
    readAt: null,
    unRead: true,
  },
  {
    id: 'n0000000-0000-0000-0000-000000000006',
    actorAccountId: 'book_hunter',
    notificationType: 'OrderCompletedBySeller',
    params: { bookTitle: '深度工作力' },
    createdAt: now,
    readAt: now,
    unRead: false,
  },
  {
    id: 'n0000000-0000-0000-0000-000000000007',
    actorAccountId: 'System',
    notificationType: 'CartItemExpired',
    params: { bookTitle: '人類大歷史' },
    createdAt: now,
    readAt: null,
    unRead: true,
  },
]

function makeDemoComment(
  o: Pick<CommentDto, 'id' | 'content' | 'postId' | 'rootId'> & Partial<CommentDto>
): CommentDto {
  return {
    id: o.id,
    content: o.content,
    isDeleted: false,
    createdAt: o.createdAt ?? new Date().toISOString(),
    postId: o.postId,
    parentId: o.parentId ?? null,
    rootId: o.rootId,
    depth: o.depth ?? 0,
    childCommentCount: o.childCommentCount ?? 0,
    authorId: o.authorId ?? 'd',
    authorAccountId: o.authorAccountId ?? 'reader',
  }
}

const p0 = 'p0000000-0000-0000-0000-000000000001'
const p0Root1 = 'c0000000-0000-0000-0000-0000000000a1'
const p0Root2 = 'c0000000-0000-0000-0000-0000000000a2'
const p5 = 'p0000000-0000-0000-0000-000000000005'
const p5Root1 = 'c0000000-0000-0000-0000-0000000000c1'

export function buildInitialDemoCommentMaps(): {
  roots: Record<string, CommentDto[]>
  replies: Record<string, CommentDto[]>
} {
  return {
    roots: {
      [p0]: [
        makeDemoComment({
          id: p0Root1,
          postId: p0,
          rootId: p0Root1,
          content: '魔幻寫實的巔峰之作。我也剛讀完！',
          authorAccountId: 'bookworm_ming',
          childCommentCount: 1,
        }),
        makeDemoComment({
          id: p0Root2,
          postId: p0,
          rootId: p0Root2,
          content: '最後的破譯讓人雞皮疙瘩。',
          authorAccountId: 'lit_fan',
          childCommentCount: 0,
        }),
      ],
      [p5]: [
        makeDemoComment({
          id: p5Root1,
          postId: p5,
          rootId: p5Root1,
          content: '最近也在重讀，短篇力度很夠。',
          authorAccountId: 'shelf_lover',
          childCommentCount: 0,
        }),
      ],
    },
    replies: {
      [p0Root1]: [
        makeDemoComment({
          id: 'c0000000-0000-0000-0000-0000000000b1',
          postId: p0,
          parentId: p0Root1,
          rootId: p0Root1,
          content: '我也超愛這本書！作者的文筆真的太棒了',
          authorAccountId: 'read_enthusiast',
          authorId: 'x',
          depth: 1,
          childCommentCount: 0,
        }),
      ],
    },
  }
}

export const demoPublicProfiles: Record<string, { displayName: string; bio: string }> = {
  miss_reader: {
    displayName: '讀書小姐',
    bio: '文學愛好者 | 喜歡魔幻寫實 | 分享閱讀的美好',
  },
  hua_literary: { displayName: '華文筆記', bio: '村上、現當代小說與你聊聊。' },
  book_hunter: { displayName: '獵書人', bio: '歷史、社科、冷門好書挖寶。' },
  night_reader: { displayName: '夜讀人', bio: '深夜讀到睡不著。韓文學、村上。' },
  shelf_lover: { displayName: '架上行者', bio: '心理、人文，書架永遠不夠。' },
  ink_studio: { displayName: '墨水瓶', bio: '經典與文學再版控。' },
  classic_corner: { displayName: '古典角落', bio: '歐美經典、公版書。' },
  bookworm_ming: { displayName: '書蟲小明', bio: '熱愛閱讀與分享 | 文學愛好者' },
  lit_fan: { displayName: '文學迷', bio: '雜食讀者' },
  read_enthusiast: { displayName: '閱讀愛好者', bio: '隨筆' },
  night_owl: { displayName: '夜貓子讀者', bio: '推理與雜學' },
  page_turner: { displayName: '捲葉人', bio: '推理小說主題' },
  quiet_stack: { displayName: '靜讀', bio: '散文與飲食文字' },
}

export const demoProfileFollowStats: Record<string, { followers: number; following: number }> = {
  miss_reader: { followers: 856, following: 120 },
  hua_literary: { followers: 200, following: 80 },
  book_hunter: { followers: 412, following: 95 },
  night_reader: { followers: 128, following: 210 },
  shelf_lover: { followers: 90, following: 44 },
  ink_studio: { followers: 55, following: 60 },
  classic_corner: { followers: 180, following: 30 },
  bookworm_ming: { followers: 120, following: 342 },
  lit_fan: { followers: 40, following: 88 },
  read_enthusiast: { followers: 22, following: 50 },
  night_owl: { followers: 300, following: 120 },
  page_turner: { followers: 95, following: 70 },
  quiet_stack: { followers: 66, following: 40 },
}

export const initialDemoPosts: ReadingPostDto[] = [
  {
    id: p0,
    title: '讀畢《百年孤寂》筆記',
    book: { id: 'demo-book-1', title: demoBooks[0]!.title, author: demoBooks[0]!.author, isbn: demoBooks[0]!.isbn, listedCount: 1 },
    content:
      '剛看完這本《百年孤寂》，被馬奎斯的魔幻寫實深深震撼！故事橫跨七代家族史，每個角色都有獨特的命運。推薦給喜歡文學的朋友們～',
    rating: 5,
    likes: 234,
    commentCount: 3,
    updatedAt: now,
    accountId: 'miss_reader',
  },
  {
    id: 'p0000000-0000-0000-0000-000000000002',
    title: '關於挪威的森林',
    content: '村上筆下那種疏離的溫度，在深夜讀起來特別有共鳴。',
    rating: 4,
    likes: 120,
    commentCount: 12,
    updatedAt: now,
    accountId: 'hua_literary',
  },
  {
    id: 'p0000000-0000-0000-0000-000000000003',
    title: '人類大歷史讀後',
    content: '從演化角度重新理解我們的物種，十分值得一讀。',
    rating: 4,
    likes: 60,
    commentCount: 5,
    updatedAt: now,
    accountId: 'bookworm_ming',
  },
  {
    id: 'p0000000-0000-0000-0000-000000000004',
    title: '最近在讀《人類大歷史》，強烈推薦！',
    content: '每個章節都讓我重新思考我們是誰、從哪裡來。',
    rating: 5,
    likes: 456,
    commentCount: 78,
    updatedAt: now,
    accountId: 'bookworm_ming',
  },
  {
    id: p5,
    title: '乙一＆夏天，重讀筆記',
    content: '重看〈夏天、花火與我的屍體〉，敘事仍舊讓人背脊發涼。乙一真會寫孩子視角的不安。',
    rating: 4,
    likes: 88,
    commentCount: 1,
    updatedAt: now,
    accountId: 'night_owl',
  },
  {
    id: 'p0000000-0000-0000-0000-000000000006',
    title: '《平面國》三刷',
    content: '每次讀到維度諷刺還是會笑，又覺得脊背發涼。給讀理組的朋友也讀得下去。',
    rating: 5,
    likes: 42,
    commentCount: 2,
    updatedAt: now,
    accountId: 'ink_studio',
  },
  {
    id: 'p0000000-0000-0000-0000-000000000007',
    title: '週末讀後：被討厭的勇氣',
    content: '課題分離那章劃了滿滿螢光筆。不是雞湯，是可以在生活裡實作的心理學。',
    rating: 4,
    likes: 201,
    commentCount: 16,
    updatedAt: now,
    accountId: 'shelf_lover',
  },
  {
    id: 'p0000000-0000-0000-0000-000000000008',
    title: '《刺殺騎士團長》上冊，慢讀中',
    content: '讀了兩週還在第一章（開玩笑）。其實已過半，很喜歡洞與隱喻的鋪陳，先記到這裡。',
    rating: 4,
    likes: 55,
    commentCount: 3,
    updatedAt: now,
    accountId: 'night_reader',
  },
  {
    id: 'p0000000-0000-0000-0000-000000000009',
    title: '推理週：東野讀者見面？',
    content: '本週讀了兩本東野，新舊都好看。有沒有喜歡本格＋寫實的讀者要聊天？',
    rating: 4,
    likes: 30,
    commentCount: 0,
    updatedAt: now,
    accountId: 'page_turner',
  },
  {
    id: 'p0000000-0000-0000-0000-00000000000a',
    title: '飲食散文隨筆三篇',
    content: '讀了飲食文學集，很適合飯後。文字清淡但有後勁，像涼拌菜。',
    rating: 3,
    likes: 18,
    commentCount: 0,
    updatedAt: now,
    accountId: 'quiet_stack',
  },
  {
    id: 'p0000000-0000-0000-0000-00000000000b',
    title: '二手書市場的觀察',
    content: '最近在市集收到幾本缺頁的書，也收到封面極品，緣分真的奇妙。',
    rating: 4,
    likes: 64,
    commentCount: 4,
    updatedAt: now,
    accountId: 'book_hunter',
  },
]

export function createLocalDemoPost(input: { title: string; content: string; rating: number }): ReadingPostDto {
  return {
    id: uid(),
    title: input.title,
    content: input.content,
    rating: input.rating,
    likes: 0,
    commentCount: 0,
    updatedAt: new Date().toISOString(),
    accountId: demoUser.accountId,
  }
}

/** 個人頁「書籍」DEMO：示範自己上架的書 */
export const demoMyListedBooks: UserBookSummaryDto[] = [
  {
    userBookId: 'a1111111-1111-1111-1111-111111111111',
    isbn: '9789862139267',
    title: '原子習慣',
    author: '詹姆斯·克利爾',
    description: '習慣改變的實作指南，內頁有筆記。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: demoUser.accountId,
    price: 280,
    bookCondition: 'LikelyNew',
  },
  {
    userBookId: 'a2222222-2222-2222-2222-222222222222',
    isbn: '9789863840928',
    title: '深度工作力',
    author: '卡爾·紐波特',
    description: '專注力在分心時代的實踐，書角微摺痕。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: demoUser.accountId,
    price: 250,
    bookCondition: 'Good',
  },
  {
    userBookId: 'a3333333-3333-3333-3333-333333333333',
    isbn: '9789863845678',
    title: '心流',
    author: '奇克森米哈伊',
    description: '心理學經典，內頁有劃線。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: demoUser.accountId,
    price: 310,
    bookCondition: 'Good',
  },
  {
    userBookId: 'a4444444-4444-4444-4444-444444444444',
    isbn: '9789869200356',
    title: '非暴力溝通',
    author: '馬歇爾·盧森堡',
    description: '職場與家庭都適用，幾乎全新。',
    bookCategory: 'World',
    userBookStatus: 'Listed',
    sellerAccountId: demoUser.accountId,
    price: 270,
    bookCondition: 'LikelyNew',
  },
]

/** DEMO：賣場統計用（僅 isDemo 顯示） */
export const demoStoreStats = { listed: 4, sold: 18, revenue: 1240 }

export const demoSavedPosts: SavedPostDto[] = [
  {
    post: initialDemoPosts[0]!,
    userAccountId: demoUser.accountId,
  },
  {
    post: initialDemoPosts[1]!,
    userAccountId: demoUser.accountId,
  },
  {
    post: initialDemoPosts[2]!,
    userAccountId: demoUser.accountId,
  },
  {
    post: initialDemoPosts[4]!,
    userAccountId: demoUser.accountId,
  },
  {
    post: initialDemoPosts[6]!,
    userAccountId: demoUser.accountId,
  },
  {
    post: initialDemoPosts[7]!,
    userAccountId: demoUser.accountId,
  },
  {
    post: initialDemoPosts[9]!,
    userAccountId: demoUser.accountId,
  },
]

export const demoSavedBooks: SavedBookDto[] = [
  { book: demoBooks[0]!, userAccountId: demoUser.accountId },
  { book: demoBooks[1]!, userAccountId: demoUser.accountId },
  { book: demoBooks[2]!, userAccountId: demoUser.accountId },
  { book: demoBooks[3]!, userAccountId: demoUser.accountId },
  { book: demoBooks[6]!, userAccountId: demoUser.accountId },
  { book: demoBooks[8]!, userAccountId: demoUser.accountId },
  { book: demoBooks[11]!, userAccountId: demoUser.accountId },
  { book: demoMyListedBooks[0]!, userAccountId: demoUser.accountId },
]

export function buildDemoBookDetail(book: UserBookSummaryDto): UserBookListingDetailDto {
  return {
    userBookId: book.userBookId,
    bookCondition: book.bookCondition ?? 'Good',
    sellerPayMethods: ['Cash', 'BankTransfer', 'Other'],
    sellerDeliveryMethods: ['FaceToFace', 'Mail', 'ConvenienceStore', 'Other'],
    price: book.price,
    userBookStatus: book.userBookStatus,
    createdAt: now,
    sellerAccountId: book.sellerAccountId,
    book: { ...book, bookCondition: book.bookCondition },
  }
}

/** DEMO：訂單頁「排隊中」清單 */
export const demoMyWaitingBooks: MyWaitlistEntryDto[] = [
  {
    userBookId: demoBooks[2]!.userBookId,
    queuedAt: '2024-01-05T12:00:00.000Z',
    book: demoBooks[2]!,
  },
  {
    userBookId: demoBooks[5]!.userBookId,
    queuedAt: '2024-01-20T15:20:00.000Z',
    book: demoBooks[5]!,
  },
  {
    userBookId: demoBooks[8]!.userBookId,
    queuedAt: '2024-02-01T09:00:00.000Z',
    book: demoBooks[8]!,
  },
]
