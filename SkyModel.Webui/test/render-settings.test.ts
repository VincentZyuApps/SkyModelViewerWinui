import { describe, expect, it } from 'vitest'
import { Box3, DataTexture, Vector3 } from 'three'
import { createTexturePreview } from '../src/render-preview'
import catalog from '../src/render-lighting.json'
import { editRenderParameter, findBuiltInPreset, normalizeRenderSettings, restoreRenderPreferences, selectRenderPreset, visibleRenderParameter } from '../src/render-settings'

describe('render settings', () => {
  it('uses calibrated defaults for missing or invalid settings and clamps finite values', () => {
    const defaults = { textureOnly: false, mode: 'classic', clothStrength: 100, transmission: 0, ambient: 0.72, keyLight: 0.28, exposure: 0.10, warmth: 40,
      ambientWarmth: 0, keyWarmth: 0, keyAzimuth: 40.3, keyElevation: 46 }
    expect(normalizeRenderSettings(null)).toEqual(defaults)
    expect(normalizeRenderSettings({ textureOnly: true, ambient: NaN, keyLight: 4, exposure: -5, warmth: 110, keyAzimuth: -32.15, keyElevation: 120 }))
      .toEqual({ ...defaults, textureOnly: true, keyLight: 1, exposure: -2, warmth: 100, keyAzimuth: -32.2, keyElevation: 90 })
  })

  it.each(['dayCool', 'dayWarm', 'nightCool', 'nightWarm'] as const)('round-trips %s and applies its own light rig', id => {
    const state = selectRenderPreset(restoreRenderPreferences({ textureOnly: true }), id)
    expect(findBuiltInPreset(restoreRenderPreferences(state.settings).settings)).toBe(id)
    const preview = createTexturePreview(), texture = new DataTexture(), material = preview.material(texture)
    preview.apply(state.settings)
    expect(material.uniforms.sceneAmbient!.value.toArray()).toEqual([...catalog.scenes[id].ambient, 1])
    expect(material.uniforms.sceneEdge!.value.toArray()).toEqual([...catalog.scenes[id].edge, catalog.scenes[id].bounce])
    preview.apply(normalizeRenderSettings({ mode: 'fabric' })) // legacy material keeps its original shader
    expect(material.uniforms.sceneAmbient!.value.w).toBe(0)
    material.dispose(); texture.dispose()
  })

  it('migrates old manual settings without losing the raw texture flag or original values', () => {
    const legacy = restoreRenderPreferences({ textureOnly: true, warmth: -25 })
    expect(legacy.settings).toMatchObject({ textureOnly: true, warmth: -25, keyElevation: 46, mode: 'classic', clothStrength: 100 })
    expect(legacy.custom).toEqual({ ...legacy.settings, textureOnly: false })
    const preset = selectRenderPreset(legacy, 'default')
    expect(preset.settings.textureOnly).toBe(false)
    expect(findBuiltInPreset(preset.settings)).toBe('default')
    expect(selectRenderPreset(preset, 'custom').settings).toEqual(legacy.custom)
  })

  it('preserves the last manual settings through preset changes, reset and storage reload', () => {
    const initial = restoreRenderPreferences(null)
    expect(selectRenderPreset(initial, 'custom')).toBe(initial)
    const edited = editRenderParameter(initial, 'keyElevation', 54.87)
    expect(edited.settings.keyElevation).toBe(54.9)
    expect(findBuiltInPreset(edited.settings)).toBeUndefined()
    const reset = selectRenderPreset(edited, 'default')
    expect(reset.settings).toEqual(initial.settings)
    const reopened = restoreRenderPreferences(JSON.parse(JSON.stringify({ ...reset.settings, custom: reset.custom })))
    expect(selectRenderPreset(reopened, 'custom').settings).toEqual(edited.settings)
  })

  it.each([
    ['soft', { ambient: 0.88, keyLight: 0.12, exposure: 0, warmth: 10 }],
    ['warm', { ambient: 0.80, keyLight: 0.20, exposure: 0.05, warmth: 10, ambientWarmth: -20, keyWarmth: 75, keyElevation: 32 }],
  ] as const)('restores former %s lighting by value rather than substituting Default', (_, values) => {
    const old = restoreRenderPreferences({ mode: 'classic', ...values, textureOnly: true })
    expect(old.settings).toMatchObject({ ...values, textureOnly: true, mode: 'classic' })
    expect(findBuiltInPreset(old.settings)).toBeUndefined()
    expect(selectRenderPreset(selectRenderPreset(old, 'nightCool'), 'custom').settings).toEqual({ ...old.settings, textureOnly: false })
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
    expect(Object.keys(catalog.presets)).toEqual(['default', 'dayCool', 'dayWarm', 'nightCool', 'nightWarm'])
    const cloth = selectRenderPreset(restoreRenderPreferences(null), 'nightCool')
    expect(cloth.settings).toMatchObject({ mode: 'fabric', clothStrength: 100, transmission: 35, exposure: 0 })
    expect(findBuiltInPreset({ ...cloth.settings, warmth: -25 })).toBe('nightCool') // hidden in cloth mode
    const classic = selectRenderPreset(cloth, 'default')
    expect(findBuiltInPreset({ ...classic.settings, clothStrength: 42, transmission: 87 })).toBe('default')
    for (const key of Object.keys(catalog.controls) as (keyof typeof catalog.controls)[]) {
      expect(visibleRenderParameter(cloth.settings, key)).toBe(['clothStrength', 'transmission', 'exposure'].includes(key))
      expect(visibleRenderParameter(classic.settings, key)).toBe(!['clothStrength', 'transmission'].includes(key))
    }
    const manual = editRenderParameter(editRenderParameter(cloth, 'clothStrength', 49.5), 'exposure', -0.3)
    expect(manual.settings.clothStrength).toBe(50)
    expect(findBuiltInPreset(manual.settings)).toBeUndefined()
    const raw = restoreRenderPreferences(JSON.parse(JSON.stringify({ ...manual.settings, textureOnly: true, custom: manual.custom })))
    expect(raw.settings).toEqual({ ...manual.settings, textureOnly: true })
    expect(selectRenderPreset(selectRenderPreset(raw, 'default'), 'custom').settings).toEqual(manual.settings)
    expect(normalizeRenderSettings({ clothStrength: -1 }).clothStrength).toBe(0)
    expect(normalizeRenderSettings({ clothStrength: 120 }).clothStrength).toBe(100)
    expect(normalizeRenderSettings({ clothStrength: NaN }).clothStrength).toBe(100)
  })

  it('shares the normalized mesh light field and A/B blend across single and comparison views', () => {
    const preview = createTexturePreview(), texture = new DataTexture()
    const materials = [preview.material(texture), preview.material(texture)]
    const cloth = selectRenderPreset(restoreRenderPreferences(null), 'nightCool').settings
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

  it.each([
    [{ clothPreview: true }, 0],
    [{ mode: 'cloth', transmission: 80 }, 0], // hidden and unused by the old cloth shader
    [{ mode: 'backlight', transmission: 0 }, 0],
    [{ mode: 'backlight', transmission: 35 }, 35],
    [{ mode: 'backlight', transmission: 72 }, 72],
  ] as const)('migrates active and saved cloth independently without changing transmission: %o', (legacy, expected) => {
    expect(normalizeRenderSettings({ mode: 'classic', clothPreview: true }).mode).toBe('classic')
    const old = restoreRenderPreferences({ ...legacy, clothStrength: 68, exposure: -0.2, textureOnly: true,
      custom: { ...legacy, clothStrength: 40, exposure: 0.1, textureOnly: true } })
    expect(old.settings).toMatchObject({ mode: 'fabric', transmission: expected, clothStrength: 68, exposure: -0.2, textureOnly: true })
    expect(old.custom).toMatchObject({ mode: 'fabric', transmission: expected, clothStrength: 40, exposure: 0.1, textureOnly: false })
    expect(visibleRenderParameter(old.settings, 'transmission')).toBe(true)
    expect(restoreRenderPreferences({ ...old.settings, custom: old.custom })).toEqual(old)
  })

  it('keeps the same transmission slider at zero, through raw, reset and reload and back to 35%', () => {
    const preset = selectRenderPreset(restoreRenderPreferences(null), 'nightCool')
    expect(findBuiltInPreset(preset.settings)).toBe('nightCool')
    const manual = editRenderParameter(preset, 'transmission', -1)
    expect(manual.settings.transmission).toBe(0)
    expect(visibleRenderParameter(manual.settings, 'transmission')).toBe(true)
    expect(findBuiltInPreset(manual.settings)).toBeUndefined()
    const raw = restoreRenderPreferences(JSON.parse(JSON.stringify({ ...manual.settings, textureOnly: true, custom: manual.custom })))
    const restored = selectRenderPreset(selectRenderPreset(raw, 'default'), 'custom')
    expect(restored.settings).toEqual(manual.settings)
    expect(findBuiltInPreset(editRenderParameter(restored, 'transmission', 35).settings)).toBe('nightCool')
    expect(selectRenderPreset(restored, 'nightCool').settings.transmission).toBe(35)
    expect(editRenderParameter(preset, 'transmission', 120).settings.transmission).toBe(100)
  })

  it('bypasses transmission for raw/classic/old cloth without replacing a material', () => {
    const preview = createTexturePreview(), texture = new DataTexture(), mask = new DataTexture()
    const region = { texture: mask, profile: { outfit: '', maskTex: '', diffuseTex: '', channel: 2, maxUvV: 1 } }
    const supported = preview.material(texture, region), unsupported = preview.material(texture)
    const state = restoreRenderPreferences(null)
    const cloth = selectRenderPreset(state, 'nightCool').settings
    for (const [settings, expected] of [[cloth, 0.35], [{ ...cloth, textureOnly: true }, 0], [normalizeRenderSettings({ mode: 'cloth' }), 0],
      [{ ...state.settings, transmission: 35 }, 0]] as const) {
      preview.apply(settings)
      expect(supported.uniforms.transmission!.value).toBe(expected)
      expect(supported.uniforms.regionTexture!.value).toBe(mask)
      expect(supported.uniforms.regionSlot!.value.toArray()).toEqual([2, 1])
      expect(unsupported.uniforms.regionSlot!.value.x).toBe(-1)
    }
    supported.dispose(); unsupported.dispose(); mask.dispose(); texture.dispose()
  })
})
