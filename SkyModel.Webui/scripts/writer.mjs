import { mkdir, readdir, stat, appendFile, unlink } from 'node:fs/promises'
import path from 'node:path'

const LOG_PREFIX = 'sky-model-viewer_'

function timestampName(date = new Date()) {
  return `${LOG_PREFIX}${date.toISOString().replace(/[-:]/g, '').replace('.', '_')}.log`
}

export class RotatingLogWriter {
  constructor(directory, options = {}) {
    this.directory = directory
    this.maxBytes = options.maxBytes ?? 10 * 1024 * 1024
    this.maxFiles = options.maxFiles ?? 5
    this.currentPath = undefined
    this.queue = Promise.resolve()
    this.fileIndex = 0
  }

  write(lines) {
    this.queue = this.queue.then(() => this.#write(lines))
    return this.queue
  }

  async #write(lines) {
    if (!Array.isArray(lines) || lines.length === 0) return
    const payload = `${lines.map((line) => typeof line === 'string' ? line : JSON.stringify(line)).join('\n')}\n`
    await mkdir(this.directory, { recursive: true })
    if (!this.currentPath || await this.#size(this.currentPath) + Buffer.byteLength(payload) > this.maxBytes) {
      this.currentPath = path.join(this.directory, timestampName(new Date(Date.now() + this.fileIndex++)))
      await this.#retainLatest()
    }
    await appendFile(this.currentPath, payload, 'utf8')
  }

  async #size(file) {
    try { return (await stat(file)).size } catch { return 0 }
  }

  async #retainLatest() {
    const files = (await readdir(this.directory))
      .filter((name) => name.startsWith(LOG_PREFIX) && name.endsWith('.log'))
      .sort()
    while (files.length >= this.maxFiles) await unlink(path.join(this.directory, files.shift()))
  }
}
