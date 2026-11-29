import type { DirectoryHandleLike } from '../client/types'
import type { IconImage, OutfitEntry } from './atlas'
import { loadIconLibrary, type IconLibrary, type IconSource } from './library'

type SourceGetter = () => IconSource | undefined

const MAX_VISIBLE = 160

type CardTask = {
  card: HTMLDivElement
  art: HTMLElement
  entry: OutfitEntry
  copyButton: HTMLButtonElement
  downloadButton: HTMLButtonElement
}

export function initIconPanel(getSource: SourceGetter, onPick?: (entry: OutfitEntry) => void): void {
  const button = document.querySelector<HTMLButtonElement>('#icons')
  const panel = document.querySelector<HTMLElement>('#icon-panel')
  const closeButton = document.querySelector<HTMLButtonElement>('#icon-close')
  const filter = document.querySelector<HTMLInputElement>('#icon-filter')
  const status = document.querySelector<HTMLElement>('#icon-status')
  const feedback = document.querySelector<HTMLElement>('#icon-feedback')
  const grid = document.querySelector<HTMLElement>('#icon-grid')
  if (!button || !panel || !closeButton || !filter || !status || !feedback || !grid) return

  let library: IconLibrary | undefined
  let lastAssets: DirectoryHandleLike | undefined
  let request = 0
  let feedbackTimer: number | undefined

  function close() {
    panel!.hidden = true
    request += 1
  }

  function setStatus(text: string) {
    status!.textContent = text
  }

  function flash(text: string, bad = false) {
    feedback!.hidden = false
    feedback!.textContent = text
    feedback!.classList.toggle('bad', bad)
    window.clearTimeout(feedbackTimer)
    feedbackTimer = window.setTimeout(() => {
      feedback!.hidden = true
      feedback!.textContent = ''
    }, 2200)
  }

  function safeName(value: string): string {
    return value.replace(/[<>:"/\\|?*\u0000-\u001f]/g, '_').trim() || 'icon'
  }

  function actionButton(label: string, title: string, disabled = false): HTMLButtonElement {
    const action = document.createElement('button')
    action.type = 'button'
    action.className = 'icon-action'
    action.textContent = label
    action.title = title
    action.disabled = disabled
    return action
  }

  function cardFor(entry: OutfitEntry): CardTask {
    const card = document.createElement('div')
    card.className = 'icon-card'
    card.title = `${entry.name}｜点击加载对应模型`
    const art = document.createElement('span')
    art.className = 'icon-art'
    const title = document.createElement('strong')
    title.textContent = entry.name
    title.title = entry.name
    const meta = document.createElement('span')
    meta.textContent = [entry.type, entry.season].filter(Boolean).join(' · ')
    const actions = document.createElement('div')
    actions.className = 'icon-actions'
    const jsonButton = actionButton('复制 JSON', '复制 JSON 信息')
    const copyButton = actionButton('复制图片', '复制图片', true)
    const downloadButton = actionButton('下载图片', '下载图片', true)
    actions.append(jsonButton, copyButton, downloadButton)
    card.append(art, title, meta, actions)

    card.addEventListener('click', (event) => {
      if ((event.target as HTMLElement | null)?.closest('button')) return
      close()
      onPick?.(entry)
    })
    jsonButton.addEventListener('click', () => { void copyJson(entry) })
    copyButton.addEventListener('click', () => { void copyImage(card, entry) })
    downloadButton.addEventListener('click', () => { void downloadImage(card, entry) })
    return { card, art, entry, copyButton, downloadButton }
  }

  function canvasFor(card: HTMLDivElement): HTMLCanvasElement | null {
    return card.querySelector<HTMLCanvasElement>('canvas')
  }

  function canvasBlob(canvas: HTMLCanvasElement): Promise<Blob | null> {
    return new Promise((resolve) => canvas.toBlob((blob) => resolve(blob), 'image/png'))
  }

  async function copyJson(entry: OutfitEntry) {
    const region = library?.regions?.get(entry.icon)
    const payload = {
      name: entry.name,
      icon: entry.icon,
      type: entry.type,
      season: entry.season,
      mesh: entry.mesh,
      atlas: region?.atlas ?? '',
      uv: region?.uv ?? null,
    }
    const text = JSON.stringify(payload, null, 2)
    try {
      if (navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(text)
      } else {
        const area = document.createElement('textarea')
        area.value = text
        area.style.position = 'fixed'
        area.style.opacity = '0'
        document.body.append(area)
        area.select()
        const copied = document.execCommand('copy')
        area.remove()
        if (!copied) throw new Error('浏览器拒绝复制')
      }
      flash(`已复制 JSON：${entry.name}`)
    } catch (error) {
      flash(`复制 JSON 失败：${error instanceof Error ? error.message : String(error)}`, true)
    }
  }

  async function copyImage(card: HTMLDivElement, entry: OutfitEntry) {
    const canvas = canvasFor(card)
    if (!canvas) {
      flash('图标尚未渲染完成', true)
      return
    }
    try {
      if (!('clipboard' in navigator) || typeof ClipboardItem === 'undefined') {
        throw new Error('当前浏览器不支持复制图片，请使用下载')
      }
      const blob = await canvasBlob(canvas)
      if (!blob) throw new Error('图片编码失败')
      await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })])
      flash(`已复制图片：${entry.name}`)
    } catch (error) {
      flash(`复制图片失败：${error instanceof Error ? error.message : String(error)}`, true)
    }
  }

  async function downloadImage(card: HTMLDivElement, entry: OutfitEntry) {
    const canvas = canvasFor(card)
    if (!canvas) {
      flash('图标尚未渲染完成', true)
      return
    }
    try {
      const blob = await canvasBlob(canvas)
      if (!blob) throw new Error('图片编码失败')
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `${safeName(entry.name)}.png`
      link.click()
      setTimeout(() => URL.revokeObjectURL(url), 5000)
      flash(`已下载图片：${entry.name}`)
    } catch (error) {
      flash(`下载图片失败：${error instanceof Error ? error.message : String(error)}`, true)
    }
  }

  function paint(art: HTMLElement, image: IconImage) {
    const canvas = document.createElement('canvas')
    canvas.width = image.width
    canvas.height = image.height
    canvas.className = 'icon-art'
    const context = canvas.getContext('2d')
    if (!context) return
    context.putImageData(new ImageData(new Uint8ClampedArray(image.rgba), image.width, image.height), 0, 0)
    art.replaceWith(canvas)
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
    const tasks: CardTask[] = []
    for (const entry of visible) {
      const task = cardFor(entry)
      grid!.append(task.card)
      tasks.push(task)
    }

    let next = 0
    const worker = async () => {
      while (next < tasks.length && current === request) {
        const task = tasks[next++]
        const image = await library!.render(task.entry.icon, 96)
        if (current !== request) return
        if (image) {
          paint(task.art, image)
          task.copyButton.disabled = false
          task.downloadButton.disabled = false
        } else {
          task.art.textContent = '—'
        }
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
    panel!.hidden = false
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
    if (event.key === 'Escape' && !panel!.hidden) close()
  })
}
