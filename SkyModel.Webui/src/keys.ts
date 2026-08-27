export const viewModes = ['white', 'color', 'wire', 'triple-x', 'triple-y'] as const

export type ViewMode = typeof viewModes[number]
export type ShortcutAction =
  | { kind: 'selection', direction: -1 | 1 }
  | { kind: 'mode', direction: -1 | 1 }

type ShortcutEvent = Pick<KeyboardEvent, 'key' | 'repeat' | 'isComposing' | 'ctrlKey' | 'altKey' | 'metaKey' | 'shiftKey'>

export function shortcutAction(event: ShortcutEvent): ShortcutAction | undefined {
  if (event.isComposing || event.ctrlKey || event.altKey || event.metaKey || event.shiftKey) return undefined
  const key = event.key.toLowerCase()
  if (key === 'arrowup' || key === 'w') return { kind: 'selection', direction: -1 }
  if (key === 'arrowdown' || key === 's') return { kind: 'selection', direction: 1 }
  if (event.repeat) return undefined
  if (key === 'a') return { kind: 'mode', direction: -1 }
  if (key === 'd') return { kind: 'mode', direction: 1 }
  return undefined
}

export function stepIndex(current: number, count: number, direction: -1 | 1): number {
  if (count <= 0) return -1
  if (current < 0 || current >= count) return direction > 0 ? 0 : count - 1
  return (current + direction + count) % count
}

export function stepMode(current: ViewMode, direction: -1 | 1): ViewMode {
  return viewModes[stepIndex(viewModes.indexOf(current), viewModes.length, direction)]!
}
