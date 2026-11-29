import { defineConfig } from 'vite'

const base = process.env.GH_PAGES ? '/SkyModelViewerWinuiAndWebui/' : '/'

export default defineConfig({
  base,
  server: { host: '127.0.0.1', port: 62019, strictPort: true },
})
