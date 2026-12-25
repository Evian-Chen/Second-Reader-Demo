/** 後端圖片的網址；同一個 id 的內容不會變，瀏覽器會長期快取 */
export const imageUrl = (id: string) => `${import.meta.env.VITE_API_BASE_URL ?? ''}/api/images/${id}`

export interface ShrinkOptions {
  /** 長邊上限（px）；square 時為邊長 */
  size: number
  /** 裁成置中的正方形（頭像） */
  square?: boolean
  /** 希望的檔案大小；超過會逐步降低品質 */
  targetBytes: number
}
export const BOOK_PHOTO: ShrinkOptions = { size: 1200, targetBytes: 200 * 1024 }
export const AVATAR: ShrinkOptions = { size: 256, square: true, targetBytes: 40 * 1024 }

/** 計算要從原圖擷取的範圍與輸出尺寸；小圖不放大 */
export function fitImage(width: number, height: number, { size, square }: Pick<ShrinkOptions, 'size' | 'square'>) {
  const sw = square ? Math.min(width, height) : width
  const sh = square ? sw : height
  const scale = Math.min(1, size / Math.max(sw, sh))
  return {
    sx: Math.round((width - sw) / 2),
    sy: Math.round((height - sh) / 2),
    sw,
    sh,
    width: Math.max(1, Math.round(sw * scale)),
    height: Math.max(1, Math.round(sh * scale)),
  }
}

/**
 * 上傳前在瀏覽器縮小並轉成 JPEG：手機照片常有好幾 MB，縮小後上傳快、也不佔資料庫空間。
 * 重新編碼也會去掉照片裡的拍攝地點等資訊。無法解讀的檔案會丟出錯誤。
 */
export async function shrinkImage(file: Blob, options: ShrinkOptions): Promise<Blob> {
  const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' })
  try {
    const f = fitImage(bitmap.width, bitmap.height, options)
    const canvas = document.createElement('canvas')
    canvas.width = f.width
    canvas.height = f.height
    const ctx = canvas.getContext('2d')
    if (!ctx) throw new Error('Canvas is not available')
    ctx.fillStyle = '#fff' // JPEG 沒有透明，透明處補白
    ctx.fillRect(0, 0, f.width, f.height)
    ctx.drawImage(bitmap, f.sx, f.sy, f.sw, f.sh, 0, 0, f.width, f.height)

    let blob: Blob | null = null
    for (const quality of [0.82, 0.7, 0.55, 0.4]) {
      blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', quality))
      if (blob && blob.size <= options.targetBytes) break
    }
    if (!blob) throw new Error('Image encoding failed')
    return blob
  } finally {
    bitmap.close()
  }
}
