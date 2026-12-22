import { defineStore } from 'pinia'
import { ref } from 'vue'
import { createLocalDemoPost, initialDemoPosts, buildInitialDemoCommentMaps, demoSavedPosts } from '@/data/demoMocks'
import type { CommentDto, ReadingPostDto } from '@/api/types/secondReader'

const initialCommentMaps = buildInitialDemoCommentMaps()

export const useDemoDataStore = defineStore('demoData', () => {
  const savedIds = new Set(demoSavedPosts.map((s) => s.post.id))
  const posts = ref<ReadingPostDto[]>(initialDemoPosts.map((p) => ({ ...p, savedByMe: savedIds.has(p.id) })))
  const demoPostRoots = ref<Record<string, CommentDto[]>>({ ...initialCommentMaps.roots })
  const demoPostReplies = ref<Record<string, CommentDto[]>>({ ...initialCommentMaps.replies })

  function addPostFromComposer(title: string, content: string, rating: number, book: ReadingPostDto['book'] = null) {
    posts.value = [{ ...createLocalDemoPost({ title, content, rating }), book }, ...posts.value]
  }

  /** 回傳更新後的貼文（新物件，讓畫面跟著更新） */
  function patchPost(postId: string, patch: (p: ReadingPostDto) => Partial<ReadingPostDto>) {
    const i = posts.value.findIndex((x) => x.id === postId)
    if (i < 0) return null
    const next = { ...posts.value[i]!, ...patch(posts.value[i]!) }
    posts.value[i] = next
    return next
  }

  const toggleLike = (postId: string) =>
    patchPost(postId, (p) => ({ likedByMe: !p.likedByMe, likes: Math.max(0, p.likes + (p.likedByMe ? -1 : 1)) }))

  const toggleSave = (postId: string) => patchPost(postId, (p) => ({ savedByMe: !p.savedByMe }))

  function incrementCommentCount(postId: string) {
    const p = posts.value.find((x) => x.id === postId)
    if (p) p.commentCount += 1
  }

  return {
    posts,
    demoPostRoots,
    demoPostReplies,
    addPostFromComposer,
    toggleLike,
    toggleSave,
    incrementCommentCount,
  }
})
