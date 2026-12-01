import { DataTexture, NearestFilter, NoColorSpace } from 'three'
import { describe, expect, it, vi } from 'vitest'
import type { DirectoryHandleLike } from '../src/client/types'
import { clothProfile, loadBacklightMask } from '../src/cloth-regions'
import { MaterialResolver } from '../src/material'
import { textureFromFile } from '../src/texture'

vi.mock('../src/texture', () => ({ textureFromFile: vi.fn() }))
vi.mock('../src/logger', () => ({ log: { warn: vi.fn() } }))
const outfit = { source: 'OutfitDefs' as const, materialName: 'CharSkyKid_Body_IvoryOveralls', shader: 'Avatar', diffuseTex: 'CharRampEvents', maskTex: 'Mask_General' }
const entry = { path: 'initial/Data/Meshes/Bin/Body_IvoryOveralls.mesh', handle: { kind: 'file' as const, name: 'test.mesh', getFile: async () => new File([], 'test.mesh') } }
const signal = new AbortController().signal

function directory(files: Record<string, File>, prefix = ''): DirectoryHandleLike {
  return { name: prefix, kind: 'directory', async *entries() {},
    async getDirectoryHandle(name) { return directory(files, `${prefix}${name}/`) },
    async getFileHandle(name) {
      const file = files[prefix + name]
      if (!file) throw new Error('missing')
      return { kind: 'file', name, getFile: async () => file }
    } }
}

describe('verified thin-fabric regions', () => {
  it('does not treat a mask name, RGB slot, or shader alone as evidence of thin cloth', () => {
    expect(clothProfile(outfit)).toMatchObject({ channel: 1, maxUvV: 0.25 })
    expect(clothProfile({ ...outfit, materialName: 'CharSkyKid_Body_DarkRainbow', diffuseTex: 'CharRampRainbow' })?.channel).toBe(0)
    expect(clothProfile({ ...outfit, materialName: 'CharSkyKid_Body_Rainbow_01', diffuseTex: 'CharRampRainbow' })?.channel).toBe(2)
    for (const change of [{ materialName: 'other outfit' }, { diffuseTex: 'other atlas' }, { maskTex: undefined }, { shader: 'AvatarTranslucent' }, { source: 'PlaceableDefs' as const }])
      expect(clothProfile({ ...outfit, ...change })).toBeUndefined()
  })

  it('resolves a named auxiliary atlas independently of the diffuse file, as linear nearest-sampled data', async () => {
    const file = new File(['mask'], 'labels.ktx')
    const resolver = new MaterialResolver(directory({
      'initial/Data/Resources/OutfitDefs.json': new File([JSON.stringify([{ ...outfit, name: outfit.materialName, mesh: 'Body_IvoryOveralls' }])], 'OutfitDefs.json'),
      'initial/Data/Resources/ImageDefs.lua': new File(['resourcedef "Image" "Mask_General" { source = "masks/labels.png" }'], 'ImageDefs.lua'),
      'initial/Data/Images/CharRampEvents.png': new File([], 'CharRampEvents.png'),
      'images/Data/Images/Bin/BC/masks/labels.ktx': file,
    }), [])
    const diffuse = await resolver.resolveTexture(entry)
    expect(diffuse.file.name).toBe('CharRampEvents.png')
    const data = new DataTexture(new Uint8Array(32 * 32 * 4), 32, 32)
    vi.mocked(textureFromFile).mockResolvedValueOnce(data)
    const mask = await loadBacklightMask(resolver, entry, diffuse, signal)
    expect(textureFromFile).toHaveBeenCalledWith(file, undefined, signal)
    expect(mask?.texture).toMatchObject({ colorSpace: NoColorSpace, magFilter: NearestFilter, minFilter: NearestFilter, generateMipmaps: false })
    data.dispose(); resolver.dispose()
  })

  it('falls back without turning a missing, corrupt, resized or cancelled mask into a diffuse failure', async () => {
    const lookup = { findImage: vi.fn<MaterialResolver['findImage']>() }
    expect(await loadBacklightMask(lookup, entry, { ...outfit, materialName: 'unverified' }, signal)).toBeUndefined()
    expect(await loadBacklightMask(lookup, entry, outfit, AbortSignal.abort())).toBeUndefined()
    expect(lookup.findImage).not.toHaveBeenCalled()
    expect(await loadBacklightMask(lookup, entry, outfit, signal)).toBeUndefined()
    lookup.findImage.mockResolvedValue({ file: new File([], 'mask.ktx'), relativePath: 'mask.ktx', imageSource: 'mask' })
    vi.mocked(textureFromFile).mockRejectedValueOnce(new Error('bad KTX'))
    expect(await loadBacklightMask(lookup, entry, outfit, signal)).toBeUndefined()
    const wrong = new DataTexture(); const dispose = vi.spyOn(wrong, 'dispose')
    vi.mocked(textureFromFile).mockResolvedValueOnce(wrong)
    expect(await loadBacklightMask(lookup, entry, outfit, signal)).toBeUndefined()
    expect(dispose).toHaveBeenCalledOnce()
  })
})
