import { describe, expect, it } from 'vitest'
import { fitImage } from '../image'

describe('fitImage', () => {
  it('大圖等比例縮到長邊上限', () => {
    expect(fitImage(4000, 3000, { size: 1200 })).toEqual({ sx: 0, sy: 0, sw: 4000, sh: 3000, width: 1200, height: 900 })
    expect(fitImage(3000, 4000, { size: 1200 })).toMatchObject({ width: 900, height: 1200 })
  })
  it('小圖不放大', () => {
    expect(fitImage(300, 200, { size: 1200 })).toMatchObject({ width: 300, height: 200 })
  })
  it('頭像取置中的正方形', () => {
    expect(fitImage(1000, 600, { size: 256, square: true })).toEqual({ sx: 200, sy: 0, sw: 600, sh: 600, width: 256, height: 256 })
  })
  it('極細長的圖至少 1px', () => {
    expect(fitImage(10000, 1, { size: 1200 })).toMatchObject({ width: 1200, height: 1 })
  })
})
