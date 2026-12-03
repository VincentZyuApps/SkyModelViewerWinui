export type ClientKind = 'steam' | 'netease'
export type PakLocation = { pak: string; entry: string }

export interface FileHandleLike {
  readonly kind: 'file'
  readonly name: string
  readonly pakLocation?: PakLocation
  getFile(): Promise<File>
}

export interface DirectoryHandleLike {
  readonly kind: 'directory'
  readonly name: string
  getDirectoryHandle(name: string): Promise<DirectoryHandleLike>
  getFileHandle(name: string): Promise<FileHandleLike>
  entries(): AsyncIterableIterator<[string, FileHandleLike | DirectoryHandleLike]>
}

/** Treat a real File System Access directory as the viewer's minimal handle shape. */
export function asDirectory(handle: FileSystemDirectoryHandle): DirectoryHandleLike {
  return handle as unknown as DirectoryHandleLike
}
