const KTX_MAGIC = [0xab, 0x4b, 0x54, 0x58, 0x20, 0x31, 0x31, 0xbb, 0x0d, 0x0a, 0x1a, 0x0a]

export type KtxImage = {
  width: number
  height: number
  internalFormat: number
  data: Uint8Array
  orientation?: string
  address?: string
  filter?: string
}

const formats = new Map<number, readonly ['rgba' | 'bc1' | 'bc3' | 'bc4' | 'bc7', boolean]>([
  [0x8058, ['rgba', false]], [0x8c43, ['rgba', true]],
  [0x83f0, ['bc1', false]], [0x83f1, ['bc1', false]], [0x8c4c, ['bc1', true]], [0x8c4d, ['bc1', true]],
  [0x83f3, ['bc3', false]], [0x8c4f, ['bc3', true]], [0x8dbb, ['bc4', false]],
  [0x8e8c, ['bc7', false]], [0x8e8d, ['bc7', true]],
])

export function ktxFormat(format: number) { return formats.get(format) }

export function parseKtx(buffer: ArrayBuffer): KtxImage {
  const bytes = new Uint8Array(buffer), view = new DataView(buffer)
  if (bytes.length < 68 || KTX_MAGIC.some((value, index) => bytes[index] !== value)) throw new Error('无效的 KTX1 文件')
  if (view.getUint32(12, true) !== 0x04030201) throw new Error('不支持的 KTX 字节序')
  const glType = view.getUint32(16, true), glFormat = view.getUint32(24, true), internalFormat = view.getUint32(28, true)
  const width = view.getUint32(36, true), height = view.getUint32(40, true)
  const depth = view.getUint32(44, true), arrays = view.getUint32(48, true), faces = view.getUint32(52, true)
  const keyValueBytes = view.getUint32(60, true)
  if (!width || !height || depth || arrays || faces !== 1) throw new Error('仅支持单层 2D KTX 纹理')
  const metadata = new Map<string, string>()
  let cursor = 64
  const keyValueEnd = cursor + keyValueBytes
  if (keyValueEnd > bytes.length) throw new Error('KTX metadata 越界')
  while (cursor + 4 <= keyValueEnd) {
    const size = view.getUint32(cursor, true); cursor += 4
    if (cursor + size > keyValueEnd) throw new Error('KTX metadata 条目越界')
    const payload = bytes.subarray(cursor, cursor + size), zero = payload.indexOf(0)
    if (zero >= 0) {
      const key = new TextDecoder().decode(payload.subarray(0, zero))
      if (key === 'KTXorientation' || key === 'KramAddress' || key === 'KramFilter') {
        metadata.set(key, new TextDecoder().decode(payload.subarray(zero + 1)).replace(/\0+$/, ''))
      }
    }
    cursor += size + ((4 - size % 4) % 4)
  }
  const imageSizeOffset = 64 + keyValueBytes
  if (imageSizeOffset + 4 > bytes.length) throw new Error('KTX 缺少 mip 数据')
  const imageSize = view.getUint32(imageSizeOffset, true), imageOffset = imageSizeOffset + 4
  if (imageOffset + imageSize > bytes.length) throw new Error('KTX mip 数据越界')
  if (ktxFormat(internalFormat)?.[0] === 'rgba' && (glType !== 0x1401 || glFormat !== 0x1908 || imageSize !== width * height * 4)) {
    throw new Error('RGBA8 KTX 参数不受支持')
  }
  return { width, height, internalFormat, data: bytes.slice(imageOffset, imageOffset + imageSize), orientation: metadata.get('KTXorientation'), address: metadata.get('KramAddress'), filter: metadata.get('KramFilter') }
}
