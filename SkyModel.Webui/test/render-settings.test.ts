import { describe, expect, it } from 'vitest'
import { DataTexture } from 'three'
import { createTexturePreview } from '../src/render-preview'
import { editRenderParameter, findBuiltInPreset, normalizeRenderSettings, restoreRenderPreferences, selectRenderPreset } from '../src/render-settings'

describe('render settings', () => {
  it('uses calibrated defaults for missing or invalid settings and clamps finite values', () => {
    const defaults = { textureOnly: false, ambient: 0.72, keyLight: 0.28, exposure: 0.10, warmth: 40,
      ambientWarmth: 0, keyWarmth: 0, keyAzimuth: 40.3, keyElevation: 46 }
    expect(normalizeRenderSettings(null)).toEqual(defaults)
    expect(normalizeRenderSettings({ textureOnly: true, ambient: NaN, keyLight: 4, exposure: -5, warmth: 110, keyAzimuth: -32.15, keyElevation: 120 }))
      .toEqual({ ...defaults, textureOnly: true, keyLight: 1, exposure: -2, warmth: 100, keyAzimuth: -32.2, keyElevation: 90 })
  })

  it('migrates old manual settings without losing the raw texture flag or original values', () => {
    const legacy = restoreRenderPreferences({ textureOnly: true, warmth: -25 })
    expect(legacy.settings).toMatchObject({ textureOnly: true, warmth: -25, keyElevation: 46 })
    expect(legacy.custom).toEqual({ ...legacy.settings, textureOnly: false })
    const preset = selectRenderPreset(legacy, 'soft')
    expect(preset.settings.textureOnly).toBe(false)
    expect(findBuiltInPreset(preset.settings)).toBe('soft')
    expect(selectRenderPreset(preset, 'custom').settings).toEqual(legacy.custom)
  })

  it('preserves the last manual settings through preset changes, reset and storage reload', () => {
    const initial = restoreRenderPreferences(null)
    expect(selectRenderPreset(initial, 'custom')).toBe(initial)
    const warm = selectRenderPreset(initial, 'warm')
    const edited = editRenderParameter(warm, 'keyElevation', 54.87)
    expect(edited.settings.keyElevation).toBe(54.9)
    expect(findBuiltInPreset(edited.settings)).toBeUndefined()
    const reset = selectRenderPreset(edited, 'default')
    expect(reset.settings).toEqual(initial.settings)
    const reopened = restoreRenderPreferences(JSON.parse(JSON.stringify({ ...reset.settings, custom: reset.custom })))
    expect(selectRenderPreset(reopened, 'custom').settings).toEqual(edited.settings)
  })

  it('updates existing texture materials in place across viewports without replacing the texture', () => {
    const preview = createTexturePreview(), texture = new DataTexture()
    const single = preview.material(texture), comparison = preview.material(texture)
    const initialLighting = single.uniforms.lighting!.value.toArray()
    expect(initialLighting.slice(0, 3)).toEqual([0.72, 0.28, 0.10])
    expect(initialLighting[3]).toBeCloseTo(0.048)
    expect(single.uniforms.keyDirection!.value.y).toBeCloseTo(0.72 / Math.hypot(0.45, 0.72, 0.53))
    preview.apply({ ...normalizeRenderSettings(null), textureOnly: true, ambient: 0.25, keyLight: 0.5, exposure: 1.5, warmth: 100,
      ambientWarmth: -20, keyWarmth: 75, keyAzimuth: 90, keyElevation: 30 })
    for (const material of [single, comparison]) {
      expect(material.uniforms.diffuseTexture!.value).toBe(texture)
      expect(material.uniforms.textureOnly!.value).toBe(true)
      expect(material.uniforms.lighting!.value.toArray()).toEqual([0.25, 0.5, 1.5, 0.12])
      expect(material.uniforms.lightTints!.value.x).toBeCloseTo(-0.06)
      expect(material.uniforms.lightTints!.value.y).toBeCloseTo(0.225)
      expect(material.uniforms.keyDirection!.value.x).toBeCloseTo(Math.sqrt(3) / 2)
      expect(material.uniforms.keyDirection!.value.y).toBeCloseTo(0.5)
      expect(material.uniforms.keyDirection!.value.z).toBeCloseTo(0)
      material.dispose()
    }
    texture.dispose()
  })
})
