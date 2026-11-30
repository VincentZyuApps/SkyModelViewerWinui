/// <reference lib="webworker" />
import { parseMesh } from './mesh'
import { parseKtx, type KtxImage } from './texture-codec'

export type AssetJob = { id: number; kind: 'mesh' | 'ktx'; bytes: ArrayBuffer; wasmPath: string }
export type DecodedKtx = Pick<KtxImage, 'width' | 'height' | 'orientation'> & { rgba: Uint8Array }
const scope = self as unknown as DedicatedWorkerGlobalScope
type Decoder = (data: Uint8Array, width: number, height: number) => ArrayLike<number> | null
type DecoderName = 'decode_bc1' | 'decode_bc3' | 'decode_bc4' | 'decode_bc7'
type DecoderModule = Record<DecoderName, Decoder>
let wasmReady: Promise<DecoderModule> | undefined

function loadDecoder(wasmPath: string) {
  // The package's convenience wrapper checks window.document. Its Emscripten
  // module also supports workers, so load the locally shipped factory directly.
  const moduleUrl = wasmPath.replace(/\/$/, '') + '/texture2ddecoder.js'
  wasmReady ??= import(/* @vite-ignore */ moduleUrl)
    .then(({ default: createModule }: { default: () => Promise<DecoderModule> }) => createModule())
    .catch(error => { wasmReady = undefined; throw error })
  return wasmReady
}

async function decodeKtx(bytes: ArrayBuffer, wasmPath: string): Promise<DecodedKtx> {
  const image = parseKtx(bytes)
  const { width, height, orientation, internalFormat: format } = image
  if (format === 0x8058) return { width, height, orientation, rgba: image.data }
  const decoder: DecoderName | undefined = format === 0x83f0 || format === 0x83f1 ? 'decode_bc1'
    : format === 0x83f3 ? 'decode_bc3' : format === 0x8dbb ? 'decode_bc4'
      : format === 0x8e8c || format === 0x8e8d ? 'decode_bc7' : undefined
  if (!decoder) throw new Error('不支持的 KTX 格式 0x' + format.toString(16))
  const module = await loadDecoder(wasmPath)
  const decoded = module[decoder](image.data, width, height)
  if (!decoded || decoded.length !== width * height * 4) throw new Error('WASM 纹理解码失败')
  const rgba = new Uint8Array(decoded)
  for (let index = 0; index < rgba.length; index += 4) {
    const blue = rgba[index]
    rgba[index] = rgba[index + 2]
    rgba[index + 2] = blue
  }
  return { width, height, orientation, rgba }
}

scope.onmessage = async ({ data }: MessageEvent<AssetJob>) => {
  const { id, kind, bytes, wasmPath } = data
  try {
    if (kind === 'mesh') {
      const value = parseMesh(bytes)
      scope.postMessage({ id, value }, [value.positions.buffer, value.uvs.buffer, value.indices.buffer])
    } else {
      const value = await decodeKtx(bytes, wasmPath)
      scope.postMessage({ id, value }, [value.rgba.buffer])
    }
  } catch (error) {
    scope.postMessage({ id, error: error instanceof Error ? error.message : String(error) })
  }
}
