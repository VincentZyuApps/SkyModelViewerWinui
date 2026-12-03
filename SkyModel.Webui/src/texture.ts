import * as THREE from 'three'
import { decodeKtxInWorker } from './asset-tasks'
import type { DecodedKtx } from './asset-worker'
import { log } from './logger'
import { ktxFormat } from './texture-codec'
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

function textureFromRgba(image: DecodedKtx, defaultFlip: boolean) {
  // Upload decoded bytes directly: a 2D canvas can premultiply/round RGB underneath alpha.
  const texture = new THREE.DataTexture(image.rgba, image.width, image.height)
  texture.name = 'Sky decoded KTX texture'
  texture.colorSpace = image.srgb ? THREE.SRGBColorSpace : THREE.LinearSRGBColorSpace
  texture.wrapS = texture.wrapT = (image.address === undefined || /rep/i.test(image.address)) ? THREE.RepeatWrapping : THREE.ClampToEdgeWrapping
  texture.magFilter = texture.minFilter = (image.filter === undefined || /lin/i.test(image.filter)) ? THREE.LinearFilter : THREE.NearestFilter
  texture.generateMipmaps = false
  texture.flipY = image.orientation === undefined ? defaultFlip : /T=d/i.test(image.orientation)
  texture.needsUpdate = true
  return texture
}

export type TextureDescription = { format: string; width: number; height: number }

export async function textureFromFile(file: File, onProgress?: ReportLoading, signal?: AbortSignal, defaultFlip = true): Promise<THREE.Texture> {
  return (await textureWithDescription(file, onProgress, signal, defaultFlip)).texture
}

export async function textureWithDescription(file: File, onProgress?: ReportLoading, signal?: AbortSignal, defaultFlip = true): Promise<{ texture: THREE.Texture; description: TextureDescription }> {
  const started = performance.now()
  log.debug('texture', 'load_begin', 'Loading texture file', { file: file.name, bytes: file.size, type: file.type || undefined })
  onProgress?.({ stage: 'ReadTexture' })
  if (!file.name.toLowerCase().endsWith('.ktx')) {
    onProgress?.({ stage: 'ProcessTexture' })
    const url = URL.createObjectURL(file)
    try { const texture = await new THREE.TextureLoader().loadAsync(url); texture.colorSpace = THREE.SRGBColorSpace; return { texture, description: { format: 'RGBA8 sRGB', width: texture.image.width, height: texture.image.height } } } finally { URL.revokeObjectURL(url) }
  }
  const buffer = await withTimeout(file.arrayBuffer(), 15_000, '读取 KTX 贴图超时')
  onProgress?.({ stage: 'ProcessTexture' })
  const image = await decodeKtxInWorker(buffer, signal)
  if (signal?.aborted) throw new DOMException('纹理解码已取消', 'AbortError')
  const texture = textureFromRgba(image, defaultFlip)
  const encoding = ktxFormat(image.internalFormat)?.[0]
  const description = { format: `${encoding === 'rgba' ? 'RGBA8' : encoding?.toUpperCase() ?? 'KTX'}${image.srgb ? ' sRGB' : ''}`, width: image.width, height: image.height }
  log.info('texture', 'load_complete', 'Texture decoded for direct upload', { file: file.name, width: image.width, height: image.height, internalFormat: image.internalFormat.toString(16), srgb: image.srgb, flipV: texture.flipY, milliseconds: performance.now() - started })
  return { texture, description }
}
