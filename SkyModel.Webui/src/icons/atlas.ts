export type AtlasRegion = {
  atlas: string
  uv: [number, number, number, number]
}

export type OutfitEntry = {
  name: string
  icon: string
  type: string
  season: string
  mesh: string
}

export type IconImage = {
  width: number
  height: number
  rgba: Uint8ClampedArray
}

const KTX_MAGIC = [0xab, 0x4b, 0x54, 0x58, 0x20, 0x31, 0x31, 0xbb, 0x0d, 0x0a, 0x1a, 0x0a]
export const WARM_TINT: readonly [number, number, number] = [255, 246, 216]

export function parseLuaNumber(value: string): number {
  const text = value.trim()
  if (text.includes('/')) {
    const [left, right] = text.split('/', 2)
    return Number(left) / Number(right)
  }
  return Number(text)
}

export function parseAtlasRegions(text: string): Map<string, AtlasRegion> {
  const regions = new Map<string, AtlasRegion>()
  const pattern = /resource\s+"ImageRegion"\s+"([^"]+)"\s*\{[^}]*?image\s*=\s*"([^"]+)"\s*,\s*uv\s*=\s*\{([^}]+)\}/g
  for (const match of text.matchAll(pattern)) {
    const values = match[3].split(',').map(parseLuaNumber)
    if (values.length !== 4 || values.some((value) => !Number.isFinite(value))) continue
    regions.set(match[1], { atlas: match[2], uv: values as [number, number, number, number] })
  }
  return regions
}

export function parseOutfitRows(rows: unknown): OutfitEntry[] {
  if (!Array.isArray(rows)) return []
  const entries: OutfitEntry[] = []
  const seen = new Set<string>()
  for (const row of rows) {
    if (!row || typeof row !== 'object') continue
    const record = row as Record<string, unknown>
    const name = typeof record.name === 'string' ? record.name.trim() : ''
    const icon = typeof record.icon === 'string' ? record.icon.trim() : ''
    if (!name || !icon || seen.has(name)) continue
    seen.add(name)
    entries.push({
      name,
      icon,
      type: typeof record.type === 'string' ? record.type : '',
      season: typeof record.season === 'string' ? record.season : '',
      mesh: typeof record.mesh === 'string' ? record.mesh : '',
    })
  }
  return entries
}

function bc4Values(a0: number, a1: number): number[] {
  if (a0 > a1) {
    return [
      a0,
      a1,
      Math.floor((6 * a0 + a1) / 7),
      Math.floor((5 * a0 + 2 * a1) / 7),
      Math.floor((4 * a0 + 3 * a1) / 7),
      Math.floor((3 * a0 + 4 * a1) / 7),
      Math.floor((2 * a0 + 5 * a1) / 7),
      Math.floor((a0 + 6 * a1) / 7),
    ]
  }
  return [
    a0,
    a1,
    Math.floor((4 * a0 + a1) / 5),
    Math.floor((3 * a0 + 2 * a1) / 5),
    Math.floor((2 * a0 + 3 * a1) / 5),
    Math.floor((a0 + 4 * a1) / 5),
    0,
    255,
  ]
}

/** Decode the BC4 (ATI1) alpha blocks used by the Sky UI atlas. */
export function decodeBc4Alpha(data: Uint8Array, width: number, height: number): Uint8Array {
  const blocksX = Math.ceil(width / 4)
  const blocksY = Math.ceil(height / 4)
  const output = new Uint8Array(width * height)
  let offset = 0
  for (let by = 0; by < blocksY; by += 1) {
    for (let bx = 0; bx < blocksX; bx += 1) {
      if (offset + 8 > data.length) throw new Error('BC4 数据不完整')
      const a0 = data[offset]
      const a1 = data[offset + 1]
      const values = bc4Values(a0, a1)
      let low = (data[offset + 2] | (data[offset + 3] << 8) | (data[offset + 4] << 16) | (data[offset + 5] << 24)) >>> 0
      let high = data[offset + 6] | (data[offset + 7] << 8)
      offset += 8
      for (let py = 0; py < 4; py += 1) {
        const y = by * 4 + py
        if (y >= height) {
          low = 0
          high = 0
          continue
        }
        for (let px = 0; px < 4; px += 1) {
          const index = low & 7
          low = ((low >>> 3) | ((high & 7) << 29)) >>> 0
          high >>>= 3
          const x = bx * 4 + px
          if (x < width) output[y * width + x] = values[index]
        }
      }
    }
  }
  return output
}

export function parseBc4Ktx(buffer: ArrayBuffer): { width: number; height: number; alpha: Uint8Array } {
  const bytes = new Uint8Array(buffer)
  if (bytes.length < 68 || KTX_MAGIC.some((value, index) => bytes[index] !== value)) throw new Error('不是 KTX1 文件')
  const view = new DataView(buffer)
  const internalFormat = view.getUint32(28, true)
  if (internalFormat !== 0x8dbb) throw new Error(`不支持的图标 atlas 格式 0x${internalFormat.toString(16)}`)
  const width = view.getUint32(36, true)
  const height = view.getUint32(40, true)
  const depth = view.getUint32(44, true)
  const arrays = view.getUint32(48, true)
  const faces = view.getUint32(52, true)
  if (!width || !height || depth || arrays || faces !== 1) throw new Error('仅支持单层 2D 图标 atlas')
  const keyValueBytes = view.getUint32(60, true)
  const imageSizeOffset = 64 + keyValueBytes
  if (imageSizeOffset + 4 > bytes.length) throw new Error('KTX 缺少 mip 数据')
  const imageSize = view.getUint32(imageSizeOffset, true)
  const imageOffset = imageSizeOffset + 4
  if (imageOffset + imageSize > bytes.length) throw new Error('KTX mip 数据越界')
  return { width, height, alpha: decodeBc4Alpha(bytes.subarray(imageOffset, imageOffset + imageSize), width, height) }
}

/** Crop a UV rect from a BC4 alpha atlas, then tint it like the Sky item icons. */
export function cropIconRgba(
  alpha: Uint8Array,
  atlasWidth: number,
  atlasHeight: number,
  uv: readonly number[],
  size: number,
  tint: readonly [number, number, number] = WARM_TINT,
): IconImage {
  const x0 = Math.max(0, Math.min(atlasWidth - 1, Math.round(uv[0] * atlasWidth)))
  const y0 = Math.max(0, Math.min(atlasHeight - 1, Math.round(uv[1] * atlasHeight)))
  const x1 = Math.max(x0 + 1, Math.min(atlasWidth, Math.round(uv[2] * atlasWidth)))
  const y1 = Math.max(y0 + 1, Math.min(atlasHeight, Math.round(uv[3] * atlasHeight)))
  const sourceWidth = x1 - x0
  const sourceHeight = y1 - y0
  const out = new Uint8ClampedArray(size * size * 4)
  for (let y = 0; y < size; y += 1) {
    const sourceY = y0 + Math.min(sourceHeight - 1, Math.floor((y / size) * sourceHeight))
    for (let x = 0; x < size; x += 1) {
      const sourceX = x0 + Math.min(sourceWidth - 1, Math.floor((x / size) * sourceWidth))
      const value = alpha[sourceY * atlasWidth + sourceX]
      const target = (y * size + x) * 4
      out[target] = tint[0]
      out[target + 1] = tint[1]
      out[target + 2] = tint[2]
      out[target + 3] = value
    }
  }
  return { width: size, height: size, rgba: out }
}
