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
      category: parts[0] || '未知',
      directory: parts.slice(1, -1).join('/') || '资源包根目录',
      paths: {
        relative: input.entryPath,
        browser: `${input.rootName}/data/assets/${input.entryPath}`,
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
        browserPath: `${input.rootName}/data/assets/${input.material.textureRelativePath}`,
        absolutePath: null,
        absolutePathUnavailableReason: absolutePathNote,
        file: input.material.textureFile,
      } : null,
    },
    renderer: input.renderer,
  }
}
