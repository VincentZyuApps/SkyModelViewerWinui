import * as THREE from 'three'
import { decode_bc1, decode_bc3, decode_bc4, decode_bc7, initialize } from 'texture2ddecoder-wasm'
import { log } from './logger'
import { parseKtx, type KtxImage } from './texture-codec'
import { msg, type Message } from './i18n'

export { parseKtx, type KtxImage }

export type TextureLoadProgress = (message: Message) => void

let wasmReady: Promise<void> | undefined

function withTimeout<T>(promise: Promise<T>, milliseconds: number, message: string) {
  let timer: number | undefined
  const timeout = new Promise<never>((_, reject) => {
    timer = window.setTimeout(() => reject(new Error(message)), milliseconds)
  })
  return Promise.race([promise, timeout]).finally(() => {
    if (timer !== undefined) window.clearTimeout(timer)
  })
}

function bgraToRgba(input: Uint8Array) {
  const output = input.slice()
  for (let index = 0; index + 3 < output.length; index += 4) {
    const blue = output[index]
    output[index] = output[index + 2]
    output[index + 2] = blue
  }
  return output
}

async function decode(image: KtxImage, onProgress?: TextureLoadProgress, signal?: AbortSignal) {
  if (image.internalFormat === 0x8058) return image.data
  onProgress?.(msg('web.decoderLoading'))
  if (!wasmReady) {
    log.debug('texture', 'decoder_initialize_begin', 'Initializing the texture decoder')
    const wasmPath = import.meta.env.DEV ? '/__texture-decoder-wasm' : `${import.meta.env.BASE_URL}wasm`
    wasmReady = initialize({ wasmPath }).then(() => {
      log.debug('texture', 'decoder_initialize_complete', 'Texture decoder initialized')
    })
  }
  await wasmReady
  if (signal?.aborted) throw new DOMException('纹理解码已取消', 'AbortError')
  const decoder = image.internalFormat === 0x83f0 || image.internalFormat === 0x83f1 ? decode_bc1
    : image.internalFormat === 0x83f3 ? decode_bc3
      : image.internalFormat === 0x8dbb ? decode_bc4
        : image.internalFormat === 0x8e8c || image.internalFormat === 0x8e8d ? decode_bc7
          : undefined
  if (!decoder) throw new Error(`不支持的 KTX 格式 0x${image.internalFormat.toString(16)}`)
  const format = image.internalFormat === 0x83f0 || image.internalFormat === 0x83f1 ? 'BC1'
    : image.internalFormat === 0x83f3 ? 'BC3'
      : image.internalFormat === 0x8dbb ? 'BC4'
        : 'BC7'
  onProgress?.(msg('web.textureDecoding', { format, width: image.width, height: image.height }))
  const decodeStarted = performance.now()
  log.debug('texture', 'decode_begin', 'Starting software texture decode', { format, width: image.width, height: image.height, compressedBytes: image.data.byteLength })
  const decoded = await decoder(image.data, image.width, image.height)
  if (!decoded || decoded.length !== image.width * image.height * 4) throw new Error('WASM 纹理解码失败')
  if (signal?.aborted) throw new DOMException('纹理解码已取消', 'AbortError')
  const rgba = bgraToRgba(decoded)
  log.debug('texture', 'decode_complete', 'Software texture decode completed', { format, rgbaBytes: rgba.byteLength, milliseconds: performance.now() - decodeStarted })
  return rgba
}

function canvasTextureFromRgba(rgba: Uint8Array, image: KtxImage) {
  const started = performance.now()
  log.debug('texture', 'canvas_upload_prepare_begin', 'Copying decoded pixels into a canvas', { width: image.width, height: image.height, rgbaBytes: rgba.byteLength })
  const canvas = document.createElement('canvas')
  canvas.width = image.width
  canvas.height = image.height
  const context = canvas.getContext('2d', { alpha: true })
  if (!context) throw new Error('浏览器无法创建 2D Canvas 纹理')
  const pixels = new Uint8ClampedArray(rgba.byteLength)
  pixels.set(rgba)
  context.putImageData(new ImageData(pixels, image.width, image.height), 0, 0)
  log.debug('texture', 'canvas_upload_prepare_complete', 'Decoded pixels copied into a canvas', { milliseconds: performance.now() - started })

  const texture = new THREE.CanvasTexture(canvas)
  texture.name = 'Sky decoded KTX canvas texture'
  texture.colorSpace = THREE.SRGBColorSpace
  texture.wrapS = texture.wrapT = THREE.RepeatWrapping
  texture.magFilter = texture.minFilter = THREE.NearestFilter
  texture.generateMipmaps = false
  texture.flipY = image.orientation?.includes('T=d') ?? true
  texture.needsUpdate = true
  return texture
}

export async function textureFromFile(file: File, onProgress?: TextureLoadProgress, signal?: AbortSignal): Promise<THREE.Texture> {
  const started = performance.now()
  log.debug('texture', 'load_begin', 'Loading texture file', { file: file.name, bytes: file.size, type: file.type || undefined })
  if (!file.name.toLowerCase().endsWith('.ktx')) {
    onProgress?.(msg('shared.readingTexture'))
    const url = URL.createObjectURL(file)
    try { const texture = await new THREE.TextureLoader().loadAsync(url); texture.colorSpace = THREE.SRGBColorSpace; return texture } finally { URL.revokeObjectURL(url) }
  }
  onProgress?.(msg('shared.readingTexture'))
  const buffer = await withTimeout(file.arrayBuffer(), 15_000, '读取 KTX 贴图超时')
  onProgress?.(msg('web.ktxHeader'))
  const image = parseKtx(buffer)
  log.debug('texture', 'ktx_header', 'KTX header parsed', { file: file.name, bytes: file.size, width: image.width, height: image.height, internalFormat: `0x${image.internalFormat.toString(16)}`, orientation: image.orientation })
  const rgba = await decode(image, onProgress, signal)
  if (signal?.aborted) throw new DOMException('纹理解码已取消', 'AbortError')
  onProgress?.(msg('web.canvasTexture', { width: image.width, height: image.height }))
  const texture = canvasTextureFromRgba(rgba, image)
  log.info('texture', 'load_complete', 'Texture decoded into a canvas texture', { file: file.name, width: image.width, height: image.height, uploadPath: 'CanvasTexture', milliseconds: performance.now() - started })
  return texture
}
