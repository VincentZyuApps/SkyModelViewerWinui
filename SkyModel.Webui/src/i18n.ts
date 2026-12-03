import { parse } from 'yaml'
import zhCN from '../locales/zh-CN.yaml?raw'
import zhTW from '../locales/zh-TW.yaml?raw'
import enUS from '../locales/en-US.yaml?raw'

export const languages = { 'zh-CN': '简体中文', 'zh-TW': '繁體中文', 'en-US': 'English' } as const
type Locale = keyof typeof languages
type Bundle = Record<string, Record<string, string>>
export const bundles: Record<Locale, Bundle> = { 'zh-CN': parse(zhCN), 'zh-TW': parse(zhTW), 'en-US': parse(enUS) }
const storageKey = 'sky-model-viewer-locale'
let locale: Locale = 'zh-CN'
export const currentLocale = () => locale

export function setLocale(id: string | null): Locale {
  locale = id !== null && Object.hasOwn(bundles, id) ? id as Locale : 'zh-CN'
  return locale
}

export function initLocale() {
  try { setLocale(localStorage.getItem(storageKey)) } catch { /* storage is optional */ }
  return locale
}

export function saveLocale(id: string) {
  const selected = setLocale(id)
  try { localStorage.setItem(storageKey, selected) } catch { /* storage is optional */ }
}

type Variables = { [name: string]: Message | number }
export type Message = string | { key: string; vars?: Variables }
export const msg = (key: string, vars?: Variables): Message => ({ key, vars })
export const formatMessage = (message: Message) => typeof message === 'string' ? message : t(message.key, message.vars)

export function t(key: string, vars?: Variables): string {
  const [section, name] = key.split('.', 2)
  const value = bundles[locale][section]?.[name] ?? bundles['zh-CN'][section]?.[name] ?? key
  if (!vars) return value
  return value.replace(/\{(\w+)\}/g, (original, variable) => {
    if (!Object.hasOwn(vars, variable)) return original
    const replacement = vars[variable]
    return typeof replacement === 'number' ? String(replacement) : formatMessage(replacement)
  })
}

export function applyLocale(root: ParentNode = document) {
  document.documentElement.lang = locale
  for (const element of root.querySelectorAll<HTMLElement>('[data-i18n]')) element.textContent = t(element.dataset.i18n!)
  for (const element of root.querySelectorAll<HTMLElement>('[data-i18n-attrs]')) {
    for (const pair of element.dataset.i18nAttrs!.split(';')) {
      const [attribute, key] = pair.split(':')
      element.setAttribute(attribute, t(key))
    }
  }
}
