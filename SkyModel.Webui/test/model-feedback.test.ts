import { afterEach, describe, expect, it } from 'vitest'
import { formatMessage, msg, setLocale } from '../src/i18n'
import { modelLoadFeedback, textureSummary } from '../src/model-feedback'

afterEach(() => setLocale('zh-CN'))

describe('model texture feedback', () => {
  it('preserves the model name and the reason in all three locales', () => {
    const feedback = modelLoadFeedback('AF_S27HouseLShape_01', { kind: 'fallback', reason: msg('shared.textureNoMaterial') })!
    expect(feedback.severity).toBe('warning')
    for (const [locale, text] of [
      ['zh-CN', '未找到关联材质'], ['zh-TW', '找不到關聯材質'], ['en-US', 'No associated material found'],
    ]) {
      setLocale(locale)
      const formatted = formatMessage(feedback.message)
      expect(formatted).toContain('AF_S27HouseLShape_01')
      expect(formatted).toContain(text)
    }
  })

  it('distinguishes unavailable, unreadable and undecodable textures', () => {
    for (const [key, text] of [
      ['textureFileMissing', '找不到贴图文件'], ['textureReadFailed', '贴图读取失败'], ['textureDecodeFailed', '贴图解码失败'],
    ]) {
      const feedback = modelLoadFeedback('Model', { kind: 'fallback', reason: msg('shared.' + key, { error: 'Texture.ktx' }) })!
      expect(formatMessage(feedback.message)).toContain(text)
      expect(formatMessage(feedback.message)).toContain('Texture.ktx')
    }
  })

  it('shows format and dimensions only for a ready texture and never announces cancellation', () => {
    const ready = { kind: 'ready', format: 'BC7 sRGB', width: 256, height: 128 } as const
    expect(formatMessage(textureSummary(ready))).toBe('BC7 sRGB 256×128')
    expect(modelLoadFeedback('CapeMC', ready)?.severity).toBe('success')
    expect(modelLoadFeedback('CapeMC', { kind: 'cancelled' })).toBeUndefined()
    expect(modelLoadFeedback('CapeMC', { kind: 'reading' })).toBeUndefined()
    expect(formatMessage(modelLoadFeedback('CapeMC', { kind: 'notRequested' })!.message)).toBe('已加载 CapeMC')
  })
})
