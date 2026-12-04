import { onBeforeUnmount, ref, watch, type Ref } from 'vue'

/**
 * 通用無限捲動清單：呼叫 `reset()` 載入第一頁，把回傳的 `sentinel` ref 綁在清單尾端的元素上，
 * 元素接近可視範圍就自動載入下一頁。
 * - 以 id 去重（新資料插入造成分頁位移時不會重複）
 * - `reset()` 會作廢尚未回來的舊請求
 * - 載入下一頁失敗時停止自動重試，`failedMore` 為 true，呼叫 `retry()` 再試
 */
export function useInfiniteList<T extends { id: string }>(
  fetchPage: (page: number, pageSize: number) => Promise<T[]>,
  pageSize = 20
) {
  const items = ref<T[]>([]) as Ref<T[]>
  const loading = ref(false)
  const loadingMore = ref(false)
  const error = ref(false)
  const hasMore = ref(true)
  const failedMore = ref(false)
  const sentinel = ref<HTMLElement | null>(null)

  let nextPage = 1
  let token = 0
  let observer: IntersectionObserver | null = null

  async function reset() {
    const my = ++token
    loading.value = true
    loadingMore.value = false
    error.value = false
    failedMore.value = false
    hasMore.value = true
    nextPage = 1
    try {
      const data = await fetchPage(1, pageSize)
      if (my !== token) return
      items.value = data
      nextPage = 2
      hasMore.value = data.length === pageSize
    } catch {
      if (my !== token) return
      items.value = []
      error.value = true
      hasMore.value = false
    } finally {
      if (my === token) loading.value = false
    }
  }

  async function loadMore() {
    if (loading.value || loadingMore.value || !hasMore.value) return
    const my = token
    loadingMore.value = true
    try {
      const data = await fetchPage(nextPage, pageSize)
      if (my !== token) return
      const seen = new Set(items.value.map((i) => i.id))
      items.value = [...items.value, ...data.filter((i) => !seen.has(i.id))]
      nextPage += 1
      hasMore.value = data.length === pageSize
    } catch {
      if (my !== token) return
      failedMore.value = true
      hasMore.value = false
    } finally {
      if (my === token) loadingMore.value = false
    }
  }

  function retry() {
    failedMore.value = false
    hasMore.value = true
    void loadMore()
  }

  if (typeof IntersectionObserver !== 'undefined') {
    observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting)) void loadMore()
      },
      { rootMargin: '120px' }
    )
  }
  // 清單重新渲染時 sentinel 元素會被換掉，每次出現都要重新觀察
  watch(sentinel, (el, old) => {
    if (old) observer?.unobserve(old)
    if (el) observer?.observe(el)
  })
  onBeforeUnmount(() => {
    observer?.disconnect()
    observer = null
  })

  return { items, loading, loadingMore, error, hasMore, failedMore, sentinel, reset, loadMore, retry }
}
