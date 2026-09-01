/// <reference lib="webworker" />
import { findObjectMaterial } from './object'

type Input =
  | { type: 'init'; shaderNames: string[] }
  | { type: 'scan'; id: number; buffer: ArrayBuffer; meshName: string }
const scope = self as unknown as DedicatedWorkerGlobalScope
let shaderNames: string[] = []

scope.onmessage = (event: MessageEvent<Input>) => {
  if (event.data.type === 'init') { shaderNames = event.data.shaderNames; return }
  try {
    scope.postMessage({ id: event.data.id, result: findObjectMaterial(event.data.buffer, event.data.meshName, shaderNames) })
  } catch (error) {
    scope.postMessage({ id: event.data.id, error: error instanceof Error ? error.message : String(error) })
  }
}
