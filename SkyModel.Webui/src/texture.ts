import * as THREE from 'three'
import { decodeKtxInWorker } from './asset-tasks'
import type { DecodedKtx } from './asset-worker'
import { log } from './logger'
import type { ReportLoading } from './loading'

export { parseKtx, type KtxImage } from './texture-codec'

function withTimeout<T>(promise: Promise<T>, milliseconds: number, message: string) {
  let timer: number | undefined
  const timeout = new Promise<never>((_, reject) => {
    timer = window.setTimeout(() => reject(new Error(message)), milliseconds)
  })
  return Promise.race([promise, timeout]).finally(() => {
    if (timer !== undefined) window.clearTimeout(timer)
  })
}

function canvasTextureFromRgba(image: DecodedKtx) {
  const { rgba } = image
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

export async function textureFromFile(file: File, onProgress?: ReportLoading, signal?: AbortSignal): Promise<THREE.Texture> {
  const started = performance.now()
  log.debug('texture', 'load_begin', 'Loading texture file', { file: file.name, bytes: file.size, type: file.type || undefined })
  onProgress?.({ stage: 'ReadTexture' })
  if (!file.name.toLowerCase().endsWith('.ktx')) {
    onProgress?.({ stage: 'ProcessTexture' })
    const url = URL.createObjectURL(file)
    try { const texture = await new THREE.TextureLoader().loadAsync(url); texture.colorSpace = THREE.SRGBColorSpace; return texture } finally { URL.revokeObjectURL(url) }
  }
  const buffer = await withTimeout(file.arrayBuffer(), 15_000, '读取 KTX 贴图超时')
  onProgress?.({ stage: 'ProcessTexture' })
  const image = await decodeKtxInWorker(buffer, signal)
  if (signal?.aborted) throw new DOMException('纹理解码已取消', 'AbortError')
  const texture = canvasTextureFromRgba(image)
  log.info('texture', 'load_complete', 'Texture decoded into a canvas texture', { file: file.name, width: image.width, height: image.height, uploadPath: 'CanvasTexture', milliseconds: performance.now() - started })
  return texture
}
