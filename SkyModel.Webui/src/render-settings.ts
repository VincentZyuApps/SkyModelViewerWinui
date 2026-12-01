export const renderControls = {
  ambient: { min: 0, max: 1, step: 0.01, initial: 0.72 },
  keyLight: { min: 0, max: 1, step: 0.01, initial: 0.28 },
  exposure: { min: -2, max: 2, step: 0.01, initial: 0.10 },
  warmth: { min: -100, max: 100, step: 1, initial: 40 },
} as const

type Parameter = keyof typeof renderControls
export type RenderSettings = Record<Parameter, number> & { textureOnly: boolean }
const storageKey = 'sky-model-viewer-render-settings-v1'

export function normalizeRenderSettings(value: unknown): RenderSettings {
  const input = (typeof value === 'object' && value !== null ? value : {}) as Partial<RenderSettings>
  const read = (key: Parameter) => {
    const candidate = input[key], { min, max, initial } = renderControls[key]
    if (typeof candidate !== 'number' || !Number.isFinite(candidate)) return initial
    const clamped = Math.min(max, Math.max(min, candidate))
    const scale = key === 'warmth' ? 1 : 100
    return Math.sign(clamped) * Math.round(Math.abs(clamped) * scale) / scale
  }
  return { textureOnly: input.textureOnly === true, ambient: read('ambient'), keyLight: read('keyLight'), exposure: read('exposure'), warmth: read('warmth') }
}

export function bindRenderSettings(onChange: (settings: RenderSettings) => void) {
  const panel = document.querySelector<HTMLElement>('#render-settings')!
  const workspace = panel.parentElement!
  const toggle = document.querySelector<HTMLButtonElement>('#render-settings-toggle')!
  const close = panel.querySelector<HTMLButtonElement>('[data-render-close]')!
  const textureOnly = panel.querySelector<HTMLInputElement>('#texture-only')!
  const hint = panel.querySelector<HTMLElement>('[data-render-hint]')!
  const fields = Object.entries(renderControls).map(([key, { min, max, step }]) => {
    const row = document.createElement('div')
    row.className = 'render-setting-row'
    row.innerHTML = `<label id="render-label-${key}" for="render-range-${key}" data-i18n="render.${key}"></label>
      <input id="render-range-${key}" type="range" min="${min}" max="${max}" step="${step}">
      <input type="number" min="${min}" max="${max}" step="${step}" aria-labelledby="render-label-${key}">`
    panel.querySelector('[data-render-fields]')!.append(row)
    return { key: key as Parameter, range: row.querySelector<HTMLInputElement>('[type=range]')!, number: row.querySelector<HTMLInputElement>('[type=number]')! }
  })
  let settings = normalizeRenderSettings(null)
  try { settings = normalizeRenderSettings(JSON.parse(localStorage.getItem(storageKey) ?? 'null')) } catch { /* optional storage */ }
  let timer: number | undefined
  const save = () => {
    if (timer === undefined) return
    window.clearTimeout(timer)
    timer = undefined
    try { localStorage.setItem(storageKey, JSON.stringify(settings)) } catch { /* optional storage */ }
  }
  window.addEventListener('pagehide', save)

  function sync() {
    textureOnly.checked = settings.textureOnly
    for (const { key, range, number } of fields) {
      range.value = number.value = String(settings[key])
      range.disabled = number.disabled = settings.textureOnly
    }
  }

  function update(next: unknown) {
    settings = normalizeRenderSettings(next)
    onChange(settings)
    window.clearTimeout(timer)
    timer = window.setTimeout(save, 300)
  }

  for (const { key, range, number } of fields) {
    range.addEventListener('input', () => {
      update({ ...settings, [key]: range.valueAsNumber })
      number.value = String(settings[key])
    })
    number.addEventListener('input', () => {
      if (!Number.isFinite(number.valueAsNumber)) return
      update({ ...settings, [key]: number.valueAsNumber })
      range.value = String(settings[key])
    })
    number.addEventListener('change', () => { number.value = String(settings[key]) })
    number.addEventListener('blur', () => { number.value = String(settings[key]) })
  }
  textureOnly.addEventListener('change', () => { update({ ...settings, textureOnly: textureOnly.checked }); sync() })
  panel.querySelector('[data-render-reset]')!.addEventListener('click', () => { update(null); sync() })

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
  onChange(settings)
  return { setApplicable: (applicable: boolean) => { hint.hidden = applicable } }
}
