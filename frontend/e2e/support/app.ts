import { randomUUID } from 'node:crypto'
import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { expect, test as base, type APIRequestContext, type Browser, type Page } from '@playwright/test'

export const API = 'http://localhost:5099'
const EMAIL_DIR = join(tmpdir(), 'second-reader-e2e', 'emails') // 與 server.mjs 一致

/** 產生合法且不重複的 ISBN-13 */
export function newIsbn() {
  const body = '979' + String(Math.floor(Math.random() * 1e9)).padStart(9, '0')
  const sum = [...body].reduce((a, d, i) => a + Number(d) * (i % 2 ? 3 : 1), 0)
  return body + ((10 - (sum % 10)) % 10)
}
export const unique = (prefix: string) => `${prefix}${randomUUID().slice(0, 8)}`

/** 一位獨立的測試使用者：有自己的瀏覽器（localStorage）與直接呼叫 API 的能力 */
export class Actor {
  constructor(
    readonly page: Page,
    readonly token: string,
    readonly accountId: string,
    private readonly request: APIRequestContext
  ) {}

  get email() {
    return `${this.accountId}@example.com`
  }

  /** 寄給這位使用者的信（後端設定成存檔，不會真的寄出） */
  emails(): { subject: string; html: string }[] {
    if (!existsSync(EMAIL_DIR)) return []
    return readdirSync(EMAIL_DIR)
      .filter((f) => f.endsWith('.json'))
      .map((f) => JSON.parse(readFileSync(join(EMAIL_DIR, f), 'utf8')) as { to: string; subject: string; html: string })
      .filter((m) => m.to === this.email)
  }

  async api<T = unknown>(method: 'GET' | 'POST' | 'PUT' | 'DELETE', path: string, data?: unknown): Promise<T> {
    const res = await this.request.fetch(API + path, { method, data: data as never, headers: { Authorization: `Bearer ${this.token}`, 'X-Dev-Email': this.email } })
    expect(res.ok(), `${method} ${path} → ${res.status()} ${await res.text()}`).toBe(true)
    const text = await res.text()
    return (text ? JSON.parse(text) : undefined) as T
  }

  /** 準備資料：上架一本書 */
  async listBook(title = unique('書'), price = 150) {
    const res = await this.api<{ created: { userBookId: string }[] }>('POST', '/api/books', [
      {
        bookCondition: 'Good', sellerPayMethods: ['Cash', 'BankTransfer'], sellerDeliveryMethods: ['FaceToFace', 'Mail'], price,
        userBookStatus: 'Listed',
        book: { isbn: newIsbn(), title, author: '測試作者', description: '測試描述', bookCategory: 'World', userBookStatus: 'Listed', sellerAccountId: this.accountId, price },
      },
    ])
    return { id: res.created[0]!.userBookId, title }
  }

  async createPost(title = unique('貼文')) {
    const res = await this.api<{ id: string }>('POST', '/api/reading-posts', { title, content: '內容內容', rating: 4 })
    return { id: res.id, title }
  }

  /** 從市集搜尋進入書籍頁（使用者實際的路徑） */
  async openBook(title: string) {
    await this.page.goto('/books')
    await this.page.getByPlaceholder('搜尋書名、作者...').fill(title)
    await this.page.getByRole('button', { name: '篩選' }).click()
    await this.page.getByRole('link', { name: title }).first().click()
    await expect(this.page.getByRole('heading', { name: title, level: 1 })).toBeVisible()
  }

  /** 從個人頁點進貼文 */
  async openPost(authorAccountId: string, title: string) {
    await this.page.goto(`/user/${authorAccountId}`)
    await this.page.getByRole('heading', { name: title }).click()
    await expect(this.page.getByRole('heading', { name: title, level: 1 })).toBeVisible()
  }

  async expectNotification(text: string | RegExp) {
    await this.page.goto('/notifications')
    await expect(this.page.getByText(text).first()).toBeVisible()
  }
}

type Fixtures = { newUser: (name: string, options?: { profile?: boolean }) => Promise<Actor> }

/** `newUser('seller')`：建立全新使用者並登入；測試之間互不影響，可以平行執行 */
export const test = base.extend<Fixtures>({
  newUser: async ({ browser, request }, use) => {
    const contexts: Awaited<ReturnType<Browser['newContext']>>[] = []
    await use(async (name, { profile = true } = {}) => {
      const token = `e2e_${unique(name)}`
      const accountId = unique(`${name}_`.toLowerCase())
      const context = await browser.newContext({ locale: 'zh-TW', baseURL: 'http://localhost:5174' })
      contexts.push(context)
      await context.addInitScript((t) => localStorage.setItem('second_reader_token', t), token)
      const page = await context.newPage()
      // 頁面上任何未處理的錯誤都算測試失敗
      page.on('pageerror', (e) => expect.soft(null, `page error: ${e.message}`).not.toBeNull())
      // 分頁當掉通常是電腦記憶體不足，不是程式錯誤；標示出來才不會誤判
      page.on('crash', () => expect.soft(null, 'browser tab crashed (out of memory?)').not.toBeNull())
      const actor = new Actor(page, token, accountId, request)
      if (profile) {
        await actor.api('PUT', '/api/me', {
          accountId, instagramAccount: `ig_${accountId}`, threadsAccount: '',
          userProfile: { displayName: `顯示_${accountId}`, bio: '' },
        })
      }
      return actor
    })
    await Promise.all(contexts.map((c) => c.close()))
  },
})
export { expect }
