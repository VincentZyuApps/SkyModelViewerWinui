import type { ObjectMaterial } from './object'

type Response = { id: number; result?: ObjectMaterial; error?: string }

export class ObjectScanner {
  private readonly worker = new Worker(new URL('./worker.ts', import.meta.url), { type: 'module' })
  private readonly pending = new Map<number, { resolve: (value: ObjectMaterial | undefined) => void; reject: (reason: Error) => void }>()
  private sequence = 0

  constructor(shaderNames: string[]) {
    this.worker.onmessage = (event: MessageEvent<Response>) => {
      const request = this.pending.get(event.data.id)
      if (!request) return
      this.pending.delete(event.data.id)
      if (event.data.error) request.reject(new Error(event.data.error))
      else request.resolve(event.data.result)
    }
    this.worker.onerror = (event) => {
      const error = new Error(event.message || '对象材质 Worker 运行失败')
      for (const request of this.pending.values()) request.reject(error)
      this.pending.clear()
    }
    this.worker.postMessage({ type: 'init', shaderNames })
  }

  scan(buffer: ArrayBuffer, meshName: string) {
    const id = ++this.sequence
    return new Promise<ObjectMaterial | undefined>((resolve, reject) => {
      this.pending.set(id, { resolve, reject })
      this.worker.postMessage({ type: 'scan', id, buffer, meshName }, [buffer])
    })
  }

  dispose() {
    this.worker.terminate()
    const error = new DOMException('材质扫描已取消', 'AbortError')
    for (const request of this.pending.values()) request.reject(error)
    this.pending.clear()
  }
}
