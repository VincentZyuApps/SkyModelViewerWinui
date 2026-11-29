export type LogLevel = 'trace' | 'debug' | 'info' | 'warn' | 'error' | 'fatal' | 'off'

type DebugConfig = {
  consoleEnabled: boolean
  fileEnabled: boolean
  consoleLevel: LogLevel
  fileLevel: LogLevel
}

type LogData = Record<string, unknown> | undefined
type LogEvent = {
  timestamp: string
  level: Exclude<LogLevel, 'off'>
  scope: string
  event: string
  message: string
  sessionId: string
  sequence: number
  data?: Record<string, unknown>
  stack?: string
}

const rank: Record<LogLevel, number> = { trace: 0, debug: 1, info: 2, warn: 3, error: 4, fatal: 5, off: 6 }
const originalConsole = {
  debug: console.debug.bind(console), info: console.info.bind(console), log: console.log.bind(console),
  warn: console.warn.bind(console), error: console.error.bind(console),
}
const sessionId = crypto.randomUUID()
let sequence = 0
let config: DebugConfig = { consoleEnabled: import.meta.env.DEV, fileEnabled: false, consoleLevel: 'debug', fileLevel: 'debug' }
let queue: LogEvent[] = []
let queuedBytes = 0
let flushTimer: number | undefined
let bridgeInstalled = false

function queryConfig(base: DebugConfig): DebugConfig {
  const query = new URLSearchParams(location.search)
  const readLevel = (name: string, fallback: LogLevel) => {
    const value = query.get(name) as LogLevel | null
    return value && value in rank ? value : fallback
  }
  return {
    consoleEnabled: import.meta.env.DEV || query.has('debug-console-log') || base.consoleEnabled,
    fileEnabled: query.has('debug-file-log') || base.fileEnabled,
    consoleLevel: readLevel('console-log-level', base.consoleLevel),
    fileLevel: readLevel('file-log-level', base.fileLevel),
  }
}

export async function initializeLogger() {
  if (import.meta.env.DEV) {
    try {
      const response = await fetch('/__sky-debug/config')
      if (response.ok) config = queryConfig(await response.json() as DebugConfig)
    } catch { config = queryConfig(config) }
  } else {
    config = queryConfig(config)
  }
  if (config.fileEnabled) installConsoleBridge()
  if (config.consoleEnabled || config.fileEnabled) {
    window.addEventListener('error', (event) => emit('error', 'window', 'uncaught_error', event.message, undefined, event.error))
    window.addEventListener('unhandledrejection', (event) => emit('error', 'window', 'unhandled_rejection', String(event.reason), undefined, event.reason))
    window.addEventListener('pagehide', () => void flushLogs(true))
    document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'hidden') void flushLogs(true) })
    emit('info', 'app', 'logger_initialized', 'Diagnostic logging initialized', config)
  }
}

function installConsoleBridge() {
  if (bridgeInstalled) return
  bridgeInstalled = true
  const methods = [['debug', 'debug'], ['log', 'info'], ['info', 'info'], ['warn', 'warn'], ['error', 'error']] as const
  for (const [method, level] of methods) {
    console[method] = (...values: unknown[]) => {
      originalConsole[method](...values)
      enqueue(makeEvent(level, 'console', method, values.map(stringifyValue).join(' '), { values: safeValue(values) }))
    }
  }
}

function stringifyValue(value: unknown) {
  if (value instanceof Error) return `${value.name}: ${value.message}`
  if (typeof value === 'string') return value
  try { return JSON.stringify(safeValue(value)) } catch { return String(value) }
}

function safeValue(value: unknown, depth = 0): unknown {
  if (depth > 4) return '[max-depth]'
  if (value instanceof Error) return { name: value.name, message: value.message, stack: value.stack }
  if (value instanceof ArrayBuffer || ArrayBuffer.isView(value)) return `[binary:${value.byteLength} bytes]`
  if (Array.isArray(value)) return value.slice(0, 50).map((item) => safeValue(item, depth + 1))
  if (value && typeof value === 'object') return Object.fromEntries(Object.entries(value).slice(0, 100).map(([key, item]) => [key, safeValue(item, depth + 1)]))
  return value
}

function makeEvent(level: Exclude<LogLevel, 'off'>, scope: string, event: string, message: string, data?: LogData, error?: unknown): LogEvent {
  const result: LogEvent = { timestamp: new Date().toISOString(), level, scope, event, message: message.slice(0, 16_384), sessionId, sequence: ++sequence }
  if (data) result.data = safeValue(data) as Record<string, unknown>
  if (error instanceof Error && error.stack) result.stack = error.stack.slice(0, 32_768)
  return result
}

function enqueue(event: LogEvent) {
  if (!config.fileEnabled || rank[event.level] < rank[config.fileLevel]) return
  const bytes = JSON.stringify(event).length
  while (queuedBytes + bytes > 2 * 1024 * 1024 && queue.length) queuedBytes -= JSON.stringify(queue.shift()).length
  queue.push(event); queuedBytes += bytes
  if (queuedBytes >= 64 * 1024) void flushLogs()
  else flushTimer ??= window.setTimeout(() => void flushLogs(), 250)
}

export function emit(level: Exclude<LogLevel, 'off'>, scope: string, event: string, message: string, data?: LogData, error?: unknown) {
  const item = makeEvent(level, scope, event, message, data, error)
  if (config.consoleEnabled && rank[level] >= rank[config.consoleLevel]) {
    const method = level === 'trace' || level === 'debug' ? 'debug' : level === 'info' ? 'info' : level === 'warn' ? 'warn' : 'error'
    originalConsole[method](`[${scope}] ${event}: ${message}`, data ?? '', error ?? '')
  }
  enqueue(item)
}

export async function flushLogs(keepalive = false) {
  if (flushTimer !== undefined) { clearTimeout(flushTimer); flushTimer = undefined }
  if (!queue.length) return
  const events = queue; queue = []; queuedBytes = 0
  try {
    await fetch('/__sky-debug/logs', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ events }), keepalive })
  } catch { /* File logging must never break the viewer. */ }
}

export const log = {
  trace: (scope: string, event: string, message: string, data?: LogData) => emit('trace', scope, event, message, data),
  debug: (scope: string, event: string, message: string, data?: LogData) => emit('debug', scope, event, message, data),
  info: (scope: string, event: string, message: string, data?: LogData) => emit('info', scope, event, message, data),
  warn: (scope: string, event: string, message: string, data?: LogData, error?: unknown) => emit('warn', scope, event, message, data, error),
  error: (scope: string, event: string, message: string, data?: LogData, error?: unknown) => emit('error', scope, event, message, data, error),
}
