import { applyLocale } from './i18n'
import { clampProportion, previewViews, proportionLimits, proportionPresets, type PreviewProportions, type PreviewView } from './preview-view'

export function bindPreviewView(
  panel: HTMLElement,
  setProportions: (value: PreviewProportions) => void,
  snapView: (direction: PreviewView) => void,
) {
  let proportions = proportionPresets.default
  const directions = panel.querySelector('[data-preview-directions]')!
  const buttons = previewViews.map((direction) => {
    const button = document.createElement('button')
    button.type = 'button'
    button.className = 'theme'
    button.dataset.i18n = `render.view${direction[0]!.toUpperCase()}${direction.slice(1)}`
    button.dataset.previewView = direction
    button.disabled = true
    button.addEventListener('click', () => snapView(direction))
    directions.append(button)
    return button
  })
  const fields = (['width', 'depth'] as const).map((key) => {
    const row = document.createElement('div')
    row.className = 'render-setting-row'
    const { min, max } = proportionLimits
    row.innerHTML = `<label id="preview-${key}-label" for="preview-${key}" data-i18n="render.proportion${key === 'width' ? 'Width' : 'Depth'}"></label>
      <input id="preview-${key}" type="range" min="${min}" max="${max}" step="1">
      <input id="preview-${key}-value" type="number" min="${min}" max="${max}" step="1" aria-labelledby="preview-${key}-label">`
    panel.querySelector('[data-preview-proportions]')!.append(row)
    return { key, range: row.querySelector<HTMLInputElement>('[type=range]')!, number: row.querySelector<HTMLInputElement>('[type=number]')! }
  })
  const presets = (['default', 'original'] as const).map(id => {
    const button = panel.querySelector<HTMLButtonElement>(`[data-proportion-preset="${id}"]`)!
    button.addEventListener('click', () => {
      update(proportionPresets[id])
      syncFields()
    })
    return { button, value: proportionPresets[id] }
  })
  function syncFields() {
    for (const { key, range, number } of fields) range.value = number.value = String(proportions[key])
  }
  function syncPresets() {
    for (const { button, value } of presets) {
      button.setAttribute('aria-pressed', String(value.width === proportions.width && value.depth === proportions.depth))
    }
  }
  function update(next: PreviewProportions) {
    if (next.width === proportions.width && next.depth === proportions.depth) return
    proportions = next
    setProportions(next)
    syncPresets()
  }
  for (const { key, range, number } of fields) {
    range.addEventListener('input', () => {
      update({ ...proportions, [key]: clampProportion(range.valueAsNumber, proportions[key]) })
      number.value = String(proportions[key])
    })
    number.addEventListener('input', () => {
      if (!Number.isFinite(number.valueAsNumber)) return
      update({ ...proportions, [key]: clampProportion(number.valueAsNumber, proportions[key]) })
      range.value = String(proportions[key])
    })
    number.addEventListener('change', syncFields)
    number.addEventListener('blur', syncFields)
  }
  applyLocale(panel)
  syncFields()
  syncPresets()
  return { setHasModel(hasModel: boolean) { for (const button of buttons) button.disabled = !hasModel } }
}
