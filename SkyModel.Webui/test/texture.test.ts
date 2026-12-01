import { describe, expect, it } from 'vitest'
import { parseKtx } from '../src/texture'
import { ktxFormat } from '../src/texture-codec'

function rgbaKtx() {
  const metadataText = new TextEncoder().encode('KTXorientation\0S=r,T=d\0')
  const paddedMetadata = Math.ceil(metadataText.length / 4) * 4
  const buffer = new ArrayBuffer(64 + 4 + paddedMetadata + 4 + 4)
  const bytes = new Uint8Array(buffer), view = new DataView(buffer)
  bytes.set([0xab, 0x4b, 0x54, 0x58, 0x20, 0x31, 0x31, 0xbb, 0x0d, 0x0a, 0x1a, 0x0a])
  view.setUint32(12, 0x04030201, true)
  view.setUint32(16, 0x1401, true); view.setUint32(20, 1, true); view.setUint32(24, 0x1908, true); view.setUint32(28, 0x8058, true); view.setUint32(32, 0x1908, true)
  view.setUint32(36, 1, true); view.setUint32(40, 1, true); view.setUint32(52, 1, true); view.setUint32(56, 1, true); view.setUint32(60, 4 + paddedMetadata, true)
  view.setUint32(64, metadataText.length, true); bytes.set(metadataText, 68)
  const imageSizeOffset = 68 + paddedMetadata
  view.setUint32(imageSizeOffset, 4, true); bytes.set([10, 20, 30, 255], imageSizeOffset + 4)
  return buffer
}

describe('parseKtx', () => {
  it('parses RGBA8 dimensions, orientation, and payload', () => {
    const image = parseKtx(rgbaKtx())
    expect(image).toMatchObject({ width: 1, height: 1, internalFormat: 0x8058, orientation: 'S=r,T=d' })
    expect([...image.data]).toEqual([10, 20, 30, 255])
  })

  it('rejects truncated image data', () => {
    expect(() => parseKtx(rgbaKtx().slice(0, -1))).toThrow('越界')
  })

  it('recognizes sRGB RGBA8 without reinterpreting its bytes', () => {
    const buffer = rgbaKtx()
    new DataView(buffer).setUint32(28, 0x8c43, true)
    const image = parseKtx(buffer)
    expect(ktxFormat(image.internalFormat)).toEqual(['rgba', true])
    expect([...image.data]).toEqual([10, 20, 30, 255])
  })

  it.each([
    [0x8058, 'rgba', false], [0x83f1, 'bc1', false], [0x8c4d, 'bc1', true],
    [0x83f3, 'bc3', false], [0x8c4f, 'bc3', true], [0x8dbb, 'bc4', false],
    [0x8e8c, 'bc7', false], [0x8e8d, 'bc7', true],
  ])('classifies KTX format %i', (format, encoding, srgb) => {
    expect(ktxFormat(format)).toEqual([encoding, srgb])
  })
})
