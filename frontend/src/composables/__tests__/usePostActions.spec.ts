import { beforeEach, describe, expect, it, vi } from 'vitest'
import { reactive } from 'vue'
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

import { usePostActions } from '../usePostActions'

const makePost = () => reactive({ id: 'p', likes: 3, likedByMe: false, savedByMe: false }) as unknown as ReadingPostDto
function deferred<T>() {
  let resolve!: (v: T) => void
  let reject!: (e: unknown) => void
  const promise = new Promise<T>((a, b) => { resolve = a; reject = b })
  return { promise, resolve, reject }
}
const tick = () => new Promise((r) => setTimeout(r))

beforeEach(() => {
  vi.clearAllMocks()
  loggedIn = true
})

describe('usePostActions', () => {
  it('updates the screen before the server answers, and ignores double clicks', async () => {
    const reply = deferred<{ data: Partial<ReadingPostDto> }>()
    likePost.mockReturnValue(reply.promise)
    const post = makePost()
    const { toggleLike } = usePostActions()
    const first = toggleLike(post)
    await tick()
    expect(post).toMatchObject({ likes: 4, likedByMe: true })
    expect(await toggleLike(post)).toBeNull()
    expect(likePost).toHaveBeenCalledTimes(1)
    reply.resolve({ data: { likes: 9, likedByMe: true } })
    expect(await first).toMatchObject({ likes: 9 })
  })

  it('saving while a like is still in flight is not lost', async () => {
    const reply = deferred<{ data: Partial<ReadingPostDto> }>()
    likePost.mockReturnValue(reply.promise)
    savePost.mockResolvedValue({})
    const post = makePost()
    const { toggleLike, toggleSave } = usePostActions()
    const like = toggleLike(post)
    await toggleSave(post)
    expect(savePost).toHaveBeenCalledTimes(1)
    // 伺服器處理按讚時還沒看到收藏，不能蓋掉收藏狀態
    reply.resolve({ data: { likes: 4, likedByMe: true, savedByMe: false } })
    expect(await like).toMatchObject({ likedByMe: true, savedByMe: true })
  })

  it('restores only its own fields when the request fails', async () => {
    likePost.mockRejectedValue(new Error('boom'))
    savePost.mockResolvedValue({})
    const post = makePost()
    const { toggleLike, toggleSave } = usePostActions()
    await Promise.all([toggleLike(post), toggleSave(post)])
    expect(post).toMatchObject({ likes: 3, likedByMe: false, savedByMe: true })
  })

  it('sends guests to the login page', async () => {
    loggedIn = false
    const post = makePost()
    expect(await usePostActions().toggleLike(post)).toBeNull()
    expect(push).toHaveBeenCalledWith('/login')
    expect(post.likes).toBe(3)
  })
})
