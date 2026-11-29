import { describe, expect, it } from 'vitest'
import { normalizeNeteasePath } from '../src/client/paths'
import {
  cropIconRgba,
  decodeBc4Alpha,
  parseAtlasRegions,
  parseBc4Ktx,
  parseLuaNumber,
  parseOutfitRows,
} from '../src/icons/atlas'
import { fnv1a32, neteaseIconUrl } from '../src/icons/library'

describe('icon atlas parsing', () => {
  it('parses ImageRegion entries with fractional UVs', () => {
    const text = `
      resource "ImageRegion" "UiTestIcon" {
        image = "UIPackedAtlas1",
        uv = { 1/2048, 2/2048, 3/2048, 4/2048 }
      }
    `
    const regions = parseAtlasRegions(text)
    expect(regions.get('UiTestIcon')).toEqual({
      atlas: 'UIPackedAtlas1',
      uv: [1 / 2048, 2 / 2048, 3 / 2048, 4 / 2048],
    })
  })

  it('parses Lua fraction and decimal numbers', () => {
    expect(parseLuaNumber('1/2048')).toBeCloseTo(1 / 2048)
    expect(parseLuaNumber('0.5')).toBe(0.5)
  })

  it('filters outfit rows without names or icons', () => {
    const rows = [
      { name: 'A', icon: 'UiA', type: 'wing', season: 'S1', mesh: 'Wing_A' },
      { name: '', icon: 'UiB', type: 'body' },
      { name: 'C', icon: '', type: 'body' },
      { name: 'A', icon: 'UiA2', type: 'wing' },
    ]
    expect(parseOutfitRows(rows)).toEqual([
      { name: 'A', icon: 'UiA', type: 'wing', season: 'S1', mesh: 'Wing_A' },
    ])
  })
})

describe('BC4 alpha atlas', () => {
  it('decodes a constant BC4 block', () => {
    const alpha = decodeBc4Alpha(new Uint8Array([255, 0, 0, 0, 0, 0, 0, 0]), 4, 4)
    expect([...alpha]).toEqual(new Array(16).fill(255))
  })

  it('decodes KTX1 BC4 headers', () => {
    const buffer = new ArrayBuffer(76)
    const bytes = new Uint8Array(buffer)
    const view = new DataView(buffer)
    bytes.set([0xab, 0x4b, 0x54, 0x58, 0x20, 0x31, 0x31, 0xbb, 0x0d, 0x0a, 0x1a, 0x0a])
    view.setUint32(28, 0x8dbb, true)
    view.setUint32(36, 4, true)
    view.setUint32(40, 4, true)
    view.setUint32(52, 1, true)
    view.setUint32(60, 0, true)
    view.setUint32(64, 8, true)
    bytes.set([255, 0, 0, 0, 0, 0, 0, 0], 68)
    expect(parseBc4Ktx(buffer).width).toBe(4)
    expect(parseBc4Ktx(buffer).alpha[0]).toBe(255)
  })

  it('crops and tints an icon', () => {
    const alpha = new Uint8Array(16).fill(128)
    const image = cropIconRgba(alpha, 4, 4, [0, 0, 1, 1], 2)
    expect(image.width).toBe(2)
    expect([...image.rgba.slice(0, 4)]).toEqual([255, 246, 216, 128])
  })
})

describe('NetEase paths', () => {
  it('moves Data entries under the initial package', () => {
    expect(normalizeNeteasePath('Data/Meshes/Bin/A.mesh')).toBe('initial/Data/Meshes/Bin/A.mesh')
    expect(normalizeNeteasePath('initial/Data/Resources/OutfitDefs.json')).toBe('initial/Data/Resources/OutfitDefs.json')
  })
})

describe('NetEase icon URLs', () => {
  it('hashes icon names with FNV-1a 32-bit', () => {
    expect(fnv1a32('UiOutfitBodyClassicDress')).toBe(3699852091)
    expect(fnv1a32('UiOutfitMaskAP10QuestGiver')).toBe(3164486327)
    expect(fnv1a32('UiOutfitPropReskinDundun')).toBe(1497589615)
  })

  it('builds the CBG icon URL', () => {
    expect(neteaseIconUrl('UiOutfitBodyClassicDress')).toBe('https://guangyi.vincentzyu233.cn/cbg-icon/3699852091.png')
  })
})
