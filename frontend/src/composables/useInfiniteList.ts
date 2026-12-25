import { useInfiniteQuery, type InfiniteData, type QueryKey } from '@tanstack/vue-query'
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'

/** 分頁列表的資料來源（定義在 queries/options.ts） */
export interface ListSource<T> {
  queryKey: QueryKey
  fetchPage: (page: number, pageSize: number) => Promise<T[]>
  staleTime?: number
  enabled?: boolean
}

type WithId = { id: string } | { userBookId: string } | { accountId: string }
const idOf = (x: WithId) => ('id' in x ? x.id : 'userBookId' in x ? x.userBookId : x.accountId)

export function listQuery<T>(source: ListSource<T>, pageSize = 20) {
  return {
    queryKey: source.queryKey,
    queryFn: ({ pageParam }: { pageParam: number }) => source.fetchPage(pageParam, pageSize),
    initialPageParam: 1,
    // 一頁滿了代表可能還有下一頁
    getNextPageParam: (last: T[], _all: T[][], page: number) => (last.length >= pageSize ? page + 1 : undefined),
    ...(source.staleTime === undefined ? {} : { staleTime: source.staleTime }),
    enabled: source.enabled ?? true,
  }
}

/** 接近畫面底部多少像素就開始載入下一頁 */
const LOAD_AHEAD = 200

/**
 * 有快取的無限捲動清單：把回傳的 `sentinel` ref 綁在清單尾端的元素上，接近可視範圍就自動載入下一頁。
 * - 回到看過的清單時，立即顯示所有已載入的頁
 * - 以 id 去重（新資料插入造成分頁位移時不會重複）
 * - 載入下一頁失敗時停止自動重試，`failedMore` 為 true，呼叫 `loadMore()` 再試
 */
export function useInfiniteList<T extends WithId>(source: () => ListSource<T>, pageSize = 20) {
  const query = useInfiniteQuery<T[], Error, InfiniteData<T[], number>, QueryKey, number>(
    computed(() => listQuery(source(), pageSize))
  )

  const items = computed(() => {
    const seen = new Set<string>()
    return (query.data.value?.pages.flat() ?? []).filter((x) => !seen.has(idOf(x)) && !!seen.add(idOf(x))) as T[]
  })
  const loading = computed(() => query.isLoading.value)
  const hasMore = computed(() => !!query.hasNextPage.value)
  const failedMore = computed(() => query.isFetchNextPageError.value)

  async function loadMore() {
    if (!hasMore.value || query.isFetching.value) return
    await query.fetchNextPage()
  }

  const sentinel = ref<HTMLElement | null>(null)
  async function loadMoreIfVisible() {
    await nextTick()
    const el = sentinel.value
    if (!el || failedMore.value) return
    // display: none 的元素（例如隱藏的分頁）沒有版面，不載入
    if (el.offsetParent !== null && el.getBoundingClientRect().top < window.innerHeight + LOAD_AHEAD) await loadMore()
  }

  let observer: IntersectionObserver | null = null
  if (typeof IntersectionObserver !== 'undefined') {
    observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting)) void loadMoreIfVisible()
      },
      { rootMargin: `${LOAD_AHEAD}px` }
    )
    // 載入後仍沒填滿畫面時不會再觸發 observer，所以每次載入完都檢查一次
    watch(query.isFetching, (fetching) => {
      if (!fetching) void loadMoreIfVisible()
    })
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

  return {
    items,
    data: query.data,
    error: query.error,
    /** 第一次載入（沒有任何快取可以顯示） */
    loading,
    loadingMore: query.isFetchingNextPage,
    hasMore,
    failedMore,
    sentinel,
    refetch: query.refetch,
    loadMore,
  }
}
