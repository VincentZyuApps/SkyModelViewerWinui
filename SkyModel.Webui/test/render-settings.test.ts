import { describe, expect, it } from 'vitest'
import { Box3, DataTexture, Vector3 } from 'three'
import { createTexturePreview } from '../src/render-preview'
import { editRenderParameter, findBuiltInPreset, normalizeRenderSettings, restoreRenderPreferences, selectRenderPreset, visibleRenderParameter } from '../src/render-settings'

describe('render settings', () => {
  it('uses calibrated defaults for missing or invalid settings and clamps finite values', () => {
    const defaults = { textureOnly: false, mode: 'classic', clothStrength: 100, transmission: 0, ambient: 0.72, keyLight: 0.28, exposure: 0.10, warmth: 40,
      ambientWarmth: 0, keyWarmth: 0, keyAzimuth: 40.3, keyElevation: 46 }
    expect(normalizeRenderSettings(null)).toEqual(defaults)
    expect(normalizeRenderSettings({ textureOnly: true, ambient: NaN, keyLight: 4, exposure: -5, warmth: 110, keyAzimuth: -32.15, keyElevation: 120 }))
      .toEqual({ ...defaults, textureOnly: true, keyLight: 1, exposure: -2, warmth: 100, keyAzimuth: -32.2, keyElevation: 90 })
  })

  it('migrates old manual settings without losing the raw texture flag or original values', () => {
    const legacy = restoreRenderPreferences({ textureOnly: true, warmth: -25 })
    expect(legacy.settings).toMatchObject({ textureOnly: true, warmth: -25, keyElevation: 46, mode: 'classic', clothStrength: 100 })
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

  it('only exposes controls used by the active lighting and recalls custom cloth settings after a raw/preset change', () => {
    const cloth = selectRenderPreset(restoreRenderPreferences(null), 'cloth')
    expect(cloth.settings).toMatchObject({ mode: 'cloth', clothStrength: 100, exposure: 0 })
    expect(findBuiltInPreset({ ...cloth.settings, warmth: -25 })).toBe('cloth') // hidden in cloth mode
    const classic = selectRenderPreset(cloth, 'soft')
    expect(findBuiltInPreset({ ...classic.settings, clothStrength: 42 })).toBe('soft')
    for (const key of ['ambient', 'keyLight', 'warmth', 'ambientWarmth', 'keyWarmth', 'keyAzimuth', 'keyElevation', 'exposure', 'clothStrength'] as const) {
      expect(visibleRenderParameter(cloth.settings, key)).toBe(key === 'clothStrength' || key === 'exposure')
      expect(visibleRenderParameter(classic.settings, key)).toBe(key !== 'clothStrength')
    }
    const manual = editRenderParameter(editRenderParameter(cloth, 'clothStrength', 49.5), 'exposure', -0.3)
    expect(manual.settings.clothStrength).toBe(50)
    expect(findBuiltInPreset(manual.settings)).toBeUndefined()
    const raw = restoreRenderPreferences(JSON.parse(JSON.stringify({ ...manual.settings, textureOnly: true, custom: manual.custom })))
    expect(raw.settings).toEqual({ ...manual.settings, textureOnly: true })
    expect(selectRenderPreset(selectRenderPreset(raw, 'warm'), 'custom').settings).toEqual(manual.settings)
    expect(normalizeRenderSettings({ clothStrength: -1 }).clothStrength).toBe(0)
    expect(normalizeRenderSettings({ clothStrength: 120 }).clothStrength).toBe(100)
    expect(normalizeRenderSettings({ clothStrength: NaN }).clothStrength).toBe(100)
  })

  it('shares the normalized mesh light field and A/B blend across single and comparison views', () => {
    const preview = createTexturePreview(), texture = new DataTexture()
    const materials = [preview.material(texture), preview.material(texture)]
    const cloth = selectRenderPreset(restoreRenderPreferences(null), 'cloth').settings
    for (const material of materials) expect(material.uniforms.clothAmount!.value).toBe(-1)
    preview.setBounds(new Box3(new Vector3(-4, 0, 2), new Vector3(0, 8, 2)), 8)
    for (const strength of [0, 50, 100]) {
      preview.apply({ ...cloth, clothStrength: strength })
      for (const material of materials) {
        expect(material.uniforms.clothAmount!.value).toBe(strength / 100)
        expect(material.uniforms.clothField!.value.toArray()).toEqual([-2, 3.8, 2, 0.5])
      }
    }
    for (const raw of [true, false]) {
      preview.apply({ ...cloth, textureOnly: raw })
      for (const material of materials) {
        expect(material.uniforms.textureOnly!.value).toBe(raw)
        expect(material.uniforms.clothAmount!.value).toBe(1)
      }
    }
    const point = new Box3(new Vector3(1, 2, 3), new Vector3(1, 2, 3))
    for (const [radius, inverse] of [[4, 0.25], [0, 10000]]) {
      preview.setBounds(point, radius)
      for (const material of materials) expect(material.uniforms.clothField!.value.toArray()).toEqual([1, 2, 3, inverse])
    }
    materials.forEach(material => material.dispose()); texture.dispose()
  })

  it('keeps a zero-strength backlight distinct from old cloth through raw, reset and reload', () => {
    const old = restoreRenderPreferences({ clothPreview: true, clothStrength: 68, exposure: 0 })
    expect(normalizeRenderSettings({ mode: 'classic', clothPreview: true }).mode).toBe('classic')
    expect(old.settings).toMatchObject({ mode: 'cloth', transmission: 0, clothStrength: 68 })
    expect(visibleRenderParameter(old.settings, 'transmission')).toBe(false)
    const preset = selectRenderPreset(old, 'backlight')
    expect(preset.settings).toMatchObject({ mode: 'backlight', transmission: 35, clothStrength: 100, exposure: 0 })
    expect(findBuiltInPreset(preset.settings)).toBe('backlight')
    expect(visibleRenderParameter(selectRenderPreset(old, 'soft').settings, 'transmission')).toBe(false)
    const manual = editRenderParameter(preset, 'transmission', -1)
    expect(manual.settings.transmission).toBe(0)
    expect(visibleRenderParameter(manual.settings, 'transmission')).toBe(true)
    expect(findBuiltInPreset(manual.settings)).toBeUndefined()
    const raw = restoreRenderPreferences(JSON.parse(JSON.stringify({ ...manual.settings, textureOnly: true, custom: manual.custom })))
    const restored = selectRenderPreset(selectRenderPreset(raw, 'default'), 'custom')
    expect(restored.settings).toEqual(manual.settings)
    expect(selectRenderPreset(restored, 'backlight').settings.transmission).toBe(35)
    expect(editRenderParameter(preset, 'transmission', 120).settings.transmission).toBe(100)
  })

  it('bypasses transmission for raw/classic/old cloth without replacing a material', () => {
    const preview = createTexturePreview(), texture = new DataTexture(), mask = new DataTexture()
    const region = { texture: mask, profile: { outfit: '', maskTex: '', diffuseTex: '', channel: 2, maxUvV: 1 } }
    const supported = preview.material(texture, region), unsupported = preview.material(texture)
    const state = restoreRenderPreferences(null)
    for (const [id, raw, expected] of [['backlight', false, 0.35], ['backlight', true, 0], ['cloth', false, 0], ['warm', false, 0]] as const) {
      preview.apply({ ...selectRenderPreset(state, id).settings, textureOnly: raw })
      expect(supported.uniforms.transmission!.value).toBe(expected)
      expect(supported.uniforms.regionTexture!.value).toBe(mask)
      expect(supported.uniforms.regionSlot!.value.toArray()).toEqual([2, 1])
      expect(unsupported.uniforms.regionSlot!.value.x).toBe(-1)
    }
    supported.dispose(); unsupported.dispose(); mask.dispose(); texture.dispose()
  })
})
