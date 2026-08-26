import * as THREE from 'three'
import { decode_bc1, decode_bc3, decode_bc4, decode_bc7, initialize } from 'texture2ddecoder-wasm'
import { log } from './logger'

const KTX_MAGIC = [0xab, 0x4b, 0x54, 0x58, 0x20, 0x31, 0x31, 0xbb, 0x0d, 0x0a, 0x1a, 0x0a]
let wasmReady: Promise<void> | undefined

export type KtxImage = {
  width: number
  height: number
  internalFormat: number
  data: Uint8Array
  orientation?: string
}

export function parseKtx(buffer: ArrayBuffer): KtxImage {
  const bytes = new Uint8Array(buffer), view = new DataView(buffer)
  if (bytes.length < 68 || KTX_MAGIC.some((value, index) => bytes[index] !== value)) throw new Error('无效的 KTX1 文件')
  if (view.getUint32(12, true) !== 0x04030201) throw new Error('不支持的 KTX 字节序')
  const glType = view.getUint32(16, true), glFormat = view.getUint32(24, true), internalFormat = view.getUint32(28, true)
  const width = view.getUint32(36, true), height = view.getUint32(40, true)
  const depth = view.getUint32(44, true), arrays = view.getUint32(48, true), faces = view.getUint32(52, true)
  const keyValueBytes = view.getUint32(60, true)
  if (!width || !height || depth || arrays || faces !== 1) throw new Error('仅支持单层 2D KTX 纹理')
  let cursor = 64, orientation: string | undefined
  const keyValueEnd = cursor + keyValueBytes
  if (keyValueEnd > bytes.length) throw new Error('KTX metadata 越界')
  while (cursor + 4 <= keyValueEnd) {
    const size = view.getUint32(cursor, true); cursor += 4
    if (cursor + size > keyValueEnd) throw new Error('KTX metadata 条目越界')
    const payload = bytes.subarray(cursor, cursor + size), zero = payload.indexOf(0)
    if (zero >= 0) {
      const key = new TextDecoder().decode(payload.subarray(0, zero))
      if (key === 'KTXorientation') orientation = new TextDecoder().decode(payload.subarray(zero + 1)).replace(/\0+$/, '')
    }
    cursor += size + ((4 - size % 4) % 4)
  }
  const imageSizeOffset = 64 + keyValueBytes
  if (imageSizeOffset + 4 > bytes.length) throw new Error('KTX 缺少 mip 数据')
  const imageSize = view.getUint32(imageSizeOffset, true), imageOffset = imageSizeOffset + 4
  if (imageOffset + imageSize > bytes.length) throw new Error('KTX mip 数据越界')
  if (internalFormat === 0x8058 && (glType !== 0x1401 || glFormat !== 0x1908)) throw new Error('RGBA8 KTX 参数不受支持')
  return { width, height, internalFormat, data: bytes.slice(imageOffset, imageOffset + imageSize), orientation }
}

function bgraToRgba(input: Uint8Array) {
  const output = input.slice()
  for (let i = 0; i + 3 < output.length; i += 4) { const blue = output[i]; output[i] = output[i + 2]; output[i + 2] = blue }
  return output
}

async function decode(image: KtxImage) {
  if (image.internalFormat === 0x8058) return image.data
  wasmReady ??= initialize({ wasmPath: '/__texture-decoder-wasm' })
  await wasmReady
  const decoder = image.internalFormat === 0x83f0 || image.internalFormat === 0x83f1 ? decode_bc1
    : image.internalFormat === 0x83f3 ? decode_bc3
      : image.internalFormat === 0x8dbb ? decode_bc4
        : image.internalFormat === 0x8e8c || image.internalFormat === 0x8e8d ? decode_bc7
          : undefined
  if (!decoder) throw new Error(`不支持的 KTX 格式 0x${image.internalFormat.toString(16)}`)
  const decoded = await decoder(image.data, image.width, image.height)
  if (!decoded || decoded.length !== image.width * image.height * 4) throw new Error('WASM 纹理解码失败')
  return bgraToRgba(decoded)
}

export async function textureFromFile(file: File): Promise<THREE.Texture> {
  const started = performance.now()
  if (!file.name.toLowerCase().endsWith('.ktx')) {
    const url = URL.createObjectURL(file)
    try { const texture = await new THREE.TextureLoader().loadAsync(url); texture.colorSpace = THREE.SRGBColorSpace; return texture } finally { URL.revokeObjectURL(url) }
  }
  const image = parseKtx(await file.arrayBuffer())
  log.debug('texture', 'ktx_header', 'KTX header parsed', { file: file.name, bytes: file.size, width: image.width, height: image.height, internalFormat: `0x${image.internalFormat.toString(16)}`, orientation: image.orientation })
  const rgba = await decode(image)
  const texture = new THREE.DataTexture(rgba, image.width, image.height, THREE.RGBAFormat, THREE.UnsignedByteType)
  texture.colorSpace = THREE.SRGBColorSpace
  texture.wrapS = texture.wrapT = THREE.RepeatWrapping
  texture.magFilter = texture.minFilter = THREE.NearestFilter
  texture.generateMipmaps = false
  texture.flipY = image.orientation?.includes('T=d') ?? true
  texture.needsUpdate = true
  log.info('texture', 'decode_complete', 'Texture decoded in software', { file: file.name, width: image.width, height: image.height, milliseconds: performance.now() - started })
  return texture
}
