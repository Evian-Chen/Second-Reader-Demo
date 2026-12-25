import { expect, test } from './support/app'

test('手機寬度：每一頁都不會左右捲動，主要操作可用', async ({ newUser }) => {
  const [seller, user] = [await newUser('seller'), await newUser('mobile')]
  const book = await seller.listBook()
  const post = await seller.createPost()
  const { page } = user
  await page.setViewportSize({ width: 375, height: 740 })
  for (const path of ['/books', '/posts', '/posts/new', '/books/new', '/cart', '/orders', '/sales', '/notifications', '/me', '/me/books', `/user/${seller.accountId}`, '/search?q=書&tab=books']) {
    await page.goto(path)
    await expect(page.getByRole('main')).toBeVisible()
    await page.waitForLoadState('networkidle')
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)
    expect.soft(overflow, path).toBeLessThanOrEqual(0)
  }
  await user.openPost(seller.accountId, post.title)
  await page.getByRole('button', { name: '按讚' }).click()
  await expect(page.getByRole('button', { name: '收回讚' })).toHaveText('1')
  await user.openBook(book.title)
  await page.getByRole('button', { name: '加入購物車' }).click()
  await expect(page.getByText('你已在購物車保留此書')).toBeVisible()
})
