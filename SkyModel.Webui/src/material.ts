import type { ObjectMaterial } from './object'
import { defaultDiffuseFlip, loadDefinitions } from './client/definitions'
import type { ClientKind, DirectoryHandleLike, FileHandleLike, PakLocation } from './client/types'
import { ObjectScanner } from './scanner'
import { TextureLoadError, errorText } from './model-feedback'

export type MeshEntry = { path: string; handle: FileHandleLike }
export type ObjectEntry = { path: string; handle: FileHandleLike }
type MaterialInfo = {
  source: 'OutfitDefs' | 'PlaceableDefs' | 'ImageDefs' | 'Objects.level.bin'
  materialName: string
  shader: string
  diffuseTex: string
  maskTex?: string
  packageName?: string
}
export type ResolvedTexture = MaterialInfo & { imageSource: string; file: File; relativePath: string; pakLocation?: PakLocation; defaultFlip: boolean }
export type ResolveProgress = { current: number; total: number; path: string }

async function getFileHandleAt(directory: DirectoryHandleLike, parts: string[]): Promise<FileHandleLike | undefined> {
  try {
    let current = directory
    for (const part of parts.slice(0, -1)) current = await current.getDirectoryHandle(part)
    return await current.getFileHandle(parts.at(-1)!)
  } catch { return undefined }
}

export async function getFileAt(directory: DirectoryHandleLike, parts: string[]): Promise<File | undefined> {
  try { return await (await getFileHandleAt(directory, parts))?.getFile() }
  catch { return undefined }
}

function stem(entry: MeshEntry) { return entry.path.split('/').at(-1)!.replace(/\.mesh$/i, '') }
function baseMeshName(entry: MeshEntry) { return stem(entry).replace(/_(StripAnim|CompOcc|ZipPos|ZipUvs|StripNorm|StripUv13|NoOcc|NoCollision).*$/i, '').replace(/_\d+$/, '') }
function matchesMesh(candidate: unknown, full: string, base: string) {
  if (typeof candidate !== 'string' || !candidate) return false
  const value = candidate.toLowerCase(), fullName = full.toLowerCase(), baseName = base.toLowerCase()
  return value === fullName || value === baseName || fullName.startsWith(`${value}_`) || fullName.endsWith(`_${value}`) || fullName.endsWith(value)
}
function parseImageDefs(text: string) {
  const result = new Map<string, string>()
  for (const match of text.matchAll(/resourcedef\s+"Image"\s+"([^"]+)"\s*\{[^}]*source\s*=\s*"([^"]+)"/gis)) result.set(match[1].toLowerCase(), match[2])
  return result
}
function parseShaderDefs(text: string) { return [...text.matchAll(/resource\s+"Shader"\s+"([^"]+)"/gi)].map((match) => match[1]) }
function textureVariants(value: string) {
  const normalized = value.trim().replaceAll('\\', '/').replace(/^\/+/, '')
  const stripped = normalized.replace(/^(?:data\/images\/bin\/bc\/|data\/images\/|images\/bin\/bc\/|images\/|bin\/bc\/)/i, '')
  const withoutExtension = stripped.replace(/\.[^.\/]+$/, '')
  return [...new Set([withoutExtension, withoutExtension.split('/').at(-1)!])]
}
function abortIfNeeded(signal?: AbortSignal) { if (signal?.aborted) throw new DOMException('材质扫描已取消', 'AbortError') }

export class MaterialResolver {
  private readonly assets: DirectoryHandleLike
  private readonly objects: ObjectEntry[]
  private resources?: Promise<{ outfits: Array<Record<string, unknown>>; placeables: Array<Record<string, unknown>>; images: Map<string, string>; shaders: string[] }>
  private scanner?: ObjectScanner
  private readonly objectCache = new Map<string, MaterialInfo | null>()

  private readonly kind: ClientKind
  constructor(assets: DirectoryHandleLike, objects: ObjectEntry[], kind: ClientKind = 'steam') { this.assets = assets; this.objects = objects; this.kind = kind }

  dispose() { this.scanner?.dispose(); this.scanner = undefined; this.objectCache.clear() }

  private async loadResources() {
    this.resources ??= (async () => {
      const base = ['initial', 'Data', 'Resources']
      const read = (name: string) => getFileAt(this.assets, [...base, name])
      const [outfits, placeables, imageFile, shaderFile] = await Promise.all([
        loadDefinitions(this.kind, 'OutfitDefs', read), loadDefinitions(this.kind, 'PlaceableDefs', read),
        getFileAt(this.assets, [...base, 'ImageDefs.lua']), getFileAt(this.assets, [...base, 'ShaderDefs.lua']),
      ])
      return { outfits, placeables, images: parseImageDefs(imageFile ? await imageFile.text() : ''), shaders: parseShaderDefs(shaderFile ? await shaderFile.text() : '') }
    })()
    return this.resources
  }

  private async objectMaterial(entry: MeshEntry, shaders: string[], signal?: AbortSignal, onProgress?: (progress: ResolveProgress) => void) {
    const meshName = stem(entry)
    if (this.objectCache.has(meshName)) return this.objectCache.get(meshName) ?? undefined
    if (!this.objects.length) { this.objectCache.set(meshName, null); return undefined }
    this.scanner ??= new ObjectScanner(shaders)
    const packageName = entry.path.split('/')[0].toLowerCase()
    const local = this.objects.filter((item) => item.path.split('/')[0].toLowerCase() === packageName)
    const remote = this.objects.filter((item) => item.path.split('/')[0].toLowerCase() !== packageName)
    let current = 0
    onProgress?.({ current, total: this.objects.length, path: '' })
    const scan = async (files: ObjectEntry[]) => {
      let best: (ObjectMaterial & { packageName: string }) | undefined
      for (const item of files) {
        abortIfNeeded(signal)
        const result = await this.scanner!.scan(await (await item.handle.getFile()).arrayBuffer(), meshName)
        abortIfNeeded(signal)
        onProgress?.({ current: ++current, total: this.objects.length, path: item.path })
        if (result && (!best || result.score > best.score)) best = { ...result, packageName: item.path.split('/')[0] }
        if (best && best.score >= 13) break
      }
      return best
    }
    let match = await scan(local)
    if (!match) match = await scan(remote)
    const material = match ? { source: match.source, materialName: match.materialName, shader: match.shader, diffuseTex: match.diffuseTex, packageName: match.packageName } satisfies MaterialInfo : undefined
    this.objectCache.set(meshName, material ?? null)
    return material
  }

  async resolveTexture(entry: MeshEntry, options: { signal?: AbortSignal; onProgress?: (progress: ResolveProgress) => void; onReadTexture?: () => void } = {}): Promise<ResolvedTexture> {
    const resources = await this.loadResources(); abortIfNeeded(options.signal)
    const full = stem(entry), base = baseMeshName(entry)
    const find = (rows: Array<Record<string, unknown>>, source: MaterialInfo['source'], diffuseField: string): MaterialInfo | undefined => {
      // Choose the most specific matching mesh. Keep base-table order for genuinely shared meshes.
      let row: Record<string, unknown> | undefined, best = -1
      for (const item of rows) {
        if (!item[diffuseField] || typeof item.mesh !== 'string' || !matchesMesh(item.mesh, full, base)) continue
        const score = item.mesh.length
        if (score > best) { row = item; best = score }
      }
      const diffuseTex = typeof row?.[diffuseField] === 'string' ? row[diffuseField] : ''
      return diffuseTex ? { source, materialName: String(row?.name ?? ''), shader: String(row?.shader ?? ''), diffuseTex,
        maskTex: typeof row?.maskTex === 'string' ? row.maskTex : undefined } : undefined
    }
    let material = find(resources.outfits, 'OutfitDefs', 'diffuseTex') ?? find(resources.placeables, 'PlaceableDefs', 'diffuse1Tex')
    if (!material) {
      const key = [full, base].find((name) => resources.images.has(name.toLowerCase()))
      if (key) material = { source: 'ImageDefs', materialName: key, shader: 'Mesh', diffuseTex: key }
    }
    material ??= await this.objectMaterial(entry, resources.shaders, options.signal, options.onProgress)
    if (!material?.diffuseTex) throw new TextureLoadError('textureNoMaterial')
    const image = await this.findImage(entry, material.diffuseTex, material.packageName, { ...options, reportReadFailure: true })
    if (image) return { ...material, ...image, defaultFlip: defaultDiffuseFlip(this.kind, material.materialName, material.diffuseTex) }
    throw new TextureLoadError('textureFileMissing', `${material.diffuseTex} → ${resources.images.get(material.diffuseTex.toLowerCase()) ?? material.diffuseTex}`)
  }

  async findImage(entry: MeshEntry, name: string, packageName?: string, options: { signal?: AbortSignal; onReadTexture?: () => void; reportReadFailure?: boolean } = {}) {
    const resources = await this.loadResources()
    const imageSource = resources.images.get(name.toLowerCase()) ?? name
    let readFailure: TextureLoadError | undefined
    const meshPackage = entry.path.split('/')[0]
    for (const packagePart of [...new Set([packageName, meshPackage, 'images', 'initial'].filter((value): value is string => Boolean(value)))]) {
      for (const candidate of new Set([...textureVariants(imageSource), ...textureVariants(name)])) {
        for (const extension of ['.ktx', '.png', '.jpg', '.jpeg']) {
          const textureParts = `${candidate}${extension}`.split('/').filter(Boolean)
          for (const basePath of [[packagePart, 'Data', 'Images', 'Bin', 'BC'], [packagePart, 'Data', 'Images']]) {
            abortIfNeeded(options.signal)
            const handle = await getFileHandleAt(this.assets, [...basePath, ...textureParts])
            if (!handle) continue
            options.onReadTexture?.()
            try {
              const file = await handle.getFile()
              return { imageSource, file, relativePath: [...basePath, ...textureParts].join('/'), pakLocation: handle.pakLocation }
            } catch (error) { readFailure ??= new TextureLoadError('textureReadFailed', errorText(error)) }
          }
        }
      }
    }
    if (readFailure && options.reportReadFailure) throw readFailure
  }
}
