import { describe, expect, it } from 'vitest'
import { clampView, cropOutputSize, cropScale, initialView, MAX_ZOOM, rotate, zoomTo } from '../crop'

const wide = { width: 2000, height: 1000, aspect: 1 }
const view = (v = {}) => ({ ...initialView(), ...v })

describe('裁切計算', () => {
  it('一開始剛好蓋滿：橫圖以高為準、直圖以寬為準', () => {
    expect(cropScale(wide, view())).toBeCloseTo(1 / 1000)
    expect(cropScale({ width: 1000, height: 2000, aspect: 1 }, view())).toBeCloseTo(1 / 1000)
    expect(cropScale({ width: 600, height: 800, aspect: 3 / 4 }, view())).toBeCloseTo(1 / 600)
  })
  it('位移不會露出空白：橫圖只能左右移', () => {
    const v = clampView(wide, view({ x: 9, y: 9 }))
    expect(v.x).toBeCloseTo(0.5)
    expect(v.y).toBeCloseTo(0)
    expect(clampView(wide, view({ x: -9 })).x).toBeCloseTo(-0.5)
  })
  it('縮放限制在 1 到上限，縮回來時位移跟著收回', () => {
    expect(zoomTo(wide, view(), 99).zoom).toBe(MAX_ZOOM)
    const zoomed = clampView(wide, view({ zoom: 2, x: 1.5, y: 0.5 }))
    expect(zoomed).toMatchObject({ x: 1.5, y: 0.5 })
    const back = zoomTo(wide, zoomed, 0)
    expect(back.zoom).toBe(1)
    expect(back.x).toBeCloseTo(0.5)
    expect(back.y).toBeCloseTo(0)
  })
  it('旋轉四次回到原狀', () => {
    const start = clampView(wide, view({ zoom: 2, x: 0.3, y: 0.2 }))
    let v = start
    for (let i = 0; i < 4; i++) v = rotate(wide, v)
    expect(v.turns).toBe(0)
    expect(v.x).toBeCloseTo(start.x)
    expect(v.y).toBeCloseTo(start.y)
  })
  it('輸出不超過上限，也不放大小圖', () => {
    expect(cropOutputSize(wide, view(), 256)).toEqual({ width: 256, height: 256 })
    expect(cropOutputSize({ width: 100, height: 80, aspect: 1 }, view(), 256)).toEqual({ width: 80, height: 80 })
    expect(cropOutputSize({ width: 3000, height: 4000, aspect: 3 / 4 }, view(), 1200)).toEqual({ width: 900, height: 1200 })
  })
})
