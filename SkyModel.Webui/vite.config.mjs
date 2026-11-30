import { defineConfig } from 'vite'
import { readFileSync } from 'node:fs'

const base = process.env.GH_PAGES ? '/SkyModelViewerWinuiAndWebui/' : '/'

export default defineConfig({
  base,
  define: { __APP_VERSION__: JSON.stringify(JSON.parse(readFileSync(new URL('./package.json', import.meta.url), 'utf8')).version) },
  server: { host: '127.0.0.1', port: 62019, strictPort: true },
})
