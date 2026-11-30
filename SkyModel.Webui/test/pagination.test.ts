import { describe, expect, it } from 'vitest'
import { pageSequence, pageWindow } from '../src/pagination'

describe('pagination', () => {
  it('covers all results in 100-item windows without overlap', () => {
    const entries = Array.from({ length: 201 }, (_, index) => index)
    const windows = [1, 2, 3].map((page) => pageWindow(entries.length, 100, page))
    const pages = windows.map(({ start, end }) => entries.slice(start, end))

    expect(pages.map((page) => page.length)).toEqual([100, 100, 1])
    expect(pages.flat()).toEqual(entries)
    expect(pageWindow(200, 100, 3)).toEqual({ page: 2, pages: 2, start: 100, end: 200 })
  })

  it('clamps the page when a filter reduces the result count', () => {
    expect(pageWindow(17, 100, 5)).toEqual({ page: 1, pages: 1, start: 0, end: 17 })
    expect(pageWindow(0, 100, 5)).toEqual({ page: 1, pages: 0, start: 0, end: 0 })
  })

  it('keeps the first, last and neighboring page shortcuts', () => {
    expect(pageSequence(2, 3)).toEqual([1, 2, 3])
    expect(pageSequence(1, 10)).toEqual([1, 2, 3, '…', 10])
    expect(pageSequence(5, 10)).toEqual([1, '…', 4, 5, 6, '…', 10])
    expect(pageSequence(10, 10)).toEqual([1, '…', 7, 8, 9, 10])
  })
})
