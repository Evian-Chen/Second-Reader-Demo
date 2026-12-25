import { API, expect, newIsbn, test, unique } from './support/app'

/** 真正的圖片：直接用頁面截圖 */
const picture = async (page: import('@playwright/test').Page, name = 'photo.png') => ({ name, mimeType: 'image/png', buffer: await page.screenshot() })
const loaded = (img: import('@playwright/test').Locator) => expect.poll(() => img.evaluate((i: HTMLImageElement) => i.naturalWidth)).toBeGreaterThan(0)

test('書況照片：上架時附照片 → 買家看得到 → 編輯增刪 → 取消不影響', async ({ newUser }) => {
  test.slow() // 步驟多，且要處理圖片
  const [seller, buyer] = [await newUser('seller'), await newUser('buyer')]
  const { page } = seller
  const title = unique('有照片的書')
  await page.goto('/books/new')
  const photo = await picture(page)
  await page.getByPlaceholder('書名 *').fill(title)
  await page.getByPlaceholder('作者 *').fill('某作者')
  await page.getByPlaceholder('ISBN *').fill(newIsbn())
  await page.getByTestId('book-photos').setInputFiles({ name: 'x.png', mimeType: 'image/png', buffer: Buffer.from('not an image') })
  await expect(page.getByText(/無法讀取這張圖片/)).toBeVisible()
  await page.getByTestId('book-photos').setInputFiles([photo, photo])
  await expect(page.getByAltText(/張照片預覽/)).toHaveCount(2)
  // 第一張裁成直式，第二張保留原圖
  await page.getByRole('button', { name: '裁切第 1 張照片' }).click()
  await page.getByRole('button', { name: '套用' }).click()
  await expect(page.getByRole('dialog')).toBeHidden()
  const ratio = (n: number) => page.getByAltText(`第 ${n} 張照片預覽`).evaluate((i: HTMLImageElement) => i.naturalWidth / i.naturalHeight)
  await expect.poll(() => ratio(1)).toBeCloseTo(3 / 4, 2)
  expect(await ratio(2)).toBeGreaterThan(1)
  await page.getByRole('button', { name: '上架書籍' }).last().click()
  await expect(page).toHaveURL(/\/me\/books$/)
  await loaded(page.locator('.book-card .cover img'))

  // 買家：書籍頁看得到兩張，圖片可以長期快取
  await buyer.openBook(title)
  await loaded(buyer.page.getByAltText(`《${title}》的書況照片 1`))
  await buyer.page.getByRole('button', { name: '看第 2 張照片' }).click()
  await loaded(buyer.page.getByAltText(`《${title}》的書況照片 2`))
  const src = await buyer.page.getByAltText(`《${title}》的書況照片 2`).getAttribute('src')
  const res = await buyer.page.request.get(src!)
  expect(res.headers()['cache-control']).toContain('immutable')
  expect(res.headers()['content-type']).toBe('image/jpeg')
  expect((await res.body()).length).toBeLessThan(200 * 1024)

  // 編輯：移除一張後取消 → 沒有變化
  const openEdit = async () => {
    await page.goto('/me/books')
    await page.getByRole('button', { name: '編輯', exact: true }).click()
  }
  await openEdit()
  await page.getByRole('button', { name: '移除第 1 張照片' }).click()
  await page.getByRole('button', { name: '取消', exact: true }).click()
  // 移除一張、再加三張 → 只放得下兩張
  await openEdit()
  await expect(page.getByAltText(/張照片預覽/)).toHaveCount(2)
  await page.getByRole('button', { name: '移除第 1 張照片' }).click()
  await page.getByTestId('book-photos').setInputFiles([photo, photo, photo])
  await expect(page.getByText('最多只能放 3 張照片。')).toBeVisible()
  await expect(page.getByAltText(/張照片預覽/)).toHaveCount(3)
  await page.getByRole('button', { name: '儲存', exact: true }).click()
  await expect(page.getByText('已儲存')).toBeVisible()
  await buyer.page.reload()
  await expect(buyer.page.getByRole('button', { name: /看第 \d 張照片/ })).toHaveCount(3)
})

test('圖片 API：別人不能動我的照片，假圖片與過大的檔案會被擋', async ({ newUser, request }) => {
  const [seller, other] = [await newUser('seller'), await newUser('other')]
  const book = await seller.listBook()
  const png = await seller.page.screenshot()
  const upload = (token: string, buffer: Buffer) =>
    request.post(`${API}/api/books/${book.id}/photos`, {
      headers: { Authorization: `Bearer ${token}` },
      multipart: { Image: { name: 'x.png', mimeType: 'image/png', buffer } },
    })
  expect((await upload(other.token, png)).status()).toBe(403)
  expect((await (await upload(seller.token, Buffer.from('<html>'))).json()).code).toBe('IMAGE_INVALID')
  expect((await (await upload(seller.token, Buffer.concat([png, Buffer.alloc(600 * 1024)]))).json()).code).toBe('IMAGE_TOO_LARGE')
  // 同時上傳也不會超過三張
  const codes = (await Promise.all(Array.from({ length: 6 }, () => upload(seller.token, png)))).map((r) => r.status())
  expect(codes.every((c) => c === 200 || c === 409)).toBe(true)
  const { photoIds } = await seller.api<{ photoIds: string[] }>('GET', `/api/books/${book.id}`)
  expect(photoIds.length).toBeGreaterThan(0)
  expect(photoIds.length).toBeLessThanOrEqual(3)
  const missing = await request.get(`${API}/api/images/${crypto.randomUUID()}`)
  expect(missing.status()).toBe(404)
  expect(missing.headers()['cache-control']).toContain('no-store')
})

test('頭像：上傳後別人在貼文看得到，移除後恢復成第一個字', async ({ newUser }) => {
  const [author, reader] = [await newUser('author'), await newUser('reader')]
  const post = await author.createPost()
  const { page } = author
  await page.goto('/me')
  await page.getByRole('button', { name: '編輯個人檔案' }).click()
  await page.getByTestId('avatar').setInputFiles(await picture(page))
  // 選完直接進入裁切；拖曳、縮放、旋轉後套用
  const crop = page.getByRole('dialog', { name: '調整圖片' })
  const frame = crop.locator('canvas')
  const pixels = () => frame.evaluate((c: HTMLCanvasElement) => c.toDataURL())
  await expect(crop.getByRole('button', { name: '套用' })).toBeEnabled()
  const box = (await frame.boundingBox())!
  const changes = async (act: () => Promise<unknown>) => {
    const before = await pixels()
    await act()
    await expect.poll(pixels).not.toBe(before)
  }
  await changes(() => crop.getByRole('slider').fill('2'))
  await changes(async () => {
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2)
    await page.mouse.down()
    await page.mouse.move(box.x + box.width / 4, box.y + box.height / 4, { steps: 3 })
    await page.mouse.up()
  })
  await changes(() => crop.getByRole('button', { name: '旋轉' }).click())
  await crop.getByRole('button', { name: '套用' }).click()
  await expect(crop).toBeHidden()
  const preview = page.getByAltText('新頭像預覽')
  await expect(preview).toBeVisible()
  expect(await preview.evaluate((i: HTMLImageElement) => [i.naturalWidth, i.naturalHeight])).toEqual([256, 256])
  // 再次調整後取消，不影響已套用的結果
  const applied = await preview.getAttribute('src')
  await page.getByRole('button', { name: '裁切', exact: true }).click()
  await crop.getByRole('button', { name: '取消' }).click()
  await expect(preview).toHaveAttribute('src', applied!)
  await page.getByRole('button', { name: '儲存變更' }).click()
  await loaded(page.locator('.profile-head .avatar img'))
  await loaded(page.locator('.rail-avatar img'))

  await reader.openPost(author.accountId, post.title)
  await loaded(reader.page.locator('article .avatar img'))

  await page.getByRole('button', { name: '編輯個人檔案' }).click()
  await page.getByRole('button', { name: '移除頭像' }).click()
  await page.getByRole('button', { name: '儲存變更' }).click()
  await expect(page.locator('.rail-avatar')).toHaveText('顯')
  await reader.page.reload()
  await expect(reader.page.locator('article .avatar')).toHaveText('a')
})
