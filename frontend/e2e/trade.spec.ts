import pg from 'pg'
import { expect, test, type Actor } from './support/app'

async function addToCart(buyer: Actor, title: string) {
  await buyer.openBook(title)
  await buyer.page.getByRole('button', { name: '加入購物車' }).click()
  await expect(buyer.page.getByText('你已在購物車保留此書')).toBeVisible()
}

async function checkout(buyer: Actor, note = '') {
  const { page } = buyer
  await page.goto('/cart')
  await page.getByLabel(/出貨方式/).selectOption('FaceToFace')
  await page.getByLabel(/付款方式/).selectOption('Cash')
  if (note) await page.getByLabel('訂單備註（選填）').fill(note)
  await page.getByRole('button', { name: '確認下單' }).click()
  await expect(page).toHaveURL(/\/orders/)
}

const line = (a: Actor, title: string) => a.page.getByRole('listitem').filter({ hasText: title }).filter({ visible: true })

test('完整買賣：下單（含備註）→ 接受 → 出貨 → 確認收貨，雙方互看聯絡方式', async ({ newUser }) => {
  const [seller, buyer] = [await newUser('seller'), await newUser('buyer')]
  const book = await seller.listBook()
  await addToCart(buyer, book.title)
  await checkout(buyer, '請週末面交')
  await expect(line(buyer, book.title)).toContainText('待賣家確認')
  await expect(line(buyer, book.title)).toContainText('請週末面交')

  // 賣家從通知直接進到可以操作的頁面
  await seller.expectNotification(`${buyer.accountId} 下單了您的書《${book.title}》`)
  await seller.page.getByText(new RegExp(`下單了您的書《${book.title}》`)).click()
  await expect(line(seller, book.title)).toContainText('請週末面交')
  await expect(line(seller, book.title)).not.toContainText('ig_') // 成立前不公開聯絡方式
  await line(seller, book.title).getByRole('button', { name: '接受' }).click()
  await expect(line(seller, book.title)).toContainText(`ig_${buyer.accountId}`)
  await line(seller, book.title).getByRole('button', { name: '標記已出貨' }).click()
  await expect(line(seller, book.title)).toContainText('已出貨')

  await buyer.expectNotification(`賣家 ${seller.accountId} 接受了您訂購的《${book.title}》。`)
  await expect(buyer.page.getByText(`賣家 ${seller.accountId} 已出貨您訂購的《${book.title}》。`)).toBeVisible()
  await buyer.page.goto('/orders')
  await expect(line(buyer, book.title)).toContainText(`ig_${seller.accountId}`)
  await line(buyer, book.title).getByRole('button', { name: '確認收貨' }).click()
  await expect(line(buyer, book.title)).toContainText('已完成')

  await seller.expectNotification(`買家 ${buyer.accountId} 已確認收到《${book.title}》。`)
  await seller.page.goto('/sales')
  await expect(seller.page.locator('.stat').filter({ hasText: '150 元' })).toBeVisible()
})

test('賣家拒絕：買家收到通知，書回到架上可以再買', async ({ newUser }) => {
  const [seller, buyer] = [await newUser('seller'), await newUser('buyer')]
  const book = await seller.listBook()
  await addToCart(buyer, book.title)
  await checkout(buyer)
  await seller.page.goto('/orders?tab=sell')
  await line(seller, book.title).getByRole('button', { name: '拒絕' }).click()
  await expect(line(seller, book.title)).toContainText('已拒絕')
  await buyer.expectNotification(`賣家 ${seller.accountId} 拒絕了您訂購的《${book.title}》。`)
  await addToCart(buyer, book.title)
})

test('排隊：書被預約時加入排隊，對方移除後自動遞補並通知', async ({ newUser }) => {
  const [seller, first, second] = [await newUser('seller'), await newUser('first'), await newUser('second')]
  const book = await seller.listBook()
  await second.openBook(book.title) // 先開著頁面；被預約後就不在市集列表了
  await addToCart(first, book.title)
  await second.page.reload()
  await second.page.getByRole('button', { name: '加入排隊' }).click()
  await expect(second.page.getByText('你正在排隊')).toBeVisible()
  await second.page.goto('/orders?tab=queue')
  await expect(line(second, book.title)).toBeVisible()

  await first.page.goto('/cart')
  await first.page.getByRole('button', { name: '移除此商品' }).click()
  await expect(first.page.getByText('目前購物車沒有商品。')).toBeVisible()

  await second.expectNotification(`您排隊的《${book.title}》已輪到您`)
  await second.page.goto('/cart')
  await expect(second.page.getByRole('heading', { name: book.title })).toBeVisible()
})

test('取消排隊；清空購物車', async ({ newUser }) => {
  const [seller, first, second] = [await newUser('seller'), await newUser('first'), await newUser('second')]
  const book = await seller.listBook()
  await second.openBook(book.title)
  await addToCart(first, book.title)
  await second.page.reload()
  await second.page.getByRole('button', { name: '加入排隊' }).click()
  await second.page.getByRole('button', { name: '取消排隊' }).click()
  await expect(second.page.getByText('目前 0 人排隊中')).toBeVisible()

  first.page.on('dialog', (d) => void d.accept())
  await first.page.goto('/cart')
  await first.page.getByRole('button', { name: '清空購物車' }).click()
  await expect(first.page.getByText('目前購物車沒有商品。')).toBeVisible()
  await addToCart(second, book.title)
})

test('兩人同時搶同一本書，只有一個成功', async ({ newUser, request }) => {
  const [seller, a, b] = [await newUser('seller'), await newUser('a'), await newUser('b')]
  const book = await seller.listBook()
  const add = (u: Actor) =>
    request.post(`http://localhost:5099/api/me/cart/items?userBookId=${book.id}`, { headers: { Authorization: `Bearer ${u.token}` } })
  const codes = (await Promise.all([add(a), add(b)])).map((r) => r.status()).sort()
  expect(codes).toEqual([200, 409])
})

test('賣家不能買自己的書；交易中的書不能修改', async ({ newUser }) => {
  const [seller, buyer] = [await newUser('seller'), await newUser('buyer')]
  const book = await seller.listBook()
  await seller.openBook(book.title)
  await expect(seller.page.getByRole('button', { name: '加入購物車' })).toHaveCount(0)
  await addToCart(buyer, book.title)
  await seller.page.reload()
  await expect(seller.page.getByText('交易中或已完成的書不能修改。')).toBeVisible()
})

test('通知：標記全部已讀', async ({ newUser }) => {
  const user = await newUser('reader')
  await user.expectNotification(/歡迎加入黑白冊/)
  await user.page.getByRole('button', { name: '全部已讀' }).click()
  await expect.poll(() => user.api<unknown[]>('GET', '/api/me/notification?unReadOnly=true')).toEqual([])
})

test('購物車保留逾期：背景清理會釋出書籍並通知', async ({ newUser }) => {
  const [seller, buyer] = [await newUser('seller'), await newUser('buyer')]
  const book = await seller.listBook()
  await addToCart(buyer, book.title)

  // 直接把這一筆的保留期限改成過去（不必真的等 24 小時）
  const db = new pg.Client('postgresql://postgres@localhost:54329/second_reader_e2e')
  await db.connect()
  await db.query(`UPDATE "CartItem" SET "ExpiredAt" = now() - interval '1 minute' WHERE "UserBookId" = $1`, [book.id])
  await db.end()

  await expect.poll(async () => (await seller.api<{ userBookStatus: string }>('GET', `/api/books/${book.id}`)).userBookStatus).toBe('Listed')
  await buyer.expectNotification(`您放在購物車的《${book.title}》逾期未結帳`)
})
