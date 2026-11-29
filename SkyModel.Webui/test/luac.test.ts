import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { dirname, join } from 'node:path'
import { parseLuacRegions } from '../src/icons/luac'

const here = dirname(fileURLToPath(import.meta.url))

function loadFixture(name: string): ArrayBuffer {
  const path = join(here, 'fixtures', name)
  const buffer = readFileSync(path)
  return buffer.buffer.slice(buffer.byteOffset, buffer.byteOffset + buffer.byteLength)
}

describe('NetEase luac icon parsing', () => {
  it('parses both atlas encodings from a minimal chunk', () => {
    const regions = parseLuacRegions(loadFixture('minimal.luac'))
    expect(regions.size).toBe(2)
    expect(regions.get('UiTestIconA')).toEqual({
      atlas: 'UIPackedAtlas1',
      uv: [0, 0, 0.5, 0.5],
    })
    expect(regions.get('UiTestIconB')).toEqual({
      atlas: 'UIPackedAtlas2',
      uv: [0, 0, 1, 1],
    })
  })

  it('rejects non-Lua input', () => {
    const bytes = new Uint8Array([0, 1, 2, 3, 4, 5])
    expect(() => parseLuacRegions(bytes.buffer)).toThrow()
  })
})
