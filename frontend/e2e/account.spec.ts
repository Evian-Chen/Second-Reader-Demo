import { API, expect, test, unique } from './support/app'

test('訪客可以瀏覽市集與貼文，需要登入的頁面會導向登入頁', async ({ page }) => {
  await page.goto('/')
  await expect(page).toHaveURL(/\/posts$/)
  await page.getByRole('button', { name: '二手書市集' }).first().click()
  await expect(page.getByRole('link', { name: /挪威的森林/ }).first()).toBeVisible()
  await page.getByRole('button', { name: '閱讀分享' }).first().click()
  await expect(page.getByRole('heading', { name: '《白夜行》讀後感' })).toBeVisible()
  for (const path of ['/cart', '/me', '/orders', '/sales', '/notifications', '/posts/new', '/books/new']) {
    await page.goto(path)
    await expect(page, path).toHaveURL(/\/login$/)
  }
})

test('登入 → 首次設定個人資料 → 編輯 → 登出', async ({ page }) => {
  const token = unique('e2e_first_')
  const account = unique('first_')
  await page.goto('/login')
  await page.getByPlaceholder(/user_dev_001/).fill(token)
  await page.getByRole('button', { name: '繼續' }).click()
  await expect(page).toHaveURL(/\/books$/)

  // 第一次登入自動跳出設定視窗
  await page.getByPlaceholder('帳號（可保留系統產生的帳號）').fill(account)
  await page.getByPlaceholder('名稱', { exact: true }).fill('新同學')
  await page.getByRole('button', { name: '儲存變更' }).click()
  await expect(page.getByPlaceholder('名稱', { exact: true })).toBeHidden()

  await page.goto('/me')
  await expect(page.getByRole('heading', { name: '新同學' })).toBeVisible()
  await expect(page.getByRole('main').getByText(`@${account}`)).toBeVisible()
  await page.getByRole('button', { name: '編輯個人檔案' }).click()
  await page.getByPlaceholder('個人簡介').fill('喜歡科幻小說')
  await page.getByRole('button', { name: '儲存變更' }).click()
  await expect(page.getByText('喜歡科幻小說')).toBeVisible()

  await page.goto('/notifications')
  await expect(page.getByText(/歡迎加入黑白冊/)).toBeVisible()

  await page.getByRole('button', { name: '新同學' }).click()
  await page.getByRole('button', { name: '登出' }).first().click()
  await expect(page).toHaveURL(/\/login$/)
})

test('切換語言與深色模式，重新整理後保留', async ({ page }) => {
  await page.goto('/books')
  await page.getByRole('combobox', { name: '語言' }).first().selectOption('en')
  await expect(page.getByRole('button', { name: 'Filter' })).toBeVisible()
  await page.getByRole('switch', { name: /dark/i }).first().click()
  await page.reload()
  await expect(page.getByRole('button', { name: 'Filter' })).toBeVisible()
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark')
})

test('API 回應（成功與錯誤）都禁止被快取', async ({ request }) => {
  for (const path of ['/api/books', '/api/me', '/api/books/00000000-0000-0000-0000-000000000000']) {
    const res = await request.get(`${API}${path}`)
    expect(res.headers()['cache-control'], `${path} ${res.status()}`).toBe('private, no-store')
  }
})
