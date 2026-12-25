/** 後端圖片的網址；同一個 id 的內容不會變，瀏覽器會長期快取 */
export const imageUrl = (id: string) => `${import.meta.env.VITE_API_BASE_URL ?? ''}/api/images/${id}`

export interface ShrinkOptions {
  /** 長邊上限（px） */
  size: number
  /** 希望的檔案大小；超過會逐步降低品質 */
  targetBytes: number
}
export const BOOK_PHOTO: ShrinkOptions = { size: 1200, targetBytes: 200 * 1024 }
export const AVATAR: ShrinkOptions = { size: 256, targetBytes: 40 * 1024 }

/** 等比例縮小到長邊不超過 size；小圖不放大 */
export function fitImage(width: number, height: number, size: number) {
  const scale = Math.min(1, size / Math.max(width, height))
  return { width: Math.max(1, Math.round(width * scale)), height: Math.max(1, Math.round(height * scale)) }
}

/** 解讀圖片並套用拍攝方向；無法解讀時丟出錯誤 */
export const decodeImage = (file: Blob) => createImageBitmap(file, { imageOrientation: 'from-image' })

/** 轉成 JPEG，檔案太大時逐步降低品質 */
export async function encodeJpeg(canvas: HTMLCanvasElement, targetBytes: number): Promise<Blob> {
  let blob: Blob | null = null
  for (const quality of [0.82, 0.7, 0.55, 0.4]) {
    blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', quality))
    if (blob && blob.size <= targetBytes) break
  }
  if (!blob) throw new Error('Image encoding failed')
  return blob
}

/**
 * 上傳前在瀏覽器縮小並轉成 JPEG：手機照片常有好幾 MB，縮小後上傳快、也不佔資料庫空間。
 * 重新編碼也會去掉照片裡的拍攝地點等資訊。無法解讀的檔案會丟出錯誤。
 */
export async function shrinkImage(file: Blob, { size, targetBytes }: ShrinkOptions): Promise<Blob> {
  const bitmap = await decodeImage(file)
  try {
    const canvas = document.createElement('canvas')
    Object.assign(canvas, fitImage(bitmap.width, bitmap.height, size))
    const ctx = canvas.getContext('2d')
    if (!ctx) throw new Error('Canvas is not available')
    ctx.fillStyle = '#fff' // JPEG 沒有透明，透明處補白
    ctx.fillRect(0, 0, canvas.width, canvas.height)
    ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
    return await encodeJpeg(canvas, targetBytes)
  } finally {
    bitmap.close()
  }
}
