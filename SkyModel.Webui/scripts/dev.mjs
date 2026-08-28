import { readFile } from 'node:fs/promises'
import http from 'node:http'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { createServer } from 'vite'
import { RotatingLogWriter } from './writer.mjs'

const webRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const repoRoot = path.resolve(webRoot, '..')
const developmentHost = '127.0.0.1'
const developmentPort = 62019
const developmentUrl = `http://${developmentHost}:${developmentPort}/`
const useColor = process.stdout.isTTY
const color = (code, text) => useColor ? `\x1b[${code}m${text}\x1b[0m` : text
const args = process.argv.slice(2)
const valueOf = (name) => {
  const exact = args.findIndex((item) => item === `--${name}`)
  const inline = args.find((item) => item.startsWith(`--${name}=`))
  return inline?.slice(name.length + 3) ?? (exact >= 0 && !args[exact + 1]?.startsWith('--') ? args[exact + 1] : undefined)
}
const has = (name) => args.includes(`--${name}`) || args.some((item) => item.startsWith(`--${name}=`))
const levels = new Set(['trace', 'debug', 'info', 'warn', 'error', 'fatal', 'off'])
const level = (name) => { const value = valueOf(name) ?? 'debug'; if (!levels.has(value)) throw new Error(`Invalid --${name}: ${value}`); return value }

async function defaultLogDirectory() {
  if (valueOf('log-dir')) return path.resolve(valueOf('log-dir'))
  if (process.env.SKYMODEL_LOG_DIR) return path.resolve(process.env.SKYMODEL_LOG_DIR)
  try {
    const text = await readFile(path.join(repoRoot, 'temp', 'private', 'path.md'), 'utf8')
    const match = /#\s*缓存路径[\s\S]*?```(?:text)?\s*([^\r\n`]+)[\s\S]*?```/i.exec(text)
    if (match?.[1]?.trim()) return path.join(match[1].trim(), 'SkyModelViewerWebui', 'logs')
  } catch { /* Use the OS temporary directory on unconfigured machines. */ }
  return path.join(os.tmpdir(), 'SkyModelViewerWebui', 'logs')
}

const debugConfig = {
  consoleEnabled: has('debug-console-log'),
  fileEnabled: has('debug-file-log'),
  consoleLevel: level('console-log-level'),
  fileLevel: level('file-log-level'),
}
const logDirectory = await defaultLogDirectory()
const writer = new RotatingLogWriter(logDirectory)
const wasmRoot = path.join(webRoot, 'node_modules', 'texture2ddecoder-wasm', 'wasm')

function localDebugPlugin() {
  return {
    name: 'sky-local-debug',
    configureServer(server) {
      server.middlewares.use('/__sky-debug/config', (_request, response) => {
        response.setHeader('Content-Type', 'application/json; charset=utf-8')
        response.end(JSON.stringify(debugConfig))
      })
      server.middlewares.use('/__sky-debug/logs', (request, response) => {
        if (request.method !== 'POST') { response.statusCode = 405; response.end(); return }
        let body = ''; request.setEncoding('utf8')
        request.on('data', (chunk) => { body += chunk; if (body.length > 512 * 1024) request.destroy() })
        request.on('end', async () => {
          try {
            const parsed = JSON.parse(body)
            await writer.write(Array.isArray(parsed.events) ? parsed.events.slice(0, 2048) : [])
            response.statusCode = 204; response.end()
          } catch (error) { response.statusCode = 400; response.end(error instanceof Error ? error.message : 'Invalid log batch') }
        })
      })
      server.middlewares.use('/__texture-decoder-wasm', async (request, response) => {
        const filename = path.basename(request.url?.split('?')[0] ?? '')
        if (!['texture2ddecoder.js', 'texture2ddecoder.wasm'].includes(filename)) { response.statusCode = 404; response.end(); return }
        try {
          const content = await readFile(path.join(wasmRoot, filename))
          response.setHeader('Content-Type', filename.endsWith('.wasm') ? 'application/wasm' : 'text/javascript; charset=utf-8')
          response.end(content)
        } catch { response.statusCode = 404; response.end() }
      })
    },
  }
}

async function isExistingSkyWebui() {
  return new Promise((resolve) => {
    const request = http.get(`${developmentUrl}__sky-debug/config`, { timeout: 750 }, (response) => {
      response.resume()
      resolve(response.statusCode === 200 && response.headers['content-type']?.includes('application/json'))
    })
    request.once('timeout', () => request.destroy())
    request.once('error', () => resolve(false))
  })
}

if (await isExistingSkyWebui()) {
  console.log(color('32', '✅ Sky Model WebUI 已在运行'))
  console.log(`   ${color('36', `🌐 ${developmentUrl}`)}`)
  console.log(`   ${color('90', '💡 请在启动它的终端按 Ctrl+C 后再重新启动。')}`)
  process.exit(0)
}

const server = await createServer({ root: webRoot, configFile: path.join(webRoot, 'vite.config.mjs'), plugins: [localDebugPlugin()] })
await server.listen()
server.printUrls()
if (debugConfig.fileEnabled) console.log(`File log directory: ${logDirectory}`)
for (const signal of ['SIGINT', 'SIGTERM']) process.once(signal, async () => { await server.close(); process.exit(0) })
