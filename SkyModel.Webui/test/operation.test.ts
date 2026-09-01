import { describe, expect, it } from 'vitest'
import { OperationGate } from '../src/operation'

describe('OperationGate', () => {
  it('only completes the latest operation', () => {
    const gate = new OperationGate()
    const index = gate.begin('index')
    const render = gate.begin('render')

    expect(gate.isCurrent(index)).toBe(false)
    expect(gate.finish(index)).toBe(false)
    expect(gate.current).toEqual(render)
    expect(gate.finish(render)).toBe(true)
    expect(gate.current).toBeUndefined()
  })
})
