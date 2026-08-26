import * as THREE from 'three'
import { decompressBlock } from 'lz4js'

export type MeshData = {
  positions: Float32Array
  uvs: Float32Array
  indices: Uint32Array
  version: number
  animated: boolean
}

export function parseMesh(buffer: ArrayBuffer): MeshData {
  const raw = new Uint8Array(buffer)
  const rawView = new DataView(buffer)
  if (raw.length < 0x58) throw new Error('文件不是有效的 .mesh')

  const version = rawView.getInt32(0, true)
  const animated = raw[0x48] !== 0
  const payloadOffset = version >= 0x20 ? 0x4e : 0x4a
  const compressed = rawView.getInt32(payloadOffset, true) !== 0
  const sourceSize = rawView.getInt32(payloadOffset + 4, true)
  const outputSize = rawView.getInt32(payloadOffset + 8, true)
  if (sourceSize <= 0 || outputSize <= 0 || payloadOffset + 12 + sourceSize > raw.length) throw new Error('模型 payload 边界无效')

  const source = raw.slice(payloadOffset + 12, payloadOffset + 12 + sourceSize)
  const bytes = compressed ? new Uint8Array(outputSize) : source
  if (compressed && decompressBlock(source, bytes, 0, source.length, 0) <= 0) throw new Error('LZ4 解压失败')
  const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength)
  const need = (offset: number, length: number) => { if (offset < 0 || offset + length > bytes.length) throw new Error(`模型数据不完整，offset=${offset} length=${length}`) }
  const f32 = (offset: number) => { need(offset, 4); return view.getFloat32(offset, true) }
  const u32 = (offset: number) => { need(offset, 4); return view.getUint32(offset, true) }

  const quantMin = Array.from({ length: 8 }, (_, index) => f32(52 + index * 4))
  const quantMax = Array.from({ length: 8 }, (_, index) => f32(84 + index * 4))
  const aabbMin = [f32(28), f32(32), f32(36)]
  const aabbMax = [f32(40), f32(44), f32(48)]
  let p = 116
  const sharedVertices = u32(p); p += 4
  const totalVertices = u32(p); p += 4
  const index32 = u32(p) !== 0; p += 4
  const points = u32(p); p += 4
  const prop11 = u32(p); p += 4
  const prop12 = u32(p); p += 4
  const prop13 = u32(p); p += 4
  const prop14 = u32(p); p += 4
  const hasNormals = bytes[p++] !== 0
  const hasInfo = bytes[p++] !== 0
  p += 1
  const packedPositions = u32(p) !== 0; p += 4
  const packedUvs = u32(p) !== 0; p += 4
  const packedAttrs = u32(p) !== 0; p += 4
  p += 16

  if (sharedVertices > 20_000_000 || totalVertices > 60_000_000) throw new Error('模型顶点数量异常')
  const positions = new Float32Array(sharedVertices * 3)
  const uvs = new Float32Array(sharedVertices * 2)
  if (!packedPositions) {
    need(p, sharedVertices * 16)
    for (let i = 0; i < sharedVertices; i++) {
      const offset = p + i * 16
      positions.set([-f32(offset), f32(offset + 4), -f32(offset + 8)], i * 3)
    }
    p += sharedVertices * 16
  }
  if (hasNormals) p += sharedVertices * 4
  if (!packedUvs) {
    need(p, sharedVertices * 16)
    for (let i = 0; i < sharedVertices; i++) {
      const offset = p + i * 16
      uvs.set([THREE.DataUtils.fromHalfFloat(view.getUint16(offset, true)), THREE.DataUtils.fromHalfFloat(view.getUint16(offset + 2, true))], i * 2)
    }
    p += sharedVertices * 16
  }
  if (animated) p += sharedVertices * 8

  const faceCount = Math.floor(totalVertices / 3)
  const indexWidth = index32 ? 4 : 2
  const indices = new Uint32Array(faceCount * 3)
  need(p, indices.length * indexWidth)
  for (let i = 0; i < indices.length; i++) { indices[i] = index32 ? view.getUint32(p, true) : view.getUint16(p, true); p += indexWidth }
  if (hasInfo) p += totalVertices * indexWidth
  if (points) p += sharedVertices * indexWidth
  if (prop11) p += sharedVertices * indexWidth
  if (prop12) p += prop12 * indexWidth
  if (prop13) p += prop13 * 4
  if (prop14) p += prop14 * (index32 ? 8 : 4)
  p += faceCount * 4

  if (packedPositions) {
    need(p, sharedVertices * 4)
    for (let i = 0; i < sharedVertices; i++) {
      const packed = u32(p + i * 4)
      const x = (packed >>> 20) & 1023, y = (packed >>> 10) & 1023, z = packed & 1023
      positions.set([-(aabbMin[0] + x / 1023 * (aabbMax[0] - aabbMin[0])), aabbMin[1] + y / 1023 * (aabbMax[1] - aabbMin[1]), -(aabbMin[2] + z / 1023 * (aabbMax[2] - aabbMin[2]))], i * 3)
    }
    p += sharedVertices * 5
  }
  if (packedUvs) {
    need(p, sharedVertices * 4)
    for (let i = 0; i < sharedVertices; i++) {
      const offset = p + i * 4
      const u = ((bytes[offset] << 8) | bytes[offset + 2]) / 65535
      const v = ((bytes[offset + 1] << 8) | bytes[offset + 3]) / 65535
      uvs.set([quantMin[0] + u * (quantMax[0] - quantMin[0]), quantMin[1] + v * (quantMax[1] - quantMin[1])], i * 2)
    }
    p += sharedVertices * 4
  }
  if (packedAttrs) p += sharedVertices * 4

  for (const value of positions) if (!Number.isFinite(value)) throw new Error('模型包含无效顶点')
  for (const value of uvs) if (!Number.isFinite(value)) throw new Error('模型包含无效 UV')
  return { positions, uvs, indices, version, animated }
}

export function meshDiagnostics(mesh: MeshData) {
  let minU = Infinity, minV = Infinity, maxU = -Infinity, maxV = -Infinity
  for (let i = 0; i < mesh.uvs.length; i += 2) { minU = Math.min(minU, mesh.uvs[i]); maxU = Math.max(maxU, mesh.uvs[i]); minV = Math.min(minV, mesh.uvs[i + 1]); maxV = Math.max(maxV, mesh.uvs[i + 1]) }
  return { version: `0x${mesh.version.toString(16)}`, animated: mesh.animated, vertices: mesh.positions.length / 3, faces: mesh.indices.length / 3, uvCount: mesh.uvs.length / 2, uvRange: { minU, maxU, minV, maxV } }
}
