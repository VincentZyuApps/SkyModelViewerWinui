import { describe, expect, it } from 'vitest'
import { assetDisplayPath, buildModelInfo, meshCategory } from '../src/info'

describe('buildModelInfo', () => {
  it('exports structured paths, geometry, material, and renderer fields', () => {
    const input = {
      rootName: 'Sky Children of the Light',
      clientKind: 'steam' as const,
      entryPath: 'initial/Data/Meshes/Bin/Sunflower.mesh',
      file: { name: 'Sunflower.mesh', sizeBytes: 123, type: '', lastModified: '2026-01-01T00:00:00.000Z' },
      geometry: { version: '0x20', animated: true, vertices: 2357, faces: 3653, uvCount: 2357, uvRange: { minU: 0, maxU: 1, minV: 0, maxV: 1 } },
      material: {
        status: '贴图已加载', source: 'OutfitDefs', materialName: 'Sunflower', shader: 'Avatar',
        diffuseTexture: 'CharRampEvents2', imageSource: 'CharRampEvents2', textureRelativePath: 'initial/Data/Images/Bin/BC/CharRampEvents2.ktx',
        textureFile: { name: 'CharRampEvents2.ktx', sizeBytes: 2048, type: '', lastModified: '2026-01-01T00:00:00.000Z' },
      },
      materialStatus: '贴图已加载',
      renderer: { api: 'WebGL 2.0', vendor: 'Vendor', adapter: 'GPU', outputColorSpace: 'srgb', mode: 'triple-x' },
    }
    const result = buildModelInfo(input)

    expect(result.model.geometry).toMatchObject({ vertices: 2357, faces: 3653 })
    expect(result.model.texture).toMatchObject({ relativePath: 'initial/Data/Images/Bin/BC/CharRampEvents2.ktx', absolutePath: null })
    expect(result.model.paths.browser).toContain('Sky Children of the Light/data/assets')
    expect(result.renderer.adapter).toBe('GPU')
    expect(result.model.category).toBe('Character')

    const cn = buildModelInfo({ ...input, clientKind: 'netease', rootName: 'sky',
      entryPakLocation: { pak: 'meshes.pak', entry: 'Data/Meshes/Bin/Sunflower.mesh' },
      material: { ...input.material, texturePakLocation: { pak: 'images.pak', entry: 'Data/Images/Bin/BC/CharRampEvents2.ktx' } },
    })
    expect(cn.model.paths).toMatchObject({ relative: input.entryPath, browser: 'sky/pak/meshes.pak!Data/Meshes/Bin/Sunflower.mesh', absolute: null })
    expect(cn.model.texture?.browserPath).toBe('sky/pak/images.pak!Data/Images/Bin/BC/CharRampEvents2.ktx')
    expect(assetDisplayPath('sky', 'netease', input.entryPath)).toBe(input.entryPath)
  })

  it('uses WinUI classification precedence rather than treating a pack name as the category', () => {
    expect(meshCategory('dusk/Data/Levels/Prop_House.mesh')).toBe('Level')
    expect(meshCategory('initial/Data/Other/Furn_Chair.mesh')).toBe('Prop')
    expect(meshCategory('initial/Data/Levels/Cape_Sample.mesh')).toBe('Character')
    expect(meshCategory('initial/Data/Other/Sample.mesh')).toBeUndefined()
  })
})
