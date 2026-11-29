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
  render(icon: string, size?: number): Promise<IconImage | null>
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

  const luaFile = await readFile(source.assets, 'initial/Data/Resources/UIPackedAtlas.lua')
  const regions = luaFile ? parseAtlasRegions(await luaFile.text()) : new Map<string, AtlasRegion>()
  const usableRegions = regions.size ? regions : null
  const message = usableRegions
    ? `共 ${entries.filter((entry) => usableRegions.has(entry.icon)).length.toLocaleString()} 个可渲染图标`
    : source.kind === 'netease'
      ? '网易国服的图标映射保存在 Lua 5.2 字节码中（UIPackedAtlas.lua.luac），当前版本暂未解析；国服客户端加载已可用，本地图标将在后续版本补齐。'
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

  return { kind: source.kind, entries, regions: usableRegions, message, render }
}
