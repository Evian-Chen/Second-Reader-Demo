import { QueryClient, VueQueryPlugin } from '@tanstack/vue-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { createApp, defineComponent, h, ref } from 'vue'
import { useInfiniteList } from '../useInfiniteList'

type Item = { id: string }
const items = (...ids: string[]) => ids.map((id) => ({ id }))
const ids = (list: { items: { value: Item[] } }) => list.items.value.map((i) => i.id)

let queryClient: QueryClient
const cleanups: (() => void)[] = []
afterEach(() => cleanups.splice(0).forEach((f) => f()))

/** 在一個真的元件裡執行 composable；`reuse` 沿用上一次的快取（模擬離開頁面再回來） */
function setup(
  fetchPage: (key: string, page: number, size: number) => Promise<Item[]>,
  { key = ref('k'), staleTime = 60_000, reuse = false } = {}
) {
  if (!reuse) queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  let api!: ReturnType<typeof useInfiniteList<Item>>
  const app = createApp(
    defineComponent({
      setup() {
        api = useInfiniteList<Item>(
          () => ({ queryKey: [key.value], staleTime, fetchPage: (page, size) => fetchPage(key.value, page, size) }),
          2
        )
        return () => h('div')
      },
    })
  )
  app.use(VueQueryPlugin, { queryClient })
  app.mount(document.createElement('div'))
  let mounted = true
  const unmount = () => {
    if (mounted) app.unmount()
    mounted = false
  }
  cleanups.push(unmount)
  return { api, unmount }
}

describe('useInfiniteList', () => {
  it('loads the first page and knows when there is more', async () => {
    const fetch = vi.fn().mockResolvedValue(items('a', 'b'))
    const { api } = setup(fetch)
    expect(api.loading.value).toBe(true)
    await vi.waitFor(() => expect(ids(api)).toEqual(['a', 'b']))
    expect(fetch).toHaveBeenCalledWith('k', 1, 2)
    expect(api.hasMore.value).toBe(true) // 剛好一頁滿 → 可能還有
  })

  it('stops when a page comes back short', async () => {
    const { api } = setup(vi.fn().mockResolvedValue(items('a')))
    await vi.waitFor(() => expect(ids(api)).toEqual(['a']))
    expect(api.hasMore.value).toBe(false)
  })

  it('appends later pages and removes duplicates by id', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(items('a', 'b')).mockResolvedValueOnce(items('b', 'c'))
    const { api } = setup(fetch)
    await vi.waitFor(() => expect(api.hasMore.value).toBe(true))
    await api.loadMore()
    await vi.waitFor(() => expect(ids(api)).toEqual(['a', 'b', 'c'])) // b 因為新資料插入而重複出現
    expect(fetch).toHaveBeenLastCalledWith('k', 2, 2)
  })

  it('shows every loaded page at once when coming back, without a request while fresh', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(items('a', 'b')).mockResolvedValueOnce(items('c'))
    const first = setup(fetch)
    await vi.waitFor(() => expect(first.api.hasMore.value).toBe(true))
    await first.api.loadMore()
    first.unmount()

    const { api } = setup(fetch, { reuse: true })
    expect(api.loading.value).toBe(false)
    expect(ids(api)).toEqual(['a', 'b', 'c'])
    await new Promise((r) => setTimeout(r, 20))
    expect(fetch).toHaveBeenCalledTimes(2)
  })

  it('shows old data while refreshing once it is stale', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(items('old')).mockResolvedValueOnce(items('new'))
    const first = setup(fetch, { staleTime: 0 })
    await vi.waitFor(() => expect(ids(first.api)).toEqual(['old']))
    first.unmount()

    const { api } = setup(fetch, { staleTime: 0, reuse: true })
    expect(api.loading.value).toBe(false)
    expect(ids(api)).toEqual(['old'])
    await vi.waitFor(() => expect(ids(api)).toEqual(['new']))
  })

  it('reports an error when the first page fails', async () => {
    const { api } = setup(vi.fn().mockRejectedValue(new Error('down')))
    await vi.waitFor(() => expect(api.error.value).toBeTruthy())
    expect(api.items.value).toEqual([])
    expect(api.loading.value).toBe(false)
  })

  it('keeps loaded items when a later page fails and resumes on loadMore()', async () => {
    const fetch = vi
      .fn()
      .mockResolvedValueOnce(items('a', 'b'))
      .mockRejectedValueOnce(new Error('down'))
      .mockResolvedValueOnce(items('c'))
    const { api } = setup(fetch)
    await vi.waitFor(() => expect(api.hasMore.value).toBe(true))
    await api.loadMore()
    await vi.waitFor(() => expect(api.failedMore.value).toBe(true))
    expect(api.items.value).toHaveLength(2)

    await api.loadMore()
    await vi.waitFor(() => expect(ids(api)).toEqual(['a', 'b', 'c']))
    expect(api.failedMore.value).toBe(false)
  })

  it('never shows the answer of a previous keyword', async () => {
    let finishOld!: (v: Item[]) => void
    const key = ref('old')
    const { api } = setup(
      (k) => (k === 'old' ? new Promise((r) => (finishOld = r)) : Promise.resolve(items('new'))),
      { key }
    )
    key.value = 'new'
    await vi.waitFor(() => expect(ids(api)).toEqual(['new']))
    finishOld(items('old'))
    await new Promise((r) => setTimeout(r, 10))
    expect(ids(api)).toEqual(['new'])
  })
})
