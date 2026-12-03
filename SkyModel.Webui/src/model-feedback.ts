import { msg, type Message } from './i18n'

export type TextureOutcome =
  | { kind: 'notRequested' | 'reading' | 'cancelled' }
  | { kind: 'ready'; format: string; width: number; height: number }
  | { kind: 'fallback'; reason: Message }

export function modelLoadFeedback(name: string, outcome: TextureOutcome) {
  if (outcome.kind === 'cancelled' || outcome.kind === 'reading') return
  const detail = outcome.kind === 'ready' ? textureDimensions(outcome)
    : outcome.kind === 'fallback' ? msg('shared.textureFallbackReason', { reason: outcome.reason }) : undefined
  return {
    message: detail ? msg('shared.loadedModelDetail', { name, detail }) : msg('shared.loaded', { name }),
    severity: outcome.kind === 'fallback' ? 'warning' as const : 'success' as const,
  }
}

export function textureDimensions(texture: { format: string; width: number; height: number }) {
  return `${texture.format} ${texture.width}×${texture.height}`
}

export function textureSummary(outcome: TextureOutcome): Message {
  switch (outcome.kind) {
    case 'ready': return textureDimensions(outcome)
    case 'fallback': return msg('shared.textureFallback')
    case 'reading': return msg('shared.readingTexture')
    default: return msg('shared.textureNotRequested')
  }
}

export type TextureFailure = 'textureNoMaterial' | 'textureFileMissing' | 'textureReadFailed' | 'textureDecodeFailed'
export class TextureLoadError extends Error {
  readonly key: TextureFailure
  readonly detail: string
  constructor(key: TextureFailure, detail = '') {
    super(detail || key)
    this.key = key
    this.detail = detail
  }
}

export function errorText(error: unknown) { return error instanceof Error ? error.message : String(error) }
