import { describe, expect, it } from 'vitest'
import { fitImage } from '../image'

describe('fitImage', () => {
  it('大圖等比例縮到長邊上限', () => {
    expect(fitImage(4000, 3000, 1200)).toEqual({ width: 1200, height: 900 })
    expect(fitImage(3000, 4000, 1200)).toEqual({ width: 900, height: 1200 })
  })
  it('小圖不放大；極細長的圖至少 1px', () => {
    expect(fitImage(300, 200, 1200)).toEqual({ width: 300, height: 200 })
    expect(fitImage(10000, 1, 1200)).toEqual({ width: 1200, height: 1 })
  })
})
