import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'
import { defaultDiffuseFlip, loadDefinitions } from '../src/client/definitions'
import type { DirectoryHandleLike } from '../src/client/types'
import { loadIconLibrary } from '../src/icons/library'
import { MaterialResolver } from '../src/material'

const files = new Map<string, File>()
const add = (name: string, data: BlobPart) => files.set(name, new File([data], name))
add('OutfitDefs.json', JSON.stringify([{ name: 'shared', mesh: 'Shared', diffuseTex: 'Common', icon: 'UiTestIconB' }]))
add('OutfitDefs_Netease.json', JSON.stringify([{ name: 'shared', diffuseTex: 'Regional' },
  { name: 'CharSkyKid_Prop_MCAxolotl', mesh: 'Prop_MCAxolotl', icon: 'UITestIconA', diffuseTex: 'CharRampS21Deer' }]))
add('UIPackedAtlasNetease.lua.luac', new Uint8Array(readFileSync(new URL('./fixtures/minimal.luac', import.meta.url))))
add('CharRampS21Deer.ktx', 'texture')
const assets: DirectoryHandleLike = { name: '', kind: 'directory', async *entries() {}, async getDirectoryHandle() { return assets },
  async getFileHandle(name) { const f = files.get(name); if (!f) throw Error('absent'); return { name, kind: 'file', getFile: async () => f } } }

describe('regional overlays', () => {
  it('merges by name before filtering icons, and never reads the patch on Steam', async () => {
    const read = async (key: string) => files.get(key)
    const rows = await loadDefinitions('netease', 'OutfitDefs', read)
    expect(rows[0]).toMatchObject({ name: 'shared', icon: 'UiTestIconB', mesh: 'Shared', diffuseTex: 'Regional' })
    expect(await loadDefinitions('steam', 'OutfitDefs', read)).toEqual([{ ...rows[0], diffuseTex: 'Common' }])
    const icons = await loadIconLibrary({ kind: 'netease', assets })
    expect(icons.entries).toHaveLength(2); expect(icons.supports('UITestIconA')).toBe(true)
    expect(icons.regions?.get('UITestIconA')?.atlas).toBe('UIPackedAtlas1')
  })
  it('finds a regional model by its compiled mesh suffix and scopes the UV fallback to the verified material', async () => {
    const resolver = new MaterialResolver(assets, [], 'netease')
    const result = await resolver.resolveTexture({ path: 'initial/Data/Meshes/Bin/Prop_MCAxolotl_CompOcc.mesh', handle: await assets.getFileHandle('CharRampS21Deer.ktx') })
    expect(result).toMatchObject({ materialName: 'CharSkyKid_Prop_MCAxolotl', diffuseTex: 'CharRampS21Deer', defaultFlip: false })
    expect(defaultDiffuseFlip('netease', 'AnotherOutfit', result.diffuseTex)).toBe(true)
    expect(defaultDiffuseFlip('steam', result.materialName, result.diffuseTex)).toBe(true)
  })
})
