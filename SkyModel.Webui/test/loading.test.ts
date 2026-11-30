import { afterEach, describe, expect, it, vi } from 'vitest'
import { LoadingView, progressValues, showDelay, stageText, updateInterval } from '../src/loading'
import { setLocale } from '../src/i18n'

afterEach(() => { vi.useRealTimers(); setLocale('zh-CN') })

describe('shared loading feedback', () => {
  it('uses actual counters, but never invents a denominator', () => {
    expect(progressValues({ stage: 'ScanFiles', done: 13 })).toEqual({ count: 13 })
    expect(progressValues({ stage: 'IndexModels', done: 0, total: 0 })).toEqual({ count: 0 })
    expect(progressValues({ stage: 'IndexModels', done: -3, total: 8 }).percent).toBe(0)
    expect(progressValues({ stage: 'IndexModels', done: 9, total: 8 }).percent).toBe(100)
    expect(progressValues({ stage: 'ScanMaterial', done: 1, total: 8 }).percent).toBe(13)
  })

  it('formats the same progress in the currently selected locale', () => {
    const progress = { stage: 'ScanPak', done: 500, total: 1000, item: 'meshes.pak' } as const
    setLocale('en-US')
    expect(stageText(progress)).toBe('Indexing PAK entries: meshes.pak · 500 / 1,000 (50%)')
    setLocale('zh-TW')
    expect(stageText(progress)).toContain('索引 PAK 項目：meshes.pak')
  })

  it('never flashes a quick operation or shows an obsolete report', () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'performance'] })
    const paint = vi.fn()
    const view = new LoadingView(paint)
    const first = view.begin('shared.indexing', { stage: 'ScanFiles' })
    vi.advanceTimersByTime(showDelay - 1)
    view.end(first)
    vi.runAllTimers()
    expect(paint.mock.calls.every(([state]) => state === undefined)).toBe(true)
    const second = view.begin('shared.indexing', { stage: 'DetectClient' })
    view.report(first, { stage: 'ScanFiles', done: 900 })
    view.end(first)
    vi.advanceTimersByTime(showDelay)
    expect(paint).toHaveBeenLastCalledWith(expect.objectContaining({ id: second, progress: { stage: 'DetectClient' } }))
  })

  it('coalesces same-phase work, but paints a changed phase immediately', () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'performance'] })
    const paint = vi.fn()
    const view = new LoadingView(paint)
    const id = view.begin('shared.indexing', { stage: 'ScanFiles', done: 0 })
    vi.advanceTimersByTime(showDelay)
    paint.mockClear()
    view.report(id, { stage: 'ScanFiles', done: 1 })
    view.report(id, { stage: 'ScanFiles', done: 2 })
    expect(paint).not.toHaveBeenCalled()
    vi.advanceTimersByTime(updateInterval)
    expect(paint).toHaveBeenCalledTimes(1)
    expect(paint).toHaveBeenLastCalledWith(expect.objectContaining({ progress: { stage: 'ScanFiles', done: 2 } }))
    view.report(id, { stage: 'IndexModels', done: 0, total: 2 })
    expect(paint).toHaveBeenCalledTimes(2)
    expect(paint).toHaveBeenLastCalledWith(expect.objectContaining({ progress: { stage: 'IndexModels', done: 0, total: 2 } }))
  })
})
