import { expect, newIsbn, test, unique } from './support/app'

test('上架 → 重複上架會提示 → 編輯 → 下架 → 刪除', async ({ newUser }) => {
  const { page } = await newUser('seller')
  const title = unique('二手書')
  const isbn = newIsbn()
  const fill = async () => {
    await page.goto('/books/new')
    await page.getByPlaceholder('書名 *').fill(title)
    await page.getByPlaceholder('作者 *').fill('某作者')
    await page.getByPlaceholder('ISBN *').fill(isbn)
    await page.getByPlaceholder('價格 (NT$) *').fill('250')
    await page.getByRole('combobox', { name: '分類' }).selectOption('History')
    await page.getByRole('button', { name: '上架書籍' }).last().click()
  }
  await fill()
  await expect(page).toHaveURL(/\/me\/books$/)
  await expect(page.getByText('250 元')).toBeVisible()
  await fill()
  await expect(page.getByText('你已經上架過這本書（相同 ISBN）。')).toBeVisible()

  await page.goto('/me/books')
  await page.getByRole('button', { name: '編輯', exact: true }).click()
  await page.getByLabel('價格 (NT$)').fill('199')
  await page.getByRole('button', { name: '儲存', exact: true }).click()
  await expect(page.getByText('199 元')).toBeVisible()

  page.on('dialog', (d) => void d.accept())
  await page.getByRole('button', { name: '下架', exact: true }).click()
  await expect(page.locator('.book-card').getByText('已下架')).toBeVisible()
  await page.getByRole('button', { name: '刪除', exact: true }).click()
  await expect(page.getByText(/尚未上架任何書籍/)).toBeVisible()
})

test('收藏書籍', async ({ newUser }) => {
  const [seller, reader] = [await newUser('seller'), await newUser('reader')]
  const book = await seller.listBook()
  await reader.openBook(book.title)
  await reader.page.getByTitle('收藏', { exact: true }).click()
  await expect(reader.page.getByTitle('取消收藏')).toBeVisible()
  await reader.page.goto('/me/saved-books')
  await expect(reader.page.getByRole('heading', { name: book.title })).toBeVisible()
})

test('拍照上架：無法辨識的圖片會提示改用手動輸入', async ({ newUser }) => {
  const { page } = await newUser('seller')
  await page.goto('/books/new')
  await page.locator('.scan input[type=file]').setInputFiles({ name: 'x.png', mimeType: 'image/png', buffer: Buffer.from('not an image') })
  await expect(page.getByRole('alert').first()).toBeVisible()
  await expect(page.getByRole('button', { name: '選擇照片' })).toBeEnabled()
})
