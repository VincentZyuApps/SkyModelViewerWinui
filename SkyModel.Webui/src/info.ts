import type { ClientKind, PakLocation } from './client/types'

export function assetDisplayPath(root: string, kind: ClientKind, relativePath: string, location?: PakLocation) {
  if (location) return `${root}/pak/${location.pak}!${location.entry}`
  return kind === 'steam' ? `${root}/data/assets/${relativePath}` : relativePath
}

// Mirrors SkyInstallScanner.InferCategory; undefined is the display fallback for Other.
export function meshCategory(path: string) {
  const lowerPath = path.toLowerCase()
  const name = lowerPath.split('/').at(-1) ?? ''
  if (/^(body_|hair_|cape_|char)/.test(name) || lowerPath.includes('/data/meshes/bin/')) return 'Character'
  if (lowerPath.includes('/levels/')) return 'Level'
  if (/^(prop_|furn_|bonfire)/.test(name)) return 'Prop'
}

export type FileInfo = {
  name: string
  sizeBytes: number
  type: string
  lastModified: string
}

export type GeometryInfo = {
  version: string
  animated: boolean
  vertices: number
  faces: number
  uvCount: number
  uvRange: { minU: number; maxU: number; minV: number; maxV: number }
}

export type MaterialInfo = {
  status: string
  source: string
  materialName: string
  shader: string
  diffuseTexture: string
  imageSource: string
  textureRelativePath: string
  texturePakLocation?: PakLocation
  textureFile: FileInfo
}

export type RendererInfo = {
  api: string
  vendor: string
  adapter: string
  outputColorSpace: string
  mode: string
}

export type ModelInfoInput = {
  rootName: string
  clientKind: ClientKind
  entryPakLocation?: PakLocation
  entryPath: string
  file?: FileInfo
  geometry?: GeometryInfo
  material?: MaterialInfo
  materialStatus: string
  renderer: RendererInfo
}

const absolutePathNote = '浏览器 File System Access API 不公开本机绝对路径'

export function buildModelInfo(input: ModelInfoInput) {
  const parts = input.entryPath.split('/')
  const filename = parts.at(-1) ?? input.entryPath
  return {
    schemaVersion: 1,
    exportedAt: new Date().toISOString(),
    application: { name: 'Sky Model Viewer', frontend: 'WebUI', renderer: 'Three.js / WebGL' },
    model: {
      name: filename.replace(/\.mesh$/i, ''),
      category: meshCategory(input.entryPath) ?? 'Other',
      directory: parts.slice(1, -1).join('/') || '资源包根目录',
      paths: {
        relative: input.entryPath,
        browser: assetDisplayPath(input.rootName, input.clientKind, input.entryPath, input.entryPakLocation),
        absolute: null,
        absolutePathUnavailableReason: absolutePathNote,
      },
      file: input.file ?? null,
      geometry: input.geometry ?? null,
      material: input.material ? {
        status: input.material.status,
        source: input.material.source,
        name: input.material.materialName,
        shader: input.material.shader,
        diffuseTexture: input.material.diffuseTexture,
        imageSource: input.material.imageSource,
      } : { status: input.materialStatus },
      texture: input.material ? {
        reference: input.material.diffuseTexture,
        relativePath: input.material.textureRelativePath,
        browserPath: assetDisplayPath(input.rootName, input.clientKind, input.material.textureRelativePath, input.material.texturePakLocation),
        absolutePath: null,
        absolutePathUnavailableReason: absolutePathNote,
        file: input.material.textureFile,
      } : null,
    },
    renderer: input.renderer,
  }
}
