import { beforeEach, describe, expect, it, vi } from 'vitest'
import { effectScope } from 'vue'

const api = vi.hoisted(() => ({ addBookPhoto: vi.fn(), deleteBookPhoto: vi.fn() }))
vi.mock('@/services/secondReaderService', () => ({ secondReaderService: api }))
vi.mock('@/utils/image', () => ({
  BOOK_PHOTO: {},
  imageUrl: (id: string) => `/img/${id}`,
  shrinkImage: vi.fn(async (f: File) => {
    if (f.name === 'bad') throw new Error('bad')
    return new Blob([f.name])
  }),
}))

import { useBookPhotos } from '../useBookPhotos'

const file = (name: string) => new File(['x'], name)
const setup = () => effectScope().run(() => useBookPhotos())!

beforeEach(() => {
  vi.resetAllMocks()
  let n = 0
  URL.createObjectURL = vi.fn(() => `blob:${++n}`)
  URL.revokeObjectURL = vi.fn()
  let stored = 0
  api.addBookPhoto.mockImplementation(async () => ({ data: ['other', `new${++stored}`] }))
  api.deleteBookPhoto.mockResolvedValue({ data: [] })
})

describe('useBookPhotos', () => {
  it('加入與移除在儲存前不會送出', async () => {
    const e = setup()
    e.reset(['a', 'b'])
    e.remove(0)
    await e.add([file('1')])
    expect(e.photos.value.map((p) => p.url)).toEqual(['/img/b', 'blob:1'])
    expect(api.addBookPhoto).not.toHaveBeenCalled()
    expect(api.deleteBookPhoto).not.toHaveBeenCalled()

    await e.save('book')
    expect(api.deleteBookPhoto.mock.calls).toEqual([['book', 'a']])
    expect(api.addBookPhoto).toHaveBeenCalledTimes(1)
    expect(e.photos.value.map((p) => p.id)).toEqual(['b', 'new1'])
  })

  it('裁切後上傳裁切的內容；已上傳的照片不受影響', async () => {
    const e = setup()
    e.reset(['a'])
    await e.add([file('1')])
    const cropped = new Blob(['cropped'])
    e.replace(1, cropped)
    e.replace(0, cropped)
    expect(e.photos.value[0]).toEqual({ id: 'a', url: '/img/a' })
    expect(e.photos.value[1]!.source).toBeInstanceOf(File) // 原檔還在，可以再裁一次
    await e.save('book')
    expect(api.addBookPhoto.mock.calls).toEqual([['book', cropped]])
  })

  it('最多三張，多的略過', async () => {
    const e = setup()
    e.reset(['a', 'b'])
    await e.add([file('1'), file('2')])
    expect(e.photos.value).toHaveLength(3)
  })

  it('無法解讀的檔案丟出錯誤，前面的照片保留', async () => {
    const e = setup()
    await expect(e.add([file('1'), file('bad')])).rejects.toThrow()
    expect(e.photos.value).toHaveLength(1)
  })

  it('上傳中途失敗後重試，不會重複上傳已完成的', async () => {
    const e = setup()
    e.reset(['a'])
    e.remove(0)
    await e.add([file('1'), file('2')])
    api.addBookPhoto.mockResolvedValueOnce({ data: ['x1'] }).mockRejectedValueOnce(new Error('network'))
    await expect(e.save('book')).rejects.toThrow('network')
    await e.save('book')
    expect(api.addBookPhoto).toHaveBeenCalledTimes(3) // 成功、失敗、重試
    expect(api.deleteBookPhoto).toHaveBeenCalledTimes(1)
    expect(e.photos.value.every((p) => p.id && !p.blob)).toBe(true)
  })
})
