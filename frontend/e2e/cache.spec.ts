import type { Page } from '@playwright/test'
import { API, expect, test, unique } from './support/app'

/** 記錄之後送出的 API 請求（不含登入確認與健康檢查） */
function recordApi(page: Page) {
  const calls: string[] = []
  page.on('request', (r) => {
    const path = r.url().replace(API, '')
    if (r.url().startsWith(API) && r.method() === 'GET' && !['/healthz', '/api/me'].includes(path)) calls.push(path)
  })
  return calls
}
const tab = (page: Page, name: string) => page.getByRole('banner').getByRole('button', { name })
const cards = (page: Page) => page.getByRole('main').locator('.book-card')
const posts = (page: Page) => page.getByRole('main').locator('li.card')

test('回到看過的列表：立即顯示、不重抓，並回到原本的捲動位置', async ({ newUser }) => {
  const reader = await newUser('reader')
  await Promise.all(Array.from({ length: 8 }, () => reader.createPost()))
  const { page } = reader
  await page.goto('/posts')
  await expect(posts(page).nth(5)).toBeVisible()
  await tab(page, '二手書市集').click()
  await expect(cards(page).first()).toBeVisible()

  const calls = recordApi(page)
  await tab(page, '閱讀分享').click()
  await expect(posts(page).first()).toBeVisible()
  await tab(page, '二手書市集').click()
  await expect(cards(page).first()).toBeVisible()
  await tab(page, '閱讀分享').click()
  await expect(posts(page).first()).toBeVisible()
  expect(calls.filter((c) => !c.includes('/comments'))).toEqual([]) // 留言是滑鼠經過卡片時的預先載入

  await posts(page).nth(5).scrollIntoViewIfNeeded()
  const before = await page.evaluate(() => window.scrollY)
  expect(before).toBeGreaterThan(100)
  await posts(page).nth(5).getByRole('heading').click()
  await expect(page).toHaveURL(/\/post\//)
  expect(await page.evaluate(() => window.scrollY)).toBeLessThan(before) // 新頁面從頂端開始
  await page.goBack()
  await expect(posts(page).nth(5)).toBeVisible()
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBeCloseTo(before, -1)
})

test('詳情頁先顯示列表已有的內容，但要等最新狀態回來才能購買', async ({ newUser }) => {
  const [seller, buyer] = [await newUser('seller'), await newUser('buyer')]
  const book = await seller.listBook()
  const { page } = buyer
  await page.goto(`/books?keyword=${encodeURIComponent(book.title)}`)
  await expect(cards(page)).toHaveCount(1)

  let release!: () => void
  const gate = new Promise<void>((r) => (release = r))
  await page.route(`${API}/api/books/${book.id}`, async (route) => {
    await gate
    await route.continue()
  })
  await cards(page).first().click()
  await expect(page.getByRole('heading', { name: book.title, level: 1 })).toBeVisible()
  await expect(page.getByText('150 元').first()).toBeVisible()
  await expect(page.getByRole('button', { name: '加入購物車' })).toBeDisabled()
  release()
  await expect(page.getByRole('button', { name: '加入購物車' })).toBeEnabled()

  await page.goBack()
  await expect(page).toHaveURL(/keyword=/)
  await expect(cards(page)).toHaveCount(1) // 篩選條件還在
})

test('畫面過時時，加入已被別人預約的書會顯示原因並更新畫面', async ({ newUser }) => {
  const [seller, slow, fast] = [await newUser('seller'), await newUser('slow'), await newUser('fast')]
  const book = await seller.listBook()
  await slow.openBook(book.title)
  await expect(slow.page.getByRole('button', { name: '加入購物車' })).toBeEnabled()
  await fast.api('POST', `/api/me/cart/items?userBookId=${book.id}`)
  await slow.page.getByRole('button', { name: '加入購物車' }).click()
  await expect(slow.page.getByRole('alert').first()).toBeVisible()
  await expect(slow.page.getByRole('button', { name: '加入排隊' })).toBeEnabled()
  await expect(slow.page.getByRole('button', { name: '加入購物車' })).toBeDisabled()
})

test('修改後各頁顯示新內容', async ({ newUser }) => {
  const author = await newUser('author')
  await author.createPost()
  const { page } = author
  await page.goto('/me')
  await expect(page.getByRole('link', { name: '1 貼文' })).toBeVisible()
  await tab(page, '閱讀分享').click()
  await expect(posts(page).first()).toBeVisible()

  const title = unique('快取測試')
  await page.getByRole('button', { name: /分享你的閱讀心得/ }).click()
  await page.getByPlaceholder('標題').fill(title)
  await page.getByPlaceholder('分享你的閱讀心得或推薦...').fill('內容')
  await page.getByRole('button', { name: '發布貼文' }).last().click()
  const card = posts(page).filter({ hasText: title })
  await expect(card).toBeVisible()

  // 在詳情頁按讚，回到列表也是已按讚
  await card.getByRole('heading').click()
  await expect(page).toHaveURL(/\/post\//)
  await expect(page.getByRole('heading', { name: '留言 (0)' })).toBeVisible()
  await page.getByRole('main').getByRole('button', { name: '按讚' }).click()
  await expect(page.getByRole('button', { name: '收回讚' })).toHaveText('1')
  await page.goBack()
  await expect(card.getByRole('button', { name: '收回讚' })).toHaveText('1')

  await page.locator('.rail-avatar').click()
  await page.locator('.account-menu').getByRole('button').first().click()
  await expect(page.getByRole('link', { name: '2 貼文' })).toBeVisible()
})

test('登出後換另一個帳號，看不到前一個人的資料', async ({ newUser }) => {
  const [seller, first, second] = [await newUser('seller'), await newUser('first'), await newUser('second')]
  const book = await seller.listBook()
  await first.api('POST', `/api/me/cart/items?userBookId=${book.id}`)
  const { page } = first
  await page.goto('/cart')
  await expect(page.getByRole('heading', { name: book.title })).toBeVisible()

  await page.locator('.rail-avatar').click()
  await page.getByRole('button', { name: '登出' }).click()
  await expect(page).toHaveURL(/\/login/)
  await page.getByRole('textbox').fill(second.token)
  // 購物車的回應先擋住：這段時間也不能出現前一個人的內容
  let release!: () => void
  const gate = new Promise<void>((r) => (release = r))
  await page.route(`${API}/api/me/cart`, async (route) => {
    await gate
    await route.continue()
  })
  await page.getByRole('button', { name: /繼續|登入/ }).click()
  await expect(page).toHaveURL(/\/books/)
  await page.getByRole('button', { name: '購物車', exact: true }).click()
  await expect(page).toHaveURL(/\/cart/)
  await expect(page.getByText(book.title)).toHaveCount(0)
  release()
  await expect(page.getByText('目前購物車沒有商品。')).toBeVisible()
})

test('登入後開啟一本書，資料請求不超過 2 個，且帶回自己的收藏與購物車狀態', async ({ newUser }) => {
  const [seller, buyer] = [await newUser('seller'), await newUser('buyer')]
  const book = await seller.listBook()
  const { page } = buyer
  await buyer.openBook(book.title)
  const url = page.url()
  await page.getByRole('button', { name: '加入購物車' }).click()
  await expect(page.getByText('你已在購物車保留此書')).toBeVisible()
  await page.locator('.title-row').getByRole('button').click()
  await expect(page.locator('.title-row').getByRole('button')).toHaveAttribute('aria-pressed', 'true')

  const calls = recordApi(page)
  await page.goto(url) // 重新載入：沒有任何快取
  await expect(page.getByText('你已在購物車保留此書')).toBeVisible()
  await expect(page.locator('.title-row').getByRole('button')).toHaveAttribute('aria-pressed', 'true')
  await page.waitForLoadState('networkidle')
  expect(calls.length, calls.join(', ')).toBeLessThanOrEqual(2)
})
