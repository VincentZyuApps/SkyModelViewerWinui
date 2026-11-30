import type { AssetJob, DecodedKtx } from './asset-worker'
import type { MeshData } from './mesh'

type Result = MeshData | DecodedKtx
type Reply = { id: number; value: Result } | { id: number; error: string }
let worker: Worker | undefined
let sequence = 0
const pending = new Map<number, { finish(reply: Reply): void; fail(error: unknown): void }>()

function getWorker() {
  if (worker) return worker
  const instance = new Worker(new URL('./asset-worker.ts', import.meta.url), { type: 'module' })
  worker = instance
  instance.onmessage = ({ data }: MessageEvent<Reply>) => pending.get(data.id)?.finish(data)
  const fail = (error: Error) => {
    if (worker !== instance) return
    worker = undefined
    instance.terminate()
    for (const item of pending.values()) item.fail(error)
  }
  instance.onerror = error => fail(new Error(error.message || 'Asset worker failed'))
  instance.onmessageerror = () => fail(new Error('Invalid asset worker response'))
  return instance
}

function run<T extends Result>(kind: AssetJob['kind'], bytes: ArrayBuffer, signal?: AbortSignal): Promise<T> {
  return new Promise<T>((resolve, reject) => {
    const id = ++sequence
    function cleanup() { pending.delete(id); signal?.removeEventListener('abort', abort) }
    function fail(error: unknown) { cleanup(); reject(error) }
    function abort() { fail(new DOMException('Asset loading cancelled', 'AbortError')) }
    if (signal?.aborted) { abort(); return }
    pending.set(id, { fail, finish(reply) {
      cleanup()
      if ('error' in reply) reject(new Error(reply.error))
      else resolve(reply.value as T)
    } })
    signal?.addEventListener('abort', abort, { once: true })
    try {
      const path = import.meta.env.DEV ? '/__texture-decoder-wasm' : import.meta.env.BASE_URL + 'wasm'
      const job: AssetJob = { id, kind, bytes, wasmPath: new URL(path, document.baseURI).href }
      getWorker().postMessage(job, [bytes])
    } catch (error) { fail(error) }
  })
}

export const parseMeshInWorker = (bytes: ArrayBuffer) => run<MeshData>('mesh', bytes)
export const decodeKtxInWorker = (bytes: ArrayBuffer, signal?: AbortSignal) => run<DecodedKtx>('ktx', bytes, signal)
