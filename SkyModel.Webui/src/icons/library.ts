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
import { loadDefinitions } from '../client/definitions'
import { decodeKtxInWorker } from '../asset-tasks'
import { parseLuacRegions } from './luac'
import { yieldToPaint, type ReportLoading } from '../loading'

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

export async function loadIconLibrary(source: IconSource, progress?: ReportLoading): Promise<IconLibrary> {
  progress?.({ stage: 'ReadOutfits' })
  const entries = parseOutfitRows(await loadDefinitions(source.kind, 'OutfitDefs',
    async name => {
      const file = await readFile(source.assets, 'initial/Data/Resources/' + name)
      if (!file && name === 'OutfitDefs.json') throw new Error('客户端中未找到 OutfitDefs.json')
      return file
    }))

  progress?.({ stage: 'ParseAtlas' })
  if (progress) await yieldToPaint()
  if (source.kind === 'netease') {
    // Prefer the local client: parse UIPackedAtlas.lua.luac + BC4 atlas.
    // Fall back to the remote CBG icon library only if the local assets are
    // unavailable, so the viewer keeps working without network access.
    const atlasCache = new Map<string, Promise<{ width: number; height: number; alpha: Uint8Array }>>()
    function loadAtlas(name: string) {
      const cached = atlasCache.get(name)
      if (cached) return cached
      const loading = (async () => {
        const file = await readFile(source.assets, `initial/Data/Images/Bin/BC/${name}.ktx`)
        if (!file) throw new Error(`缺少图标 atlas：${name}`)
        const bytes = await file.arrayBuffer()
        const format = bytes.byteLength >= 32 ? new DataView(bytes).getUint32(28, true) : 0
        if (name === 'UIPackedAtlasNeteaseYunMusic1' && (format === 0x8e8c || format === 0x8e8d)) {
          // This monochrome atlas stores coverage in RGB, not its opaque alpha channel.
          const { width, height, rgba } = await decodeKtxInWorker(bytes)
          const alpha = new Uint8Array(width * height)
          for (let i = 0; i < alpha.length; i++) alpha[i] = rgba[i * 4]
          return { width, height, alpha }
        }
        return parseBc4Ktx(bytes)
      })()
      atlasCache.set(name, loading)
      return loading
    }

    const regions = new Map<string, AtlasRegion>()
    for (const table of ['UIPackedAtlas', 'UIPackedAtlasNetease']) {
      const file = await readFile(source.assets, `initial/Data/Resources/${table}.lua.luac`)
      if (!file) continue
      try {
        for (const [key, region] of parseLuacRegions(await file.arrayBuffer())) regions.set(key, region)
      } catch { /* A missing or invalid bank must not hide the other bank. */ }
    }
    // Some outfit rows use UIOutfit… instead of UiOutfit… . Keep original public keys.
    const folded = new Map([...regions].map(([key, region]) => [key.toLowerCase(), region]))
    for (const { icon } of entries) {
      const match = folded.get(icon.toLowerCase())
      if (match && !regions.has(icon)) regions.set(icon, match)
    }
    const usableRegions = regions.size ? regions : null
    const renderable = usableRegions ? entries.filter((entry) => usableRegions.has(entry.icon)).length : 0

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

    // Remote CBG fallback, used only when local luac parsing failed.
    const imageCache = new Map<string, Promise<IconImage | null>>()
    function renderRemote(icon: string, size = 96): Promise<IconImage | null> {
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

    const message = usableRegions
      ? `网易国服 · 共 ${entries.length.toLocaleString()} 个图标（本地 ${renderable.toLocaleString()} 个可渲染）`
      : '网易国服 · 本地图标解析失败，回退到网易 CBG 图标库'

    return {
      kind: source.kind,
      entries,
      regions: usableRegions,
      message,
      supports: (icon: string) => (usableRegions ? usableRegions.has(icon) : Boolean(icon)),
      render: usableRegions ? render : renderRemote,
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
