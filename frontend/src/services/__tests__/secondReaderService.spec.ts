import { beforeEach, describe, expect, it, vi } from 'vitest'

const api = vi.hoisted(() => ({
  get: vi.fn(),
  post: vi.fn(),
  put: vi.fn(),
  delete: vi.fn(),
}))
vi.mock('@/api/axiosInstance', () => ({ default: api }))

import { secondReaderService as s } from '../secondReaderService'

beforeEach(() => vi.clearAllMocks())

describe('secondReaderService 路徑與動詞（對應後端 Controller）', () => {
  it('收藏 / 取消收藏貼文', () => {
    s.savePost('p1')
    s.unsavePost('p1')
    expect(api.post).toHaveBeenCalledWith('/api/me/saved/posts/p1')
    expect(api.delete).toHaveBeenCalledWith('/api/me/saved/posts/p1')
  })

  it('編輯 / 刪除貼文', () => {
    const payload = { title: 't', content: 'c', rating: 3, bookId: null }
    s.updatePost('p1', payload)
    s.deletePost('p1')
    expect(api.put).toHaveBeenCalledWith('/api/reading-posts/p1', payload)
    expect(api.delete).toHaveBeenCalledWith('/api/reading-posts/p1')
  })

  it('書況照片與頭像用 multipart 上傳', () => {
    const image = new Blob(['x'], { type: 'image/jpeg' })
    s.addBookPhoto('b1', image)
    s.setAvatar(image)
    for (const [fn, path] of [[api.post, '/api/books/b1/photos'], [api.put, '/api/me/avatar']] as const) {
      const [url, form] = fn.mock.calls[0] as [string, FormData]
      expect(url).toBe(path)
      expect((form.get('Image') as File).size).toBe(1)
    }
    s.deleteBookPhoto('b1', 'p1')
    s.removeAvatar()
    expect(api.delete.mock.calls.map((c) => c[0])).toEqual(['/api/books/b1/photos/p1', '/api/me/avatar'])
  })

  it('書籍：編輯、下架（預設軟刪除，hard 才帶參數）', () => {
    s.deleteBook('b1')
    s.deleteBook('b1', true)
    expect(api.delete).toHaveBeenNthCalledWith(1, '/api/books/b1', { params: undefined })
    expect(api.delete).toHaveBeenNthCalledWith(2, '/api/books/b1', { params: { hard: true } })
    const payload = {
      bookCondition: 'Good' as const,
      sellerPayMethods: ['Cash' as const],
      sellerDeliveryMethods: ['FaceToFace' as const],
      price: 100,
      userBookStatus: 'Listed' as const,
    }
    s.updateBook('b1', payload)
    expect(api.put).toHaveBeenCalledWith('/api/books/b1', payload)
  })

  it('書目：發文選書搜尋與以 ISBN 建立', () => {
    s.searchCatalogForPost('哈利', 5)
    s.getOrCreateCatalogBook('9780000000000')
    expect(api.get).toHaveBeenCalledWith('/api/books/catalog', { params: { keyword: '哈利', limit: 5 } })
    expect(api.post).toHaveBeenCalledWith('/api/books/catalog', { isbn: '9780000000000' })
  })

  it('刪除留言、清空購物車', () => {
    s.deleteComment('c1')
    s.clearCart()
    expect(api.delete).toHaveBeenCalledWith('/api/comments/c1')
    expect(api.delete).toHaveBeenCalledWith('/api/me/cart')
  })

  it('單筆通知（只讀）與單筆訂單 / 銷售明細', () => {
    s.getNotificationById('n1')
    s.getOrderItemById('o1')
    s.getSaleItemById('o1')
    expect(api.get).toHaveBeenCalledWith('/api/me/notification/n1')
    expect(api.get).toHaveBeenCalledWith('/api/me/order/item/o1')
    expect(api.get).toHaveBeenCalledWith('/api/me/sales/o1')
  })

  it('按讚冪等：PUT 讚、DELETE 取消', () => {
    s.likePost('p1', 1)
    s.likePost('p1', -1)
    expect(api.put).toHaveBeenCalledWith('/api/reading-posts/p1/like')
    expect(api.delete).toHaveBeenCalledWith('/api/reading-posts/p1/like')
  })
})
