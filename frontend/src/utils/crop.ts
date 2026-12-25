/**
 * 裁切的計算。長度都以「裁切框的寬」為 1，所以預覽與輸出可以用同一份狀態、不同的像素大小畫出一樣的內容。
 */
export interface CropView {
  /** 1 = 剛好蓋滿裁切框 */
  zoom: number
  /** 圖片中心相對於裁切框中心的位移 */
  x: number
  y: number
  /** 順時針轉幾個 90 度 */
  turns: number
}
export const MAX_ZOOM = 4
export const initialView = (): CropView => ({ zoom: 1, x: 0, y: 0, turns: 0 })

export interface CropFrame {
  /** 原圖尺寸（px） */
  width: number
  height: number
  /** 裁切框的寬 / 高 */
  aspect: number
}

/** 原圖 1px 在裁切框座標中的長度 */
export function cropScale({ width, height, aspect }: CropFrame, { zoom, turns }: CropView) {
  const [w, h] = turns % 2 ? [height, width] : [width, height]
  return Math.max(1 / w, 1 / aspect / h) * zoom
}

/** 限制縮放與位移，圖片一定蓋滿裁切框，不會露出空白 */
export function clampView(frame: CropFrame, view: CropView): CropView {
  const zoom = Math.min(MAX_ZOOM, Math.max(1, view.zoom))
  const turns = ((view.turns % 4) + 4) % 4
  const scale = cropScale(frame, { ...view, zoom, turns })
  const [w, h] = turns % 2 ? [frame.height, frame.width] : [frame.width, frame.height]
  const limit = (value: number, max: number) => Math.min(Math.max(0, max), Math.max(-Math.max(0, max), value)) + 0
  return { zoom, turns, x: limit(view.x, (w * scale - 1) / 2), y: limit(view.y, (h * scale - 1 / frame.aspect) / 2) }
}

/** 以裁切框中心為準縮放 */
export function zoomTo(frame: CropFrame, view: CropView, zoom: number): CropView {
  const next = Math.min(MAX_ZOOM, Math.max(1, zoom))
  const ratio = next / view.zoom
  return clampView(frame, { ...view, zoom: next, x: view.x * ratio, y: view.y * ratio })
}

/** 順時針轉 90 度；目前看到的中心點不變 */
export const rotate = (frame: CropFrame, view: CropView): CropView => {
  const turned = { ...view, turns: view.turns + 1 }
  const ratio = cropScale(frame, turned) / cropScale(frame, view)
  return clampView(frame, { ...turned, x: -view.y * ratio, y: view.x * ratio })
}

/** 輸出尺寸：長邊不超過 size，也不放大超過原圖的解析度 */
export function cropOutputSize(frame: CropFrame, view: CropView, size: number) {
  const width = Math.max(1, Math.min(1 / cropScale(frame, view), size * Math.min(1, frame.aspect)))
  return { width: Math.round(width), height: Math.max(1, Math.round(width / frame.aspect)) }
}

/** 把裁切框內的內容畫滿整個 canvas（預覽與輸出共用） */
export function drawCrop(canvas: HTMLCanvasElement, image: ImageBitmap, frame: CropFrame, view: CropView) {
  const ctx = canvas.getContext('2d')
  if (!ctx) throw new Error('Canvas is not available')
  const scale = cropScale(frame, view) * canvas.width
  ctx.setTransform(1, 0, 0, 1, 0, 0)
  ctx.fillStyle = '#fff'
  ctx.fillRect(0, 0, canvas.width, canvas.height)
  ctx.imageSmoothingQuality = 'high'
  ctx.translate(canvas.width / 2 + view.x * canvas.width, canvas.height / 2 + view.y * canvas.width)
  ctx.rotate((view.turns * Math.PI) / 2)
  ctx.scale(scale, scale)
  ctx.drawImage(image, -image.width / 2, -image.height / 2)
}
