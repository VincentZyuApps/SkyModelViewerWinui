import { describe, expect, it } from 'vitest'
import { DataTexture } from 'three'
import { createTexturePreview } from '../src/render-preview'
import { normalizeRenderSettings } from '../src/render-settings'

describe('render settings', () => {
  it('uses calibrated defaults for missing or invalid settings and clamps finite values', () => {
    expect(normalizeRenderSettings(null)).toEqual({ textureOnly: false, ambient: 0.72, keyLight: 0.28, exposure: 0.10, warmth: 40 })
    expect(normalizeRenderSettings({ textureOnly: true, ambient: NaN, keyLight: 4, exposure: -5, warmth: 110 }))
      .toEqual({ textureOnly: true, ambient: 0.72, keyLight: 1, exposure: -2, warmth: 100 })
  })

  it('updates existing texture materials in place across viewports without replacing the texture', () => {
    const preview = createTexturePreview(), texture = new DataTexture()
    const single = preview.material(texture), comparison = preview.material(texture)
    const initialLighting = single.uniforms.lighting!.value.toArray()
    expect(initialLighting.slice(0, 3)).toEqual([0.72, 0.28, 0.10])
    expect(initialLighting[3]).toBeCloseTo(0.048)
    preview.apply({ textureOnly: true, ambient: 0.25, keyLight: 0.5, exposure: 1.5, warmth: 100 })
    for (const material of [single, comparison]) {
      expect(material.uniforms.diffuseTexture!.value).toBe(texture)
      expect(material.uniforms.textureOnly!.value).toBe(true)
      expect(material.uniforms.lighting!.value.toArray()).toEqual([0.25, 0.5, 1.5, 0.12])
      material.dispose()
    }
    texture.dispose()
  })
})
