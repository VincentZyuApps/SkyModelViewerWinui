import { mkdir, readdir, readFile, rm } from 'node:fs/promises'
import path from 'node:path'
import { afterEach, describe, expect, it } from 'vitest'
import { RotatingLogWriter } from '../scripts/writer.mjs'

const root = path.join(process.cwd(), 'node_modules', '.cache', 'sky-log-writer-test')

afterEach(() => rm(root, { recursive: true, force: true }))

describe('RotatingLogWriter', () => {
  it('rotates by size and retains only the newest files', async () => {
    await mkdir(root, { recursive: true })
    const writer = new RotatingLogWriter(root, { maxBytes: 80, maxFiles: 3 })
    for (let index = 0; index < 6; index++) await writer.write([{ index, message: 'x'.repeat(50) }])
    const files = (await readdir(root)).filter((name) => name.endsWith('.log')).sort()
    expect(files).toHaveLength(3)
    const contents = await Promise.all(files.map((name) => readFile(path.join(root, name), 'utf8')))
    expect(contents.join('')).toContain('"index":5')
    expect(contents.join('')).not.toContain('"index":0')
  })

  it('serializes concurrent writes as complete JSONL records', async () => {
    const writer = new RotatingLogWriter(root, { maxBytes: 10_000, maxFiles: 5 })
    await Promise.all(Array.from({ length: 20 }, (_, index) => writer.write([{ index }])))
    const [file] = await readdir(root)
    const lines = (await readFile(path.join(root, file), 'utf8')).trim().split('\n').map(JSON.parse)
    expect(lines).toHaveLength(20)
  })
})
