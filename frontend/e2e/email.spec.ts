import { expect, test, type Actor } from './support/app'

const add = (buyer: Actor, bookId: string) => buyer.api('POST', `/api/me/cart/items?userBookId=${bookId}`)
async function order(buyer: Actor, ...bookIds: string[]) {
  for (const id of bookIds) await add(buyer, id)
  const res = await buyer.api<{ orderItems: { id: string }[] }>('POST', '/api/me/cart/checkout', {
    bookMethodsPair: Object.fromEntries(bookIds.map((id) => [id, { paymentMethod: 'Cash', deliveryMethod: 'FaceToFace' }])),
  })
  return res.orderItems.map((i) => i.id)
}
const subjects = (a: Actor) => a.emails().map((m) => m.subject)

test('email 通知：賣家收到新訂單、買家收到結果；關閉後不再寄', async ({ newUser }) => {
  const [seller, buyer, quiet] = [await newUser('seller'), await newUser('buyer'), await newUser('quiet')]
  const books = [await seller.listBook(), await seller.listBook(), await seller.listBook()]

  // 在個人檔案關閉 email 通知，重新整理後仍然是關的
  const { page } = quiet
  await page.goto('/me')
  await page.getByRole('button', { name: '編輯個人檔案' }).click()
  await expect(page.getByText(quiet.email)).toBeVisible()
  await page.getByRole('checkbox', { name: /用 email 通知我/ }).uncheck()
  await page.getByRole('button', { name: '儲存變更' }).click()
  await expect(page.getByRole('checkbox')).toBeHidden()
  await page.reload()
  await page.getByRole('button', { name: '編輯個人檔案' }).click()
  await expect(page.getByRole('checkbox', { name: /用 email 通知我/ })).not.toBeChecked()

  const [quietItem] = await order(quiet, books[2]!.id)
  await expect.poll(() => subjects(seller)).toHaveLength(1)
  const items = await order(buyer, books[0]!.id, books[1]!.id) // 同一位賣家的兩本合併成一封
  await expect.poll(() => subjects(seller).filter((s) => s.endsWith('等 2 本'))).toHaveLength(1)
  expect(seller.emails()).toHaveLength(2)
  expect(seller.emails().every((m) => m.html.includes('/orders?tab=sell'))).toBe(true)

  await seller.api('POST', `/api/me/sales/${quietItem}/accept`)
  await seller.api('POST', `/api/me/sales/${items[0]}/accept`)
  await seller.api('POST', `/api/me/sales/${items[1]}/reject`)
  await expect.poll(() => subjects(buyer).sort()).toEqual([
    expect.stringContaining('賣家已接受你的訂單'),
    expect.stringContaining('賣家無法接受你的訂單'),
  ])
  // 信是依序寄的：後面的都到了，代表沒有寄給關閉通知的人
  expect(quiet.emails()).toEqual([])
})

test('email 通知：排隊輪到時寄信', async ({ newUser }) => {
  const [seller, first, second] = [await newUser('seller'), await newUser('first'), await newUser('second')]
  const book = await seller.listBook()
  await add(first, book.id)
  await second.api('POST', `/api/waitlist/${book.id}?addToWaitlist=true`)
  await first.api('DELETE', `/api/me/cart/items/${book.id}`)
  await expect.poll(() => subjects(second)).toEqual([`你排隊的書輪到你了：《${book.title}》`])
})
