import { expect, test, unique } from './support/app'

test('發文（含評分與關聯書籍）→ 編輯 → 刪除', async ({ newUser }) => {
  const { page } = await newUser('author')
  const title = unique('我的心得')
  await page.goto('/posts/new')
  await page.getByPlaceholder('標題').fill(title)
  await page.getByPlaceholder('分享你的閱讀心得或推薦...').fill('第一版內容')
  await page.getByRole('radio', { name: '4 分' }).click()
  await page.getByPlaceholder('搜尋書名、作者或 ISBN').fill('挪威')
  await page.getByRole('button', { name: /挪威的森林/ }).click()
  await page.getByRole('button', { name: '發布貼文' }).last().click()
  await expect(page).toHaveURL(/\/posts$/)

  await page.getByRole('heading', { name: title }).click()
  await expect(page.getByText('第一版內容')).toBeVisible()
  await expect(page.getByText('挪威的森林')).toBeVisible()

  await page.getByRole('button', { name: '編輯' }).click()
  await page.getByPlaceholder('分享你的閱讀心得或推薦...').fill('第二版內容')
  await page.getByRole('button', { name: '儲存變更' }).click()
  await expect(page.getByText('第二版內容')).toBeVisible()
  await expect(page.getByText('挪威的森林')).toBeVisible() // 編輯不會弄丟關聯書籍

  page.on('dialog', (d) => void d.accept())
  await page.getByRole('button', { name: '刪除' }).click()
  await expect(page).toHaveURL(/\/posts$/)
  await expect(page.getByRole('heading', { name: title })).toHaveCount(0)
})

test('按讚 / 收回、收藏 / 取消，重新整理後仍正確，作者收到通知', async ({ newUser }) => {
  const [author, reader] = [await newUser('author'), await newUser('reader')]
  const post = await author.createPost()
  await reader.openPost(author.accountId, post.title)
  const { page } = reader

  await page.getByRole('button', { name: '按讚' }).click()
  await expect(page.getByRole('button', { name: '收回讚' })).toHaveText('1')
  await page.getByRole('button', { name: '收藏', exact: true }).click()
  await expect(page.getByRole('button', { name: '取消收藏' })).toBeVisible()
  // 畫面是先更新的，等伺服器真的存好再重新整理
  await expect.poll(async () => await reader.api('GET', `/api/reading-posts/${post.id}`)).toMatchObject({ likes: 1, likedByMe: true, savedByMe: true })
  await page.reload()
  await expect(page.getByRole('button', { name: '收回讚' })).toHaveText('1')

  await page.goto('/me/saved-posts')
  await expect(page.getByRole('heading', { name: post.title })).toBeVisible()
  await page.getByRole('button', { name: '收回讚' }).click()
  await page.getByRole('button', { name: '取消收藏' }).click()
  await expect(page.getByText('還沒有收藏的貼文。')).toBeVisible()
  await expect.poll(async () => await reader.api('GET', `/api/reading-posts/${post.id}`)).toMatchObject({ likes: 0, likedByMe: false, savedByMe: false })

  await author.expectNotification(`${reader.accountId} 對您的貼文《${post.title}》按讚了。`)
})

test('留言 → 回覆 → 編輯 → 刪除，計數與通知正確', async ({ newUser }) => {
  const [author, reader] = [await newUser('author'), await newUser('reader')]
  const post = await author.createPost()
  await reader.openPost(author.accountId, post.title)
  await reader.page.getByPlaceholder('寫下你的想法…').fill('好文推薦')
  await reader.page.getByRole('button', { name: '送出留言' }).click()
  await expect(reader.page.getByText('好文推薦')).toBeVisible()
  await expect(reader.page.getByRole('heading', { name: '留言 (1)' })).toBeVisible()

  await author.expectNotification(`${reader.accountId} 在您的貼文《${post.title}》底下留言了。`)
  await author.page.getByText(/底下留言了/).click() // 通知可直接點進貼文
  await expect(author.page.getByText('好文推薦')).toBeVisible()
  await author.page.getByRole('button', { name: '回覆', exact: true }).click()
  await author.page.getByPlaceholder('回覆…').fill('謝謝你')
  await author.page.getByRole('button', { name: '送出', exact: true }).click()
  await expect(author.page.getByText('謝謝你')).toBeVisible()
  await expect(author.page.getByRole('heading', { name: '留言 (2)' })).toBeVisible()
  await reader.expectNotification(`${author.accountId} 回覆了您的留言。`)

  await reader.openPost(author.accountId, post.title)
  const comment = reader.page.getByRole('listitem').filter({ hasText: '好文推薦' })
  await comment.getByRole('button', { name: '編輯' }).click()
  await reader.page.getByRole('listitem').getByRole('textbox').first().fill('改過的留言')
  await reader.page.getByRole('button', { name: '儲存' }).click()
  await expect(reader.page.getByText('改過的留言')).toBeVisible()

  reader.page.on('dialog', (d) => void d.accept())
  await reader.page.getByRole('listitem').filter({ hasText: '改過的留言' }).getByRole('button', { name: '刪除' }).click()
  await expect(reader.page.getByText('改過的留言')).toHaveCount(0)
  await expect(reader.page.getByRole('heading', { name: '留言 (1)' })).toBeVisible()
})

test('追蹤 / 取消追蹤、名單與通知', async ({ newUser }) => {
  const [author, fan] = [await newUser('author'), await newUser('fan')]
  await fan.page.goto(`/user/${author.accountId}`)
  await fan.page.getByRole('button', { name: '追蹤', exact: true }).click()
  await expect(fan.page.getByRole('button', { name: '取消追蹤' })).toBeVisible()
  await expect(fan.page.getByText('1 粉絲')).toBeVisible()

  await author.expectNotification(`${fan.accountId} 開始追蹤您了。`)
  await author.page.goto('/me/followers')
  await expect(author.page.getByText(`顯示_${fan.accountId}`)).toBeVisible()

  await fan.page.getByRole('button', { name: '取消追蹤' }).click()
  await expect(fan.page.getByText('0 粉絲')).toBeVisible()
})

test('搜尋貼文、書籍、使用者', async ({ newUser }) => {
  const user = await newUser('finder')
  const key = unique('關鍵')
  await user.createPost(`${key}貼文`)
  await user.listBook(`${key}書`)
  await user.page.goto(`/search?q=${encodeURIComponent(key)}&tab=posts`)
  await expect(user.page.getByRole('heading', { name: `${key}貼文` })).toBeVisible()
  await user.page.getByRole('tab', { name: /^書籍/ }).click()
  await expect(user.page.getByText(`${key}書`)).toBeVisible()
  await user.page.goto(`/search?q=${user.accountId}&tab=users`)
  await expect(user.page.getByRole('main').getByText(`顯示_${user.accountId}`)).toBeVisible()
})
