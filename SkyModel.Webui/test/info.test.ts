import { describe, expect, it } from 'vitest'
import { buildModelInfo } from '../src/info'

describe('buildModelInfo', () => {
  it('exports structured paths, geometry, material, and renderer fields', () => {
    const result = buildModelInfo({
      rootName: 'Sky Children of the Light',
      entryPath: 'initial/Data/Meshes/Bin/Sunflower.mesh',
      file: { name: 'Sunflower.mesh', sizeBytes: 123, type: '', lastModified: '2026-01-01T00:00:00.000Z' },
      geometry: { version: '0x20', animated: true, vertices: 2357, faces: 3653, uvCount: 2357, uvRange: { minU: 0, maxU: 1, minV: 0, maxV: 1 } },
      material: {
        status: '颜色贴图已加载', source: 'OutfitDefs', materialName: 'Sunflower', shader: 'Avatar',
        diffuseTexture: 'CharRampEvents2', imageSource: 'CharRampEvents2', textureRelativePath: 'initial/Data/Images/Bin/BC/CharRampEvents2.ktx',
        textureFile: { name: 'CharRampEvents2.ktx', sizeBytes: 2048, type: '', lastModified: '2026-01-01T00:00:00.000Z' },
      },
      materialStatus: '颜色贴图已加载',
      renderer: { api: 'WebGL 2.0', vendor: 'Vendor', adapter: 'GPU', outputColorSpace: 'srgb', mode: 'triple-x' },
    })

    expect(result.model.geometry).toMatchObject({ vertices: 2357, faces: 3653 })
    expect(result.model.texture).toMatchObject({ relativePath: 'initial/Data/Images/Bin/BC/CharRampEvents2.ktx', absolutePath: null })
    expect(result.model.paths.browser).toContain('Sky Children of the Light/data/assets')
    expect(result.renderer.adapter).toBe('GPU')
  })
})
