import { currentLocale, t } from './i18n'

export type LoadingStage = 'DetectClient' | 'ScanFiles' | 'OpenPaks' | 'ScanPak' | 'IndexModels' | 'UpdateList'
  | 'ReadMesh' | 'ParseMesh' | 'FindMaterial' | 'ScanMaterial' | 'ReadTexture' | 'ProcessTexture' | 'PreparePreview'
  | 'ReadOutfits' | 'ParseAtlas' | 'MatchIcons'
export type LoadingProgress = { stage: LoadingStage; done?: number; total?: number; item?: string }
export type ReportLoading = (progress: LoadingProgress) => void
export const showDelay = 150
export const updateInterval = 100

export function progressValues({ done, total }: LoadingProgress) {
  if (done === undefined || !Number.isFinite(done)) return {}
  const count = Math.max(0, Math.floor(done))
  if (total === undefined || !Number.isFinite(total) || total <= 0) return { count }
  const bounded = Math.min(count, total)
  return { count: bounded, total, percent: Math.round(bounded / total * 100) }
}

export function stageText(progress: LoadingProgress) {
  const stage = t('shared.stage' + progress.stage, { item: progress.item ?? '' })
  const { count, total, percent } = progressValues(progress)
  const locale = currentLocale()
  if (total !== undefined) return t('shared.progressTotal', { stage, done: count!.toLocaleString(locale), total: total.toLocaleString(locale), percent: percent! })
  return count === undefined ? stage : t('shared.progressCount', { stage, done: count.toLocaleString(locale) })
}

export class LoadingView {
  private current?: { id: number; title: string; progress: LoadingProgress }
  private sequence = 0
  private visible = false
  private lastPaint = 0
  private showTimer?: ReturnType<typeof setTimeout>
  private updateTimer?: ReturnType<typeof setTimeout>

  private readonly paint: (current?: { title: string; progress: LoadingProgress }) => void

  constructor(paint: (current?: { title: string; progress: LoadingProgress }) => void) { this.paint = paint }

  begin(title: string, progress: LoadingProgress) {
    this.clearTimers()
    const id = ++this.sequence
    this.current = { id, title, progress }
    this.visible = false
    this.paint()
    this.showTimer = setTimeout(() => {
      if (this.current?.id !== id) return
      this.visible = true
      this.refresh()
    }, showDelay)
    return id
  }

  report(id: number, progress: LoadingProgress) {
    const current = this.current
    if (current?.id !== id) return
    const stageChanged = current.progress.stage !== progress.stage || current.progress.item !== progress.item
    current.progress = progress
    if (!this.visible) return
    const delay = updateInterval - (performance.now() - this.lastPaint)
    if (stageChanged || delay <= 0) this.refresh()
    else this.updateTimer ??= setTimeout(() => this.refresh(), delay)
  }

  refresh() {
    clearTimeout(this.updateTimer)
    this.updateTimer = undefined
    if (!this.visible || !this.current) return
    this.lastPaint = performance.now()
    this.paint(this.current)
  }

  end(id?: number) {
    if (id !== undefined && this.current?.id !== id) return
    this.clearTimers()
    this.current = undefined
    this.visible = false
    this.paint()
  }

  private clearTimers() {
    clearTimeout(this.updateTimer)
    this.updateTimer = undefined
    clearTimeout(this.showTimer)
    this.showTimer = undefined
  }
}

export function bindLoadingView(root: HTMLElement, onPaint?: (progress?: LoadingProgress) => void) {
  const title = root.querySelector<HTMLElement>('[data-loading-title]')!
  const text = root.querySelector<HTMLElement>('[data-loading-stage]')!
  const bar = root.querySelector<HTMLProgressElement>('progress')!
  return new LoadingView(current => {
    root.hidden = !current
    onPaint?.(current?.progress)
    if (!current) return
    title.textContent = t(current.title)
    text.textContent = stageText(current.progress)
    const { percent } = progressValues(current.progress)
    if (percent === undefined) bar.removeAttribute('value')
    else bar.value = percent
    bar.setAttribute('aria-label', text.textContent)
  })
}

// An animation frame may never run in a hidden tab; the timeout also lets progress continue there.
export function yieldToPaint() {
  return new Promise<void>(resolve => {
    let frame = requestAnimationFrame(() => { frame = requestAnimationFrame(finish) })
    const timer = setTimeout(finish, 100)
    function finish() { cancelAnimationFrame(frame); clearTimeout(timer); resolve() }
  })
}

export function loadingChunk() {
  let next = performance.now() + 12
  return () => {
    if (performance.now() < next) return undefined
    return yieldToPaint().then(() => { next = performance.now() + 12 })
  }
}
