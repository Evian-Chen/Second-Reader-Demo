import { describe, expect, it, vi } from 'vitest'
import { createApp, defineComponent, h } from 'vue'
import { useInfiniteList } from '../useInfiniteList'

type Item = { id: string }

/** 在一個真的元件裡執行 composable（它用了 onBeforeUnmount） */
function setup<T extends Item>(fetchPage: (page: number, size: number) => Promise<T[]>, pageSize = 2) {
  let api!: ReturnType<typeof useInfiniteList<T>>
  const app = createApp(defineComponent({ setup() { api = useInfiniteList(fetchPage, pageSize); return () => h('div') } }))
  app.mount(document.createElement('div'))
  return { api, unmount: () => app.unmount() }
}

const items = (...ids: string[]) => ids.map((id) => ({ id }))
const deferred = <T,>() => {
  let resolve!: (v: T) => void
  const promise = new Promise<T>((r) => (resolve = r))
  return { promise, resolve }
}

describe('useInfiniteList', () => {
  it('loads the first page on reset and knows when there is more', async () => {
    const fetch = vi.fn().mockResolvedValue(items('a', 'b'))
    const { api } = setup(fetch)

    await api.reset()

    expect(fetch).toHaveBeenCalledWith(1, 2)
    expect(api.items.value.map((i) => i.id)).toEqual(['a', 'b'])
    expect(api.hasMore.value).toBe(true)          // 剛好一頁滿 → 可能還有
  })

  it('stops when a page comes back short', async () => {
    const { api } = setup(vi.fn().mockResolvedValue(items('a')))
    await api.reset()
    expect(api.hasMore.value).toBe(false)
  })

  it('appends later pages and removes duplicates by id', async () => {
    const fetch = vi.fn()
      .mockResolvedValueOnce(items('a', 'b'))
      .mockResolvedValueOnce(items('b', 'c'))      // b 因為新資料插入而重複出現
    const { api } = setup(fetch)

    await api.reset()
    await api.loadMore()

    expect(fetch).toHaveBeenLastCalledWith(2, 2)
    expect(api.items.value.map((i) => i.id)).toEqual(['a', 'b', 'c'])
  })

  it('does not fetch more when there is nothing more or a load is already running', async () => {
    const gate = deferred<Item[]>()
    const fetch = vi.fn().mockResolvedValueOnce(items('a', 'b')).mockReturnValueOnce(gate.promise)
    const { api } = setup(fetch)
    await api.reset()

    const first = api.loadMore()
    await api.loadMore()                           // 第一個還沒回來：略過
    expect(fetch).toHaveBeenCalledTimes(2)
    gate.resolve(items('c'))
    await first
    await api.loadMore()                           // 已經沒有更多
    expect(fetch).toHaveBeenCalledTimes(2)
  })

  it('shows an error state when the first page fails', async () => {
    const { api } = setup(vi.fn().mockRejectedValue(new Error('down')))
    await api.reset()
    expect(api.error.value).toBe(true)
    expect(api.items.value).toEqual([])
    expect(api.loading.value).toBe(false)
  })

  it('stops auto-retrying when a later page fails and resumes on retry()', async () => {
    const fetch = vi.fn()
      .mockResolvedValueOnce(items('a', 'b'))
      .mockRejectedValueOnce(new Error('down'))
      .mockResolvedValueOnce(items('c'))
    const { api } = setup(fetch)
    await api.reset()

    await api.loadMore()
    expect(api.failedMore.value).toBe(true)
    expect(api.hasMore.value).toBe(false)
    expect(api.items.value).toHaveLength(2)         // 已載入的不會消失

    api.retry()
    await vi.waitFor(() => expect(api.items.value.map((i) => i.id)).toEqual(['a', 'b', 'c']))
    expect(api.failedMore.value).toBe(false)
  })

  it('a reset discards the response of an older request', async () => {
    const slow = deferred<Item[]>()
    const fetch = vi.fn().mockReturnValueOnce(slow.promise).mockResolvedValueOnce(items('new'))
    const { api } = setup(fetch)

    const old = api.reset()
    await api.reset()
    slow.resolve(items('old-1', 'old-2'))
    await old

    expect(api.items.value.map((i) => i.id)).toEqual(['new'])
    expect(api.loading.value).toBe(false)
  })
})
