import { afterEach, describe, expect, it } from 'vitest'
import { bundles, formatMessage, msg, setLocale, t } from '../src/i18n'

afterEach(() => setLocale(null))

describe('shared locale files', () => {
  it('keeps translation keys and placeholders aligned across languages', () => {
    const signature = (bundle: (typeof bundles)['zh-CN']) => Object.fromEntries(
      Object.entries(bundle).flatMap(([section, entries]) => Object.entries(entries).map(([key, text]) => {
        expect(typeof text).toBe('string')
        return [`${section}.${key}`, [...text.matchAll(/\{(\w+)\}/g)].map(match => match[1]).sort()]
      })),
    )
    expect(signature(bundles['zh-TW'])).toEqual(signature(bundles['zh-CN']))
    expect(signature(bundles['en-US'])).toEqual(signature(bundles['zh-CN']))
  })

  it('reformats a pending message after switching language and falls back on an invalid preference', () => {
    const message = msg('shared.indexed', { count: 42 })
    expect(formatMessage(message)).toBe('已索引 42 个模型')
    setLocale('en-US')
    expect(formatMessage(message)).toBe('Indexed 42 models')
    expect(setLocale('constructor')).toBe('zh-CN')
    expect(t('shared.missing')).toBe('shared.missing')
  })
})
