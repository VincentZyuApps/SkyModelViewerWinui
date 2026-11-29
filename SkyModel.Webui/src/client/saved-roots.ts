import type { ClientKind } from './types'

export const ROOT_KEYS: Record<ClientKind, string> = {
  steam: 'sky-root:steam',
  netease: 'sky-root:netease',
}

export const LAST_CLIENT_KEY = 'sky-last-client'

export type SavedRoots = Partial<Record<ClientKind, FileSystemDirectoryHandle>>

export function isClientKind(value: unknown): value is ClientKind {
  return value === 'steam' || value === 'netease'
}

/** A: use the last client; if there is no last client, auto-load only when exactly one exists. */
export function pickAutoLoad(
  roots: SavedRoots,
  last: ClientKind | undefined,
  enabled: boolean,
): ClientKind | undefined {
  if (!enabled) return undefined
  if (last && roots[last]) return last
  const available = (Object.keys(ROOT_KEYS) as ClientKind[]).filter((kind) => roots[kind])
  return available.length === 1 ? available[0] : undefined
}
