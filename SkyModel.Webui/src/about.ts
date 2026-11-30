import { t } from './i18n'

declare const __APP_VERSION__: string
const project = 'https://github.com/VincentZyuApps/SkyModelViewerWinuiAndWebui'

export function initAbout() {
  const button = document.querySelector<HTMLButtonElement>('#about')!
  const popup = document.querySelector<HTMLElement>('#about-popover')!
  function position() {
    const anchor = button.getBoundingClientRect()
    popup.style.top = `${anchor.bottom + 6}px`
    popup.style.left = `${Math.max(8, Math.min(anchor.left, window.innerWidth - popup.offsetWidth - 8))}px`
  }
  const notice = popup.querySelector<HTMLAnchorElement>('#about-notice')!
  function refresh() {
    if (popup.hidden) return
    notice.href = project + (document.documentElement.lang === 'en-US'
      ? '/blob/main/README.en-us.md#legal-notice'
      : '/blob/main/README.md#legal-notice')
    position()
  }
  function close(restoreFocus = false) {
    if (popup.hidden) return
    popup.hidden = true
    button.setAttribute('aria-expanded', 'false')
    if (restoreFocus) button.focus()
  }
  popup.querySelector('#about-version')!.textContent = `Sky Model Viewer · v${__APP_VERSION__}`
  popup.querySelector<HTMLAnchorElement>('#about-project')!.href = project
  button.addEventListener('click', () => {
    if (!popup.hidden) { close(); return }
    popup.hidden = false
    button.setAttribute('aria-expanded', 'true')
    popup.setAttribute('aria-label', t('shared.about'))
    refresh()
    popup.focus()
  })
  popup.querySelector('button')!.addEventListener('click', () => close(true))
  document.addEventListener('pointerdown', event => {
    if (event.target instanceof Node && !popup.contains(event.target) && !button.contains(event.target)) close()
  })
  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && !popup.hidden) { event.stopPropagation(); close(true) }
  })
  window.addEventListener('resize', refresh)
  return refresh
}
