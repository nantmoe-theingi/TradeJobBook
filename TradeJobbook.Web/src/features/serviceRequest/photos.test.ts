import { describe, expect, it } from 'vitest'
import { MAX_PHOTOS, MAX_PHOTO_SIZE_BYTES, addPhotos, formatFileSize, photoTypeLabel } from './photos.ts'

function file(name: string, type: string, size = 1000, lastModified = 1): File {
  return new File([new Uint8Array(size)], name, { type, lastModified })
}

describe('addPhotos', () => {
  it('accepts JPEG, PNG, and HEIC photos', () => {
    const result = addPhotos([], [file('a.jpg', 'image/jpeg'), file('b.png', 'image/png'), file('c.heic', 'image/heic')])

    expect(result.photos.map((p) => p.name)).toEqual(['a.jpg', 'b.png', 'c.heic'])
    expect(result.rejections).toEqual([])
  })

  it('rejects unsupported types using the same wording as the API', () => {
    const result = addPhotos([], [file('document.pdf', 'application/pdf'), file('animation.gif', 'image/gif')])

    expect(result.photos).toEqual([])
    expect(result.rejections).toEqual([
      "Photo 'document.pdf' has an unsupported type. Only JPEG, PNG, and HEIC photos are allowed.",
      "Photo 'animation.gif' has an unsupported type. Only JPEG, PNG, and HEIC photos are allowed.",
    ])
  })

  it('rejects a photo over 10 MB but accepts one of exactly 10 MB', () => {
    const result = addPhotos([], [
      file('big.jpg', 'image/jpeg', MAX_PHOTO_SIZE_BYTES + 1),
      file('max.jpg', 'image/jpeg', MAX_PHOTO_SIZE_BYTES),
    ])

    expect(result.photos.map((p) => p.name)).toEqual(['max.jpg'])
    expect(result.rejections).toEqual(["Photo 'big.jpg' is larger than 10 MB."])
  })

  it('rejects an empty file', () => {
    expect(addPhotos([], [file('empty.jpg', 'image/jpeg', 0)]).rejections).toEqual(["Photo 'empty.jpg' is empty."])
  })

  it('stops at 10 photos and names each file that was not added', () => {
    const eight = Array.from({ length: 8 }, (_, i) => file(`p${i}.jpg`, 'image/jpeg', 100, i))
    const chosen = Array.from({ length: 4 }, (_, i) => file(`new${i}.jpg`, 'image/jpeg', 100, 100 + i))

    const result = addPhotos(eight, chosen)

    expect(result.photos).toHaveLength(MAX_PHOTOS)
    expect(result.photos.slice(8).map((p) => p.name)).toEqual(['new0.jpg', 'new1.jpg'])
    expect(result.rejections).toEqual([
      "A service request can have at most 10 photos. 'new2.jpg' was not added.",
      "A service request can have at most 10 photos. 'new3.jpg' was not added.",
    ])
  })

  it('rejects the same file chosen twice', () => {
    const result = addPhotos([file('a.jpg', 'image/jpeg')], [file('a.jpg', 'image/jpeg')])

    expect(result.photos).toHaveLength(1)
    expect(result.rejections).toEqual(["Photo 'a.jpg' is already selected."])
  })

  it('labels a .heic file with an empty browser type as image/heic', () => {
    const result = addPhotos([], [file('IMG_0001.HEIC', '')])

    expect(result.rejections).toEqual([])
    expect(result.photos[0].type).toBe('image/heic')
    expect(result.photos[0].name).toBe('IMG_0001.HEIC')
  })

  it('still rejects other files with an empty type', () => {
    expect(addPhotos([], [file('notes.txt', '')]).photos).toEqual([])
  })

  it('does not change the list it was given', () => {
    const current = [file('a.jpg', 'image/jpeg')]

    addPhotos(current, [file('b.jpg', 'image/jpeg')])

    expect(current).toHaveLength(1)
  })
})

describe('photoTypeLabel and formatFileSize', () => {
  it('labels photo types for display, ignoring case', () => {
    expect(photoTypeLabel(file('a', 'image/jpeg'))).toBe('JPEG')
    expect(photoTypeLabel(file('a', 'IMAGE/PNG'))).toBe('PNG')
    expect(photoTypeLabel(file('a', 'image/heic'))).toBe('HEIC')
    expect(photoTypeLabel(file('a', 'application/pdf'))).toBe('File')
  })

  it('formats sizes in KB below 1 MB and in MB above', () => {
    expect(formatFileSize(500)).toBe('1 KB')
    expect(formatFileSize(540 * 1024)).toBe('540 KB')
    expect(formatFileSize(2.34 * 1024 * 1024)).toBe('2.3 MB')
  })
})
