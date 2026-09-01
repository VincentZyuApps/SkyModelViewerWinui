export type OperationKind = 'index' | 'render' | 'color'

export type OperationToken = Readonly<{
  id: number
  kind: OperationKind
}>

export class OperationGate {
  private sequence = 0
  private activeToken: OperationToken | undefined

  get current() { return this.activeToken }

  begin(kind: OperationKind): OperationToken {
    const token = { id: ++this.sequence, kind } as const
    this.activeToken = token
    return token
  }

  isCurrent(token: OperationToken) { return this.activeToken?.id === token.id }

  finish(token: OperationToken) {
    if (!this.isCurrent(token)) return false
    this.activeToken = undefined
    return true
  }
}
