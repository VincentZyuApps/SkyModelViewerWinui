import { BlobReader, Uint8ArrayWriter, ZipReader, type Entry } from '@zip.js/zip.js'
import { normalizeNeteasePath } from './paths'
import { loadingChunk, type ReportLoading } from '../loading'
import type { ClientKind, DirectoryHandleLike, FileHandleLike, PakLocation } from './types'

class VirtualFile implements FileHandleLike {
  readonly kind = 'file' as const
  readonly name: string
  readonly pakLocation: PakLocation
  private readonly loader: () => Promise<File>

  constructor(name: string, pakLocation: PakLocation, loader: () => Promise<File>) {
    this.name = name
    this.pakLocation = pakLocation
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

async function openPak(directory: FileSystemDirectoryHandle, name: string): Promise<PakSource> {
  const file = await (await directory.getFileHandle(name)).getFile()
  const reader = new ZipReader(new BlobReader(file))
  try { return { reader, entries: await reader.getEntries() } }
  catch (error) { await reader.close().catch(() => undefined); throw error }
}

/** Build an initial/ filesystem view over the NetEase pak archives. */
export async function createNeteaseAssets(root: FileSystemDirectoryHandle, progress?: ReportLoading): Promise<{ assets: DirectoryHandleLike; dispose: () => void }> {
  const sources: PakSource[] = []
  const names = ['initial.pak', 'images.pak', 'meshes.pak']
  const assets = new VirtualDirectory('assets')
  const paths = new Set<string>()
  const pause = loadingChunk()
  const dispose = () => {
    for (const source of sources.splice(0)) void source.reader.close().catch(() => undefined)
  }
  try {
    const pak = await root.getDirectoryHandle('pak')
    for (const [index, name] of names.entries()) {
      progress?.({ stage: 'OpenPaks', done: index, total: names.length })
      let source: PakSource
      try { source = await openPak(pak, name) }
      catch (error) {
        if (!(error instanceof DOMException) || error.name !== 'NotFoundError') throw error
        if (name === 'images.pak') continue
        throw new Error('网易国服客户端缺少 pak/' + name)
      }
      sources.push(source)
      const total = source.entries.length
      progress?.({ stage: 'OpenPaks', done: index + 1, total: names.length })
      progress?.({ stage: 'ScanPak', done: 0, total, item: name })
      for (const [offset, entry] of source.entries.entries()) {
        const path = normalizeNeteasePath(entry.filename)
        if (!entry.directory && path.startsWith('initial/Data/') && !paths.has(path)) {
          paths.add(path)
          const parts = path.split('/').filter(Boolean)
          let directory = assets
          for (const part of parts.slice(0, -1)) directory = directory.ensureDirectory(part)
          const fileName = parts.at(-1)!
          const lastModified = entry.lastModDate?.getTime() ?? Date.now()
          let cached: File | undefined
          directory.addFile(new VirtualFile(fileName, { pak: name, entry: entry.filename }, async () => {
            if (cached) return cached
            if (!('getData' in entry)) throw new Error('不支持读取 ' + path)
            const bytes = await entry.getData(new Uint8ArrayWriter())
            cached = new File([bytes as unknown as BlobPart], fileName, { lastModified })
            return cached
          }))
        }
        progress?.({ stage: 'ScanPak', done: offset + 1, total, item: name })
        const wait = pause()
        if (wait) await wait
      }
    }
    return { assets, dispose }
  } catch (error) { dispose(); throw error }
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
