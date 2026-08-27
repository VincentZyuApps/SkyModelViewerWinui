import { describe, expect, it } from 'vitest'
import { shortcutAction, stepIndex, stepMode } from '../src/keys'

const keyEvent = (key: string, overrides: Partial<KeyboardEvent> = {}): KeyboardEvent => ({
  key,
  repeat: false,
  isComposing: false,
  ctrlKey: false,
  altKey: false,
  metaKey: false,
  shiftKey: false,
  ...overrides,
} as KeyboardEvent)

describe('shortcutAction', () => {
  it.each([
    ['ArrowUp', -1],
    ['w', -1],
    ['W', -1],
    ['ArrowDown', 1],
    ['s', 1],
    ['S', 1],
  ] as const)('maps %s to list navigation', (key, direction) => {
    expect(shortcutAction(keyEvent(key))).toEqual({ kind: 'selection', direction })
  })

  it('maps A and D to mode navigation', () => {
    expect(shortcutAction(keyEvent('a'))).toEqual({ kind: 'mode', direction: -1 })
    expect(shortcutAction(keyEvent('D'))).toEqual({ kind: 'mode', direction: 1 })
  })

  it('allows repeated list navigation but not repeated mode navigation', () => {
    expect(shortcutAction(keyEvent('w', { repeat: true }))).toEqual({ kind: 'selection', direction: -1 })
    expect(shortcutAction(keyEvent('d', { repeat: true }))).toBeUndefined()
  })

  it.each(['ctrlKey', 'altKey', 'metaKey', 'shiftKey'] as const)('ignores the %s modifier', (modifier) => {
    expect(shortcutAction(keyEvent('w', { [modifier]: true }))).toBeUndefined()
  })
})

describe('stepIndex', () => {
  it('starts at the directional edge when nothing is selected', () => {
    expect(stepIndex(-1, 5, 1)).toBe(0)
    expect(stepIndex(-1, 5, -1)).toBe(4)
  })

  it('wraps at both list boundaries', () => {
    expect(stepIndex(4, 5, 1)).toBe(0)
    expect(stepIndex(0, 5, -1)).toBe(4)
  })
})

describe('stepMode', () => {
  it('cycles through all five modes in toolbar order', () => {
    expect(stepMode('white', 1)).toBe('color')
    expect(stepMode('wire', 1)).toBe('triple-x')
    expect(stepMode('triple-x', 1)).toBe('triple-y')
  })

  it('wraps in both directions', () => {
    expect(stepMode('triple-y', 1)).toBe('white')
    expect(stepMode('white', -1)).toBe('triple-y')
  })
})
