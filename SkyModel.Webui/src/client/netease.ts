import { BlobReader, Uint8ArrayWriter, ZipReader, type Entry } from '@zip.js/zip.js'
import { normalizeNeteasePath } from './paths'
import type { ClientKind, DirectoryHandleLike, FileHandleLike } from './types'

class VirtualFile implements FileHandleLike {
  readonly kind = 'file' as const
  readonly name: string
  private readonly loader: () => Promise<File>

  constructor(name: string, loader: () => Promise<File>) {
    this.name = name
    this.loader = loader
  }

  getFile(): Promise<File> {
    return this.loader()
  }
}

class VirtualDirectory implements DirectoryHandleLike {
  readonly kind = 'directory' as const
  readonly name: string
  readonly children = new Map<string, VirtualFile | VirtualDirectory>()

  constructor(name: string) {
    this.name = name
  }

  async getDirectoryHandle(name: string): Promise<VirtualDirectory> {
    const child = this.children.get(name)
    if (!(child instanceof VirtualDirectory)) throw new DOMException(`未找到目录 ${name}`, 'NotFoundError')
    return child
  }

  async getFileHandle(name: string): Promise<VirtualFile> {
    const child = this.children.get(name)
    if (!(child instanceof VirtualFile)) throw new DOMException(`未找到文件 ${name}`, 'NotFoundError')
    return child
  }

  async *entries(): AsyncIterableIterator<[string, VirtualFile | VirtualDirectory]> {
    for (const item of this.children) yield item
  }

  ensureDirectory(name: string): VirtualDirectory {
    const child = this.children.get(name)
    if (child instanceof VirtualDirectory) return child
    if (child) throw new Error(`路径冲突：${name}`)
    const created = new VirtualDirectory(name)
    this.children.set(name, created)
    return created
  }

  addFile(file: VirtualFile): void {
    this.children.set(file.name, file)
  }
}

interface PakSource {
  reader: ZipReader<unknown>
  entries: Entry[]
}

async function openPak(root: FileSystemDirectoryHandle, name: string): Promise<PakSource | undefined> {
  try {
    const pakDir = await root.getDirectoryHandle('pak')
    const file = await (await pakDir.getFileHandle(name)).getFile()
    const reader = new ZipReader(new BlobReader(file))
    return { reader, entries: await reader.getEntries() }
  } catch {
    return undefined
  }
}

/** Build an initial/ filesystem view over the NetEase pak archives. */
export async function createNeteaseAssets(root: FileSystemDirectoryHandle): Promise<{ assets: DirectoryHandleLike; dispose: () => void }> {
  const sources: PakSource[] = []
  const initial = await openPak(root, 'initial.pak')
  if (!initial) throw new Error('网易国服客户端缺少 pak/initial.pak')
  sources.push(initial)
  const images = await openPak(root, 'images.pak')
  if (images) sources.push(images)
  const meshes = await openPak(root, 'meshes.pak')
  if (!meshes) throw new Error('网易国服客户端缺少 pak/meshes.pak')
  sources.push(meshes)

  const paths = new Map<string, { entry: Entry; lastModified: number }>()
  for (const source of sources) {
    for (const entry of source.entries) {
      if (entry.directory) continue
      const path = normalizeNeteasePath(entry.filename)
      if (!path.startsWith('initial/Data/')) continue
      if (paths.has(path)) continue
      paths.set(path, { entry, lastModified: entry.lastModDate?.getTime() ?? Date.now() })
    }
  }

  const assets = new VirtualDirectory('assets')
  for (const [path, info] of paths) {
    const parts = path.split('/').filter(Boolean)
    let directory = assets
    for (const part of parts.slice(0, -1)) directory = directory.ensureDirectory(part)
    const name = parts.at(-1)!
    let cached: File | undefined
    const file = new VirtualFile(name, async () => {
      if (cached) return cached
      const entry = info.entry as Entry & {
        getData?: (writer: Uint8ArrayWriter) => Promise<Uint8Array>
      }
      if (!entry.getData) throw new Error(`不支持读取 ${path}`)
      const bytes = await entry.getData(new Uint8ArrayWriter())
      cached = new File([bytes as unknown as BlobPart], name, { lastModified: info.lastModified })
      return cached
    })
    directory.addFile(file)
  }

  const dispose = () => {
    for (const source of sources) void source.reader.close().catch(() => undefined)
  }
  return { assets, dispose }
}

export async function detectClient(root: FileSystemDirectoryHandle): Promise<ClientKind> {
  try {
    const pak = await root.getDirectoryHandle('pak')
    await pak.getFileHandle('initial.pak')
    return 'netease'
  } catch {
    /* Try Steam below. */
  }
  try {
    const data = await root.getDirectoryHandle('data')
    await data.getDirectoryHandle('assets')
    return 'steam'
  } catch {
    throw new Error('请选择包含 Sky.exe 以及 data/assets（国际服）或 pak/initial.pak（网易国服）的目录')
  }
}
