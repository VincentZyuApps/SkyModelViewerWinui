import type { DirectoryHandleLike } from '../client/types'
import type { IconImage, OutfitEntry } from './atlas'
import type { IconLibrary, IconSource } from './library'
import { applyLocale, formatMessage, msg, t, type Message } from '../i18n'
import { pageWindow, renderPagination } from '../pagination'

type SourceGetter = () => IconSource | undefined

const ICON_PAGE_SIZE = 100

type CardTask = {
  card: HTMLDivElement
  art: HTMLElement
  entry: OutfitEntry
  copyButton: HTMLButtonElement
  downloadButton: HTMLButtonElement
}

export function initIconPanel(getSource: SourceGetter, getLibrary: () => Promise<IconLibrary>, onPick?: (entry: OutfitEntry) => void) {
  const button = document.querySelector<HTMLButtonElement>('#icons')
  const panel = document.querySelector<HTMLElement>('#icon-panel')
  const closeButton = document.querySelector<HTMLButtonElement>('#icon-close')
  const filter = document.querySelector<HTMLInputElement>('#icon-filter')
  const status = document.querySelector<HTMLElement>('#icon-status')
  const feedback = document.querySelector<HTMLElement>('#icon-feedback')
  const grid = document.querySelector<HTMLElement>('#icon-grid')
  const pagination = document.querySelector<HTMLElement>('#icon-pagination')
  if (!button || !panel || !closeButton || !filter || !status || !feedback || !grid || !pagination) return

  let library: IconLibrary | undefined
  let lastAssets: DirectoryHandleLike | undefined
  let request = 0
  let page = 1
  let pages = 0
  let feedbackTimer: number | undefined
  let statusMessages: Message[] = []
  let feedbackMessage: Message = ''

  function close() {
    panel!.hidden = true
    request += 1
    clearGrid()
  }

  function setStatus(...messages: Message[]) {
    statusMessages = messages
    status!.textContent = messages.map(formatMessage).join(' · ')
  }

  function flash(text: Message, bad = false) {
    feedbackMessage = text
    feedback!.hidden = false
    feedback!.textContent = formatMessage(text)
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

  function actionButton(key: string, disabled = false): HTMLButtonElement {
    const action = document.createElement('button')
    action.type = 'button'
    action.className = 'icon-action'
    action.dataset.i18n = key
    action.textContent = t(key)
    action.disabled = disabled
    return action
  }

  function cardFor(entry: OutfitEntry): CardTask {
    const card = document.createElement('div')
    card.className = 'icon-card'
    card.dataset.i18nAttrs = 'title:shared.loadIconModel'
    card.title = t('shared.loadIconModel')
    const art = document.createElement('span')
    art.className = 'icon-art'
    const title = document.createElement('strong')
    title.textContent = entry.name
    title.title = entry.name
    const meta = document.createElement('span')
    meta.textContent = [entry.type, entry.season].filter(Boolean).join(' · ')
    const actions = document.createElement('div')
    actions.className = 'icon-actions'
    const jsonButton = actionButton('shared.copyJson')
    const copyButton = actionButton('shared.copyImage', true)
    const downloadButton = actionButton('shared.saveImage', true)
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
      flash(msg('shared.jsonCopied', { name: entry.name }))
    } catch (error) {
      flash(msg('shared.jsonFailed', { error: error instanceof Error ? error.message : String(error) }), true)
    }
  }

  async function copyImage(card: HTMLDivElement, entry: OutfitEntry) {
    const canvas = canvasFor(card)
    if (!canvas) {
      flash(msg('shared.noIconImage'), true)
      return
    }
    try {
      if (!('clipboard' in navigator) || typeof ClipboardItem === 'undefined') {
        throw new Error('当前浏览器不支持复制图片，请使用下载')
      }
      const blob = await canvasBlob(canvas)
      if (!blob) throw new Error('图片编码失败')
      await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })])
      flash(msg('shared.imageCopied', { name: entry.name }))
    } catch (error) {
      flash(msg('shared.copyImageFailed', { error: error instanceof Error ? error.message : String(error) }), true)
    }
  }

  async function downloadImage(card: HTMLDivElement, entry: OutfitEntry) {
    const canvas = canvasFor(card)
    if (!canvas) {
      flash(msg('shared.noIconImage'), true)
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
      flash(msg('shared.imageSaved', { name: entry.name }))
    } catch (error) {
      flash(msg('shared.saveImageFailed', { error: error instanceof Error ? error.message : String(error) }), true)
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

  function updatePagination() {
    renderPagination(pagination!, page, pages, (next) => {
      page = next
      void renderGrid(++request)
    })
  }

  function clearGrid() {
    grid!.replaceChildren()
    pages = 0
    updatePagination()
  }

  async function renderGrid(current: number) {
    const currentLibrary = library
    if (!currentLibrary) return
    const query = filter!.value.trim().toLowerCase()
    const matching = currentLibrary.entries.filter((entry) => {
      if (!currentLibrary.supports(entry.icon)) return false
      if (!query) return true
      return `${entry.name} ${entry.type} ${entry.season}`.toLowerCase().includes(query)
    })
    const bounds = pageWindow(matching.length, ICON_PAGE_SIZE, page)
    page = bounds.page
    pages = bounds.pages
    const visible = matching.slice(bounds.start, bounds.end)
    const count = pages === 0 ? msg('shared.iconCount', { count: 0 })
      : msg('shared.iconIndexPage', { page, pages, shown: visible.length, count: matching.length.toLocaleString() })
    if (currentLibrary.regions) setStatus(count)
    else if (currentLibrary.kind === 'netease') setStatus(msg('web.iconRemoteFallback'), count)
    else setStatus(msg('shared.noIconMapping'))
    grid!.replaceChildren()
    const tasks: CardTask[] = []
    for (const entry of visible) {
      const task = cardFor(entry)
      grid!.append(task.card)
      tasks.push(task)
    }
    grid!.scrollTop = 0
    updatePagination()

    let next = 0
    const worker = async () => {
      while (next < tasks.length && current === request) {
        const task = tasks[next++]
        const image = await currentLibrary.render(task.entry.icon, 96)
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
      setStatus(msg('shared.noClient'))
      clearGrid()
      return
    }
    const current = ++request
    if (library && lastAssets === source.assets) {
      await renderGrid(current)
      return
    }
    setStatus(msg('shared.iconsLoading'))
    clearGrid()
    try {
      const loaded = await getLibrary()
      if (current !== request || getSource()?.assets !== source.assets) return
      library = loaded
      lastAssets = source.assets
      await renderGrid(current)
    } catch (error) {
      if (current !== request) return
      library = undefined
      lastAssets = undefined
      setStatus(msg('shared.iconsFailed', { error: error instanceof Error ? error.message : String(error) }))
      clearGrid()
    }
  }

  button.addEventListener('click', () => {
    panel!.hidden = false
    page = 1
    filter!.value = ''
    filter!.focus()
    void load()
  })
  closeButton.addEventListener('click', close)
  panel.querySelector('[data-icon-close]')?.addEventListener('click', close)
  filter.addEventListener('input', () => {
    page = 1
    if (!library) return
    void renderGrid(++request)
  })
  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape' && !panel!.hidden) close()
  })
  return {
    invalidate() { close(); library = undefined; lastAssets = undefined },
    refreshLocale() {
      applyLocale(panel)
      setStatus(...statusMessages)
      updatePagination()
      if (!feedback.hidden) feedback.textContent = formatMessage(feedbackMessage)
    },
  }
}
