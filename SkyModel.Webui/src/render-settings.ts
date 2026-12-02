import catalog from './render-lighting.json'

type Parameter = keyof typeof catalog.controls
type BuiltInPreset = keyof typeof catalog.presets
type Preset = BuiltInPreset | 'custom'
type LightingMode = 'classic' | 'fabric'
export type RenderSettings = Record<Parameter, number> & { textureOnly: boolean; mode: LightingMode; scene?: keyof typeof catalog.scenes }
type RenderPreferences = { settings: RenderSettings; custom: RenderSettings | null }
const storageKey = 'sky-model-viewer-render-settings-v1'
const controls = Object.entries(catalog.controls) as [Parameter, { min: number; max: number; step: number }][]
const builtInPresets = Object.keys(catalog.presets) as BuiltInPreset[]
const advanced = new Set<Parameter>(['ambientWarmth', 'keyWarmth', 'keyAzimuth', 'keyElevation'])

export function normalizeRenderSettings(value: unknown): RenderSettings {
  const input = asObject(value)
  const source = input.mode === 'fabric' || input.mode === 'cloth' || input.mode === 'backlight' || input.mode === 'classic'
    ? input.mode : input.clothPreview === true ? 'cloth' : 'classic'
  const mode = source === 'classic' ? 'classic' : 'fabric'
  const result: RenderSettings = { ...catalog.presets.default, textureOnly: input.textureOnly === true, mode }
  if (mode === 'fabric' && typeof input.scene === 'string' && Object.hasOwn(catalog.scenes, input.scene)) result.scene = input.scene as keyof typeof catalog.scenes
  for (const [key, { min, max, step }] of controls) {
    const candidate = input[key]
    if (typeof candidate !== 'number' || !Number.isFinite(candidate)) continue
    const clamped = Math.min(max, Math.max(min, candidate))
    const scale = Math.round(1 / step)
    result[key] = (Math.sign(clamped) * Math.round(Math.abs(clamped) * scale) / scale) || 0
  }
  // The old cloth mode never applied transmission, even if a hidden value was saved.
  if (source === 'cloth') result.transmission = 0
  return result
}

function asObject(value: unknown): Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value) ? value as Record<string, unknown> : {}
}

const presetSettings = new Map(builtInPresets.map(id => [id, normalizeRenderSettings({ ...catalog.presets[id], mode: id === 'default' ? 'classic' : 'fabric', scene: id })]))

export function visibleRenderParameter(settings: RenderSettings, key: Parameter) {
  if (key === 'exposure') return true
  const fabricOnly = key === 'clothStrength' || key === 'transmission'
  return settings.mode === 'fabric' ? fabricOnly : !fabricOnly
}

export function findBuiltInPreset(settings: RenderSettings): BuiltInPreset | undefined {
  for (const [id, preset] of presetSettings) {
    if (settings.scene === preset.scene && settings.mode === preset.mode && controls.every(([key]) => !visibleRenderParameter(settings, key) || settings[key] === preset[key])) return id
  }
}

export function restoreRenderPreferences(value: unknown): RenderPreferences {
  const settings = normalizeRenderSettings(value)
  const saved = asObject(asObject(value).custom)
  const custom = Object.keys(saved).length > 0 ? normalizeRenderSettings(saved) : !findBuiltInPreset(settings) ? settings : null
  return { settings, custom: custom && { ...custom, textureOnly: false } }
}

export function selectRenderPreset(state: RenderPreferences, name: Preset): RenderPreferences {
  const preset = name === 'custom' ? state.custom : presetSettings.get(name)
  return preset ? { ...state, settings: { ...preset, textureOnly: false } } : state
}

export function editRenderParameter(state: RenderPreferences, key: Parameter, value: number): RenderPreferences {
  const settings = normalizeRenderSettings({ ...state.settings, [key]: value })
  if (settings[key] === state.settings[key]) return state
  return { settings, custom: { ...settings, textureOnly: false } }
}

export function bindRenderSettings(onChange: (settings: RenderSettings) => void) {
  const panel = document.querySelector<HTMLElement>('#render-settings')!
  const workspace = panel.parentElement!
  const toggle = document.querySelector<HTMLButtonElement>('#render-settings-toggle')!
  const close = panel.querySelector<HTMLButtonElement>('[data-render-close]')!
  const textureOnly = panel.querySelector<HTMLInputElement>('#texture-only')!
  const rawHint = panel.querySelector<HTMLElement>('[data-render-raw-hint]')!
  const clothHint = panel.querySelector<HTMLElement>('[data-render-cloth-hint]')!
  const noRegionHint = panel.querySelector<HTMLElement>('[data-render-no-region]')!
  let applicable = false, hasRegion = false
  const advancedGroup = panel.querySelector<HTMLElement>('.render-advanced')!
  const hint = panel.querySelector<HTMLElement>('[data-render-hint]')!
  const presets = [...builtInPresets, 'custom' as const].map(id => {
    const button = document.createElement('button')
    button.type = 'button'
    button.className = 'theme'
    button.dataset.i18n = `render.preset_${id}`
    button.dataset.renderPreset = id
    panel.querySelector('[data-render-presets]')!.append(button)
    return { id, button }
  })
  const fields = controls.map(([key, { min, max, step }]) => {
    const row = document.createElement('div')
    row.className = 'render-setting-row'
    row.innerHTML = `<label id="render-label-${key}" for="render-range-${key}" data-i18n="render.${key}"></label>
      <input id="render-range-${key}" type="range" min="${min}" max="${max}" step="${step}">
      <input type="number" min="${min}" max="${max}" step="${step}" aria-labelledby="render-label-${key}">`
    panel.querySelector(advanced.has(key) ? '[data-render-advanced-fields]' : '[data-render-fields]')!.append(row)
    if (key === 'clothStrength' || key === 'transmission') row.querySelectorAll('input').forEach(input => input.setAttribute('aria-describedby', clothHint.id))
    return { key, row, range: row.querySelector<HTMLInputElement>('[type=range]')!, number: row.querySelector<HTMLInputElement>('[type=number]')! }
  })
  let state = restoreRenderPreferences(null)
  try { state = restoreRenderPreferences(JSON.parse(localStorage.getItem(storageKey) ?? 'null')) } catch { /* optional storage */ }
  let timer: number | undefined
  const save = () => {
    if (timer === undefined) return
    window.clearTimeout(timer)
    timer = undefined
    try { localStorage.setItem(storageKey, JSON.stringify({ ...state.settings, custom: state.custom })) } catch { /* optional storage */ }
  }
  window.addEventListener('pagehide', save)

  function sync() {
    const { settings } = state
    textureOnly.checked = settings.textureOnly
    rawHint.hidden = !settings.textureOnly
    clothHint.hidden = settings.mode !== 'fabric' || settings.textureOnly
    noRegionHint.hidden = clothHint.hidden || !applicable || hasRegion
    advancedGroup.hidden = settings.mode !== 'classic'
    if (settings.textureOnly) textureOnly.setAttribute('aria-describedby', rawHint.id)
    else textureOnly.removeAttribute('aria-describedby')
    for (const { key, row, range, number } of fields) {
      row.hidden = !visibleRenderParameter(settings, key)
      range.value = number.value = String(settings[key])
      range.disabled = number.disabled = settings.textureOnly
    }
    syncPresets()
  }

  function syncPresets() {
    const selected = state.settings.textureOnly ? null : findBuiltInPreset(state.settings) ?? 'custom'
    for (const { id, button } of presets) {
      button.disabled = id === 'custom' && state.custom === null
      button.setAttribute('aria-pressed', String(id === selected))
    }
  }

  function update(next: RenderPreferences) {
    if (next === state) return
    state = next
    onChange(state.settings)
    syncPresets()
    window.clearTimeout(timer)
    timer = window.setTimeout(save, 300)
  }

  for (const { key, range, number } of fields) {
    range.addEventListener('input', () => {
      update(editRenderParameter(state, key, range.valueAsNumber))
      number.value = String(state.settings[key])
    })
    number.addEventListener('input', () => {
      if (!Number.isFinite(number.valueAsNumber)) return
      update(editRenderParameter(state, key, number.valueAsNumber))
      range.value = String(state.settings[key])
    })
    number.addEventListener('change', () => { number.value = String(state.settings[key]) })
    number.addEventListener('blur', () => { number.value = String(state.settings[key]) })
  }
  textureOnly.addEventListener('change', () => {
    update({ ...state, settings: { ...state.settings, textureOnly: textureOnly.checked } }); sync()
  })
  const applyPreset = (id: Preset) => { update(selectRenderPreset(state, id)); sync() }
  for (const { id, button } of presets) button.addEventListener('click', () => applyPreset(id))
  panel.querySelector('[data-render-reset]')!.addEventListener('click', () => applyPreset('default'))

  let open = false
  function setOpen(next: boolean) {
    open = next
    workspace.classList.toggle('render-settings-open', open)
    toggle.setAttribute('aria-expanded', String(open))
    if (!open) toggle.focus({ preventScroll: true })
    panel.inert = !open
    if (open) close.focus({ preventScroll: true })
  }
  toggle.addEventListener('click', () => setOpen(!open))
  close.addEventListener('click', () => setOpen(false))
  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && !event.defaultPrevented && open && document.querySelector('#icon-panel')?.hasAttribute('hidden') && !document.querySelector(':popover-open')) {
      setOpen(false)
      event.preventDefault()
    }
  })
  sync()
  onChange(state.settings)
  return { setApplicable(next: boolean, region = false) {
    applicable = next; hasRegion = region; hint.hidden = applicable
    noRegionHint.hidden = clothHint.hidden || !applicable || hasRegion
  } }
}
