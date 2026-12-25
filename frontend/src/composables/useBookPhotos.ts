import { onScopeDispose, ref } from 'vue'
import { secondReaderService } from '@/services/secondReaderService'
import { BOOK_PHOTO, imageUrl, shrinkImage } from '@/utils/image'

/** 與後端 ImageRepository.MaxPhotosPerBook 一致 */
export const MAX_BOOK_PHOTOS = 3

export interface BookPhoto {
  url: string
  /** 已經在伺服器上的照片 */
  id?: string
  /** 還沒上傳的照片 */
  blob?: Blob
  /** 使用者選的原始檔，重新裁切時從原圖開始 */
  source?: Blob
}

/** 書況照片的編輯狀態：加入與移除先留在畫面上，呼叫 `save` 才真正送出，所以取消不會改到任何東西 */
export function useBookPhotos() {
  const photos = ref<BookPhoto[]>([])
  let removedIds: string[] = []

  const release = (p: BookPhoto) => {
    if (p.blob) URL.revokeObjectURL(p.url)
  }
  function reset(ids: string[] = []) {
    photos.value.forEach(release)
    photos.value = ids.map((id) => ({ id, url: imageUrl(id) }))
    removedIds = []
  }
  onScopeDispose(reset)

  /** 加入照片，超過上限的略過；有檔案無法解讀時丟出錯誤（之前的照片仍會加入） */
  async function add(files: Iterable<File>) {
    for (const file of files) {
      if (photos.value.length >= MAX_BOOK_PHOTOS) return
      const blob = await shrinkImage(file, BOOK_PHOTO)
      photos.value.push({ blob, source: file, url: URL.createObjectURL(blob) })
    }
  }

  function remove(index: number) {
    const [photo] = photos.value.splice(index, 1)
    if (!photo) return
    if (photo.id) removedIds.push(photo.id)
    release(photo)
  }

  /** 換成裁切後的內容；只有還沒上傳的照片可以 */
  function replace(index: number, blob: Blob) {
    const photo = photos.value[index]
    if (!photo?.blob) return
    release(photo)
    photo.blob = blob
    photo.url = URL.createObjectURL(blob)
  }

  /** 送出變更。中途失敗後可以再呼叫一次，已完成的不會重做。 */
  async function save(userBookId: string) {
    while (removedIds.length) {
      await secondReaderService.deleteBookPhoto(userBookId, removedIds[0]!)
      removedIds.shift()
    }
    // 依序上傳：順序就是顯示順序，第一張是封面
    for (const photo of photos.value) {
      if (!photo.blob) continue
      const { data } = await secondReaderService.addBookPhoto(userBookId, photo.blob)
      photo.id = data[data.length - 1]
      release(photo)
      photo.url = imageUrl(photo.id!)
      photo.blob = undefined
      photo.source = undefined
    }
  }

  return { photos, reset, add, remove, replace, save }
}
