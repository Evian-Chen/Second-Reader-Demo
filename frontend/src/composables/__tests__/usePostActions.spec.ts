import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ReadingPostDto } from '@/api/types/secondReader'

const likePost = vi.fn()
const savePost = vi.fn()
const unsavePost = vi.fn()
const push = vi.fn()
let loggedIn = true

vi.mock('vue-router', () => ({ useRouter: () => ({ push }) }))
vi.mock('@/services/secondReaderService', () => ({
  secondReaderService: { likePost: (...a: unknown[]) => likePost(...a), savePost: (...a: unknown[]) => savePost(...a), unsavePost: (...a: unknown[]) => unsavePost(...a) },
}))
vi.mock('@/stores/auth', () => ({ useAuthStore: () => ({ ready: async () => loggedIn }) }))
vi.mock('@/stores/demoData', () => ({ useDemoDataStore: () => ({}) }))
vi.mock('@/config/demoMode', () => ({ isDemoMode: false }))
vi.mock('@/utils/toast', () => ({ notify: { error: vi.fn() } }))

import { patchPost } from '@/queries/changes'
import { queryClient } from '@/queries/client'
import { keys } from '@/queries/keys'
import { usePostActions } from '../usePostActions'

const original = { id: 'p', likes: 3, likedByMe: false, savedByMe: false } as unknown as ReadingPostDto
const inFeed = () => queryClient.getQueryData<{ pages: ReadingPostDto[][] }>(keys.feed)!.pages[0]![0]!
const inDetail = () => queryClient.getQueryData<ReadingPostDto>(keys.post('p'))!

function deferred<T>() {
  let resolve!: (v: T) => void
  const promise = new Promise<T>((a) => (resolve = a))
  return { promise, resolve }
}
const tick = () => new Promise((r) => setTimeout(r))

beforeEach(() => {
  vi.clearAllMocks()
  loggedIn = true
  queryClient.clear()
  queryClient.setQueryData(keys.feed, { pages: [[{ ...original }]], pageParams: [1] })
  queryClient.setQueryData(keys.post('p'), { ...original })
})

describe('usePostActions', () => {
  it('updates every copy of the post before the server answers, and ignores double clicks', async () => {
    const reply = deferred<{ data: Partial<ReadingPostDto> }>()
    likePost.mockReturnValue(reply.promise)
    const { toggleLike } = usePostActions()
    const first = toggleLike(inFeed())
    await tick()
    expect(inFeed()).toMatchObject({ likes: 4, likedByMe: true })
    expect(inDetail()).toMatchObject({ likes: 4, likedByMe: true })
    await toggleLike(inFeed())
    expect(likePost).toHaveBeenCalledTimes(1)
    reply.resolve({ data: { likes: 9, likedByMe: true } })
    await first
    expect(inDetail()).toMatchObject({ likes: 9 })
  })

  it('saving while a like is still in flight is not lost', async () => {
    const reply = deferred<{ data: Partial<ReadingPostDto> }>()
    likePost.mockReturnValue(reply.promise)
    savePost.mockResolvedValue({})
    const { toggleLike, toggleSave } = usePostActions()
    const like = toggleLike(inFeed())
    await tick()
    await toggleSave(inFeed())
    expect(savePost).toHaveBeenCalledTimes(1)
    // 伺服器處理按讚時還沒看到收藏，不能蓋掉收藏狀態
    reply.resolve({ data: { likes: 4, likedByMe: true, savedByMe: false } })
    await like
    expect(inFeed()).toMatchObject({ likedByMe: true, savedByMe: true })
  })

  it('restores only its own fields when the request fails', async () => {
    likePost.mockRejectedValue(new Error('boom'))
    savePost.mockResolvedValue({})
    const { toggleLike, toggleSave } = usePostActions()
    await Promise.all([toggleLike(inFeed()), toggleSave(inFeed())])
    expect(inFeed()).toMatchObject({ likes: 3, likedByMe: false, savedByMe: true })
  })

  it('a refresh that started before the click cannot undo it', async () => {
    const refresh = deferred<ReadingPostDto>()
    let calls = 0
    const options = {
      queryKey: keys.post('p'),
      staleTime: 0,
      queryFn: () => (++calls === 1 ? refresh.promise : Promise.resolve({ ...original, likes: 4, likedByMe: true })),
    }
    void queryClient.fetchQuery(options).catch(() => undefined)
    likePost.mockResolvedValue({ data: { likes: 4, likedByMe: true } })
    await usePostActions().toggleLike(inDetail())
    refresh.resolve({ ...original }) // 按讚前的舊資料晚回來
    await tick()
    expect(inDetail()).toMatchObject({ likes: 4, likedByMe: true })
  })

  it('sends guests to the login page', async () => {
    loggedIn = false
    await usePostActions().toggleLike(inFeed())
    expect(push).toHaveBeenCalledWith('/login')
    expect(inFeed().likes).toBe(3)
  })

  it('patchPost leaves other posts alone', () => {
    patchPost('other', { likes: 100 })
    expect(inFeed().likes).toBe(3)
  })
})
