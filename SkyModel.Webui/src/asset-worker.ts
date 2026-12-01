/// <reference lib="webworker" />
import { parseMesh } from './mesh'
import { ktxFormat, parseKtx, type KtxImage } from './texture-codec'

export type AssetJob = { id: number; kind: 'mesh' | 'ktx'; bytes: ArrayBuffer; wasmPath: string }
export type DecodedKtx = Omit<KtxImage, 'data'> & { rgba: Uint8Array; srgb: boolean }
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
  const { data, ...metadata } = image
  const { width, height, internalFormat } = metadata
  const format = ktxFormat(internalFormat)
  if (!format) throw new Error('不支持的 KTX 格式 0x' + internalFormat.toString(16))
  const [encoding, srgb] = format
  if (encoding === 'rgba') return { ...metadata, srgb, rgba: data }
  const module = await loadDecoder(wasmPath)
  const decoded = module[`decode_${encoding}`](data, width, height)
  if (!decoded || decoded.length !== width * height * 4) throw new Error('WASM 纹理解码失败')
  const rgba = new Uint8Array(decoded)
  for (let index = 0; index < rgba.length; index += 4) {
    const blue = rgba[index]
    rgba[index] = rgba[index + 2]
    rgba[index + 2] = blue
    if (encoding === 'bc4') rgba[index + 1] = rgba[index + 2] = rgba[index]!
  }
  return { ...metadata, srgb, rgba }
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
