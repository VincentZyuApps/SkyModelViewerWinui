import { t } from './i18n'

export function pageWindow(count: number, pageSize: number, requestedPage: number) {
  const pages = Math.ceil(count / pageSize)
  const page = Math.max(1, Math.min(requestedPage, pages))
  const start = (page - 1) * pageSize
  return { page, pages, start, end: Math.min(start + pageSize, count) }
}

export function pageSequence(current: number, total: number): Array<number | '…'> {
  if (total <= 7) return Array.from({ length: total }, (_, index) => index + 1)
  const pages = new Set([1, total, current - 1, current, current + 1])
  if (current <= 2) pages.add(2).add(3)
  if (current >= total - 2) pages.add(total - 1).add(total - 2).add(total - 3)
  const sorted = [...pages].filter((value) => value >= 1 && value <= total).sort((a, b) => a - b)
  const result: Array<number | '…'> = []
  let previous = 0
  for (const value of sorted) {
    if (previous && value - previous > 1) result.push('…')
    result.push(value)
    previous = value
  }
  return result
}

export function renderPagination(target: HTMLElement, page: number, pages: number, onPageChange: (page: number) => void) {
  target.replaceChildren()
  target.hidden = pages === 0
  if (target.hidden) return

  function appendButton(label: string, destination: number, disabled: boolean, active = false) {
    const button = document.createElement('button')
    button.type = 'button'
    button.className = `page-btn${active ? ' active' : ''}`
    button.textContent = label
    button.disabled = disabled
    if (active) button.setAttribute('aria-current', 'page')
    else button.addEventListener('click', () => onPageChange(destination))
    target.append(button)
  }

  appendButton(t('shared.previous'), page - 1, page <= 1)
  for (const item of pageSequence(page, pages)) {
    if (item === '…') {
      const gap = document.createElement('span')
      gap.className = 'page-gap'
      gap.textContent = item
      target.append(gap)
    } else {
      appendButton(String(item), item, false, item === page)
    }
  }
  appendButton(t('shared.next'), page + 1, page >= pages)
}
