import { NearestFilter, NoColorSpace, type Texture } from 'three'
import profiles from './cloth-regions.json'
import type { MaterialResolver, MeshEntry, ResolvedTexture } from './material'
import { textureFromFile } from './texture'
import { log } from './logger'

type ClothProfile = typeof profiles[number]
type OutfitMaterial = Pick<ResolvedTexture, 'source' | 'shader' | 'materialName' | 'diffuseTex' | 'maskTex' | 'packageName'>
export type BacklightMask = { texture: Texture; profile: ClothProfile }

// These are inspected outfit/UV0 partitions, not a general RGB-to-thickness map.
export function clothProfile(m: OutfitMaterial) {
  return m.source === 'OutfitDefs' && m.shader === 'Avatar' ? profiles.find(p =>
    p.outfit === m.materialName && p.diffuseTex === m.diffuseTex && p.maskTex === m.maskTex) : undefined
}

export async function loadBacklightMask(resolver: Pick<MaterialResolver, 'findImage'>, entry: MeshEntry, material: OutfitMaterial, signal: AbortSignal): Promise<BacklightMask | undefined> {
  const profile = clothProfile(material)
  if (!profile || signal.aborted) return
  try {
    const image = await resolver.findImage(entry, profile.maskTex, material.packageName, { signal })
    if (!image || signal.aborted) return
    const texture = await textureFromFile(image.file, undefined, signal)
    // All verified profiles use the 32x32 Mask_General atlas. Don't sample a different layout.
    if (signal.aborted || texture.width !== 32 || texture.height !== 32) { texture.dispose(); return }
    texture.colorSpace = NoColorSpace
    texture.minFilter = texture.magFilter = NearestFilter
    texture.generateMipmaps = false
    texture.needsUpdate = true
    return { texture, profile }
  } catch (error) {
    if (!signal.aborted) log.warn('material', 'cloth_mask_unavailable', 'Using original cloth shading', { path: entry.path }, error)
  }
}
