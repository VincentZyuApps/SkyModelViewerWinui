import { describe, expect, it } from 'vitest'
import { comparisonViewports } from '../src/viewport'

describe('comparisonViewports', () => {
  it('fills a horizontal canvas exactly in left-to-right order', () => {
    expect(comparisonViewports(100, 61, 'triple-x')).toEqual([
      { x: 0, y: 0, width: 33, height: 61 },
      { x: 33, y: 0, width: 33, height: 61 },
      { x: 66, y: 0, width: 34, height: 61 },
    ])
  })

  it('fills a vertical canvas exactly in top-to-bottom scene order', () => {
    expect(comparisonViewports(61, 100, 'triple-y')).toEqual([
      { x: 0, y: 66, width: 61, height: 34 },
      { x: 0, y: 33, width: 61, height: 33 },
      { x: 0, y: 0, width: 61, height: 33 },
    ])
  })
})
