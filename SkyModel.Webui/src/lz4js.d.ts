declare module 'lz4js' {
  export function decompressBlock(source: Uint8Array, destination: Uint8Array, sourceOffset: number, sourceLength: number, destinationOffset: number): number
}
