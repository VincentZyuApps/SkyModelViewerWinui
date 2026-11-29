import type { ClientKind, DirectoryHandleLike } from '../client/types'
import {
  cropIconRgba,
  parseAtlasRegions,
  parseBc4Ktx,
  parseOutfitRows,
  type AtlasRegion,
  type IconImage,
  type OutfitEntry,
} from './atlas'

export type IconSource = {
  assets: DirectoryHandleLike
  kind: ClientKind
}

export type IconLibrary = {
  kind: ClientKind
  entries: OutfitEntry[]
  regions: Map<string, AtlasRegion> | null
  message: string
  supports(icon: string): boolean
  render(icon: string, size?: number): Promise<IconImage | null>
}

const NETEASE_ICON_BASE = 'https://guangyi.vincentzyu233.cn/cbg-icon/'

export function fnv1a32(value: string): number {
  let hash = 2166136261
  for (const byte of new TextEncoder().encode(value)) {
    hash ^= byte
    hash = Math.imul(hash, 16777619) >>> 0
  }
  return hash >>> 0
}

export function neteaseIconUrl(icon: string): string {
  return `${NETEASE_ICON_BASE}${fnv1a32(icon)}.png`
}

async function readFile(assets: DirectoryHandleLike, path: string): Promise<File | undefined> {
  const parts = path.split('/').filter(Boolean)
  try {
    let directory = assets
    for (const part of parts.slice(0, -1)) directory = await directory.getDirectoryHandle(part)
    return await (await directory.getFileHandle(parts.at(-1)!)).getFile()
  } catch {
    return undefined
  }
}

export async function loadIconLibrary(source: IconSource): Promise<IconLibrary> {
  const defsFile = await readFile(source.assets, 'initial/Data/Resources/OutfitDefs.json')
  if (!defsFile) throw new Error('客户端中未找到 OutfitDefs.json')
  const entries = parseOutfitRows(JSON.parse(await defsFile.text()))

  if (source.kind === 'netease') {
    const imageCache = new Map<string, Promise<IconImage | null>>()
    const render = (icon: string, size = 96): Promise<IconImage | null> => {
      const key = `${icon}@${size}`
      const cached = imageCache.get(key)
      if (cached) return cached
      const loading = (async () => {
        try {
          const response = await fetch(neteaseIconUrl(icon), { cache: 'force-cache' })
          if (!response.ok) return null
          const bitmap = await createImageBitmap(await response.blob())
          try {
            const canvas = document.createElement('canvas')
            canvas.width = size
            canvas.height = size
            const context = canvas.getContext('2d')
            if (!context) return null
            context.imageSmoothingEnabled = true
            const scale = Math.min(size / bitmap.width, size / bitmap.height)
            const width = bitmap.width * scale
            const height = bitmap.height * scale
            context.drawImage(bitmap, (size - width) / 2, (size - height) / 2, width, height)
            const data = context.getImageData(0, 0, size, size).data
            return { width: size, height: size, rgba: new Uint8ClampedArray(data) }
          } finally {
            bitmap.close()
          }
        } catch {
          return null
        }
      })()
      imageCache.set(key, loading)
      return loading
    }
    return {
      kind: source.kind,
      entries,
      regions: null,
      message: `网易国服 · 共 ${entries.length.toLocaleString()} 个图标（网易 CBG 图标库）`,
      supports: (icon: string) => Boolean(icon),
      render,
    }
  }

  const luaFile = await readFile(source.assets, 'initial/Data/Resources/UIPackedAtlas.lua')
  const regions = luaFile ? parseAtlasRegions(await luaFile.text()) : new Map<string, AtlasRegion>()
  const usableRegions = regions.size ? regions : null
  const message = usableRegions
    ? `共 ${entries.filter((entry) => usableRegions.has(entry.icon)).length.toLocaleString()} 个可渲染图标`
    : '客户端中没有可用的 UIPackedAtlas.lua 图标映射。'

  const atlasCache = new Map<string, Promise<{ width: number; height: number; alpha: Uint8Array }>>()
  function loadAtlas(name: string) {
    const cached = atlasCache.get(name)
    if (cached) return cached
    const loading = (async () => {
      const file = await readFile(source.assets, `initial/Data/Images/Bin/BC/${name}.ktx`)
      if (!file) throw new Error(`缺少图标 atlas：${name}`)
      return parseBc4Ktx(await file.arrayBuffer())
    })()
    atlasCache.set(name, loading)
    return loading
  }

  async function render(icon: string, size = 96): Promise<IconImage | null> {
    const region = usableRegions?.get(icon)
    if (!region) return null
    try {
      const atlas = await loadAtlas(region.atlas)
      return cropIconRgba(atlas.alpha, atlas.width, atlas.height, region.uv, size)
    } catch {
      return null
    }
  }

  return {
    kind: source.kind,
    entries,
    regions: usableRegions,
    message,
    supports: (icon: string) => Boolean(usableRegions?.has(icon)),
    render,
  }
}
