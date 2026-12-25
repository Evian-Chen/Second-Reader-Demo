import { defineStore } from 'pinia'
import { ref } from 'vue'
import { createLocalDemoPost, initialDemoPosts } from '@/data/demoMocks'
import type { ReadingPostDto } from '@/api/types/secondReader'

/** 示範模式的貼文（只存在記憶體，重新整理就還原） */
export const useDemoDataStore = defineStore('demoData', () => {
  const posts = ref<ReadingPostDto[]>(initialDemoPosts.map((p) => ({ ...p })))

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

  return { posts, addPostFromComposer, toggleLike, toggleSave }
})
