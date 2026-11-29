import type { DirectoryHandleLike } from '../client/types'
import { loadIconLibrary, type IconLibrary, type IconSource } from './library'

type SourceGetter = () => IconSource | undefined

const MAX_VISIBLE = 160

export function initIconPanel(getSource: SourceGetter): void {
  const button = document.querySelector<HTMLButtonElement>('#icons')
  const panel = document.querySelector<HTMLElement>('#icon-panel')
  const closeButton = document.querySelector<HTMLButtonElement>('#icon-close')
  const filter = document.querySelector<HTMLInputElement>('#icon-filter')
  const status = document.querySelector<HTMLElement>('#icon-status')
  const grid = document.querySelector<HTMLElement>('#icon-grid')
  if (!button || !panel || !closeButton || !filter || !status || !grid) return

  let library: IconLibrary | undefined
  let lastAssets: DirectoryHandleLike | undefined
  let request = 0

  function close() {
    panel!.hidden = true
    request += 1
  }

  function setStatus(text: string) {
    status!.textContent = text
  }

  function cardFor(name: string, type: string, season: string): { card: HTMLButtonElement; art: HTMLElement } {
    const card = document.createElement('button')
    card.type = 'button'
    card.className = 'icon-card'
    card.title = '点击下载 PNG'
    const art = document.createElement('span')
    art.className = 'icon-art'
    const title = document.createElement('strong')
    title.textContent = name
    const meta = document.createElement('span')
    meta.textContent = [type, season].filter(Boolean).join(' · ')
    card.append(art, title, meta)
    return { card, art }
  }

  function paint(art: HTMLElement, image: { width: number; height: number; rgba: Uint8ClampedArray }) {
    const canvas = document.createElement('canvas')
    canvas.width = image.width
    canvas.height = image.height
    canvas.className = 'icon-art'
    const context = canvas.getContext('2d')
    if (!context) return
    context.putImageData(new ImageData(new Uint8ClampedArray(image.rgba), image.width, image.height), 0, 0)
    art.replaceWith(canvas)
    canvas.title = '点击下载 PNG'
  }

  async function renderGrid(current: number) {
    if (!library || !library.regions) {
      grid!.replaceChildren()
      return
    }
    const query = filter!.value.trim().toLowerCase()
    const matching = library.entries.filter((entry) => {
      if (!library!.regions?.has(entry.icon)) return false
      if (!query) return true
      return `${entry.name} ${entry.type} ${entry.season}`.toLowerCase().includes(query)
    })
    const visible = matching.slice(0, MAX_VISIBLE)
    setStatus(`${library.message}${matching.length > visible.length ? `｜当前显示前 ${visible.length} 个，可继续筛选` : ''}`)
    grid!.replaceChildren()
    const tasks: Array<{ card: HTMLButtonElement; art: HTMLElement; icon: string; name: string }> = []
    for (const entry of visible) {
      const { card, art } = cardFor(entry.name, entry.type, entry.season)
      card.addEventListener('click', () => {
        const canvas = card.querySelector('canvas')
        if (!canvas) return
        canvas.toBlob((blob) => {
          if (!blob) return
          const url = URL.createObjectURL(blob)
          const link = document.createElement('a')
          link.href = url
          link.download = `${entry.name}.png`
          link.click()
          setTimeout(() => URL.revokeObjectURL(url), 5000)
        })
      })
      grid!.append(card)
      tasks.push({ card, art, icon: entry.icon, name: entry.name })
    }

    let next = 0
    const worker = async () => {
      while (next < tasks.length && current === request) {
        const task = tasks[next++]
        const image = await library!.render(task.icon, 96)
        if (current !== request) return
        if (image) paint(task.art, image)
        else task.art.textContent = '—'
      }
    }
    await Promise.all([worker(), worker()])
  }

  async function load() {
    const source = getSource()
    if (!source) {
      setStatus('请先选择 Sky 安装目录（Steam 或网易国服）。')
      grid!.replaceChildren()
      return
    }
    const current = ++request
    if (library && lastAssets === source.assets) {
      setStatus(library.message)
      await renderGrid(current)
      return
    }
    setStatus('正在读取客户端图标资源...')
    grid!.replaceChildren()
    try {
      const loaded = await loadIconLibrary(source)
      if (current !== request) return
      library = loaded
      lastAssets = source.assets
      setStatus(loaded.message)
      await renderGrid(current)
    } catch (error) {
      if (current !== request) return
      library = undefined
      lastAssets = undefined
      setStatus(error instanceof Error ? error.message : String(error))
      grid!.replaceChildren()
    }
  }

  button.addEventListener('click', () => {
    panel.hidden = false
    filter!.value = ''
    filter!.focus()
    void load()
  })
  closeButton.addEventListener('click', close)
  panel.querySelector('[data-icon-close]')?.addEventListener('click', close)
  filter.addEventListener('input', () => {
    if (!library) return
    void renderGrid(request)
  })
  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape' && !panel.hidden) close()
  })
}
