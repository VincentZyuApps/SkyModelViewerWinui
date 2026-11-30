import type { DirectoryHandleLike, ClientKind } from '../client/types'
import type { ReportLoading } from '../loading'
import type { MeshEntry } from '../material'
import type { OutfitEntry } from './atlas'
import { loadIconLibrary, type IconLibrary, type IconSource } from './library'

export type MeshIconIndex = {
  library: IconLibrary
  lookup(stem: string): OutfitEntry | undefined
}

const VARIANT_SUFFIX = /_(StripAnim|CompOcc|ZipPos|ZipUvs|StripNorm|StripUv13|NoOcc|NoCollision).*$/i
const canvasCache = new Map<string, Promise<HTMLCanvasElement | null>>()
let cachedAssets: DirectoryHandleLike | undefined
let cachedKind: ClientKind | undefined
let cachedIndex: Promise<MeshIconIndex> | undefined

export function normalizeMeshName(value: string): string {
  return value
    .replace(/\.mesh$/i, '')
    .replace(VARIANT_SUFFIX, '')
    .replace(/_\d+$/, '')
    .toLowerCase()
}

function entryKeys(entry: OutfitEntry): string[] {
  const names = [entry.name, entry.mesh, `CharSkyKid_${entry.mesh}`]
  const keys = new Set<string>()
  for (const name of names) {
    for (const key of [name.toLowerCase(), normalizeMeshName(name)]) {
      if (key) keys.add(key)
    }
  }
  return [...keys]
}

export function getMeshIconIndex(source: IconSource, progress?: ReportLoading): Promise<MeshIconIndex> {
  if (cachedIndex && cachedAssets === source.assets && cachedKind === source.kind) return cachedIndex
  cachedAssets = source.assets
  cachedKind = source.kind
  cachedIndex = (async () => {
    const library = await loadIconLibrary(source, progress)
    const lookup = new Map<string, OutfitEntry>()
    for (const entry of library.entries) {
      for (const key of entryKeys(entry)) {
        if (!lookup.has(key)) lookup.set(key, entry)
      }
    }
    return {
      library,
      lookup: (stem: string) => {
        const full = stem.replace(/\.mesh$/i, '').toLowerCase()
        return lookup.get(full) ?? lookup.get(normalizeMeshName(stem))
      },
    }
  })()
  return cachedIndex
}

export function renderMeshIcon(index: MeshIconIndex, icon: string, size = 40): Promise<HTMLCanvasElement | null> {
  const key = `${icon}@${size}`
  const cached = canvasCache.get(key)
  if (cached) return cached
  const loading = (async () => {
    const image = await index.library.render(icon, size)
    if (!image) return null
    const canvas = document.createElement('canvas')
    canvas.width = image.width
    canvas.height = image.height
    const context = canvas.getContext('2d')
    if (!context) return null
    context.putImageData(new ImageData(new Uint8ClampedArray(image.rgba), image.width, image.height), 0, 0)
    return canvas
  })()
  canvasCache.set(key, loading)
  return loading
}

export function resetMeshIconCache(): void {
  cachedAssets = undefined
  cachedKind = undefined
  cachedIndex = undefined
  canvasCache.clear()
}

export function findMeshEntry(entries: MeshEntry[], entry: OutfitEntry): MeshEntry | undefined {
  const keys = new Set(entryKeys(entry))
  for (const mesh of entries) {
    const stem = mesh.path.split('/').at(-1)!
    if (keys.has(stem.replace(/\.mesh$/i, '').toLowerCase()) || keys.has(normalizeMeshName(stem))) return mesh
  }
  return undefined
}
