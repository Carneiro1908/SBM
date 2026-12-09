import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import { copyFile, mkdir, readFile } from 'node:fs/promises'
import { resolve } from 'node:path'

const pdfWorkerSource = resolve('node_modules/pdfjs-dist/legacy/build/pdf.worker.min.mjs')
const pdfWorkerPlugin = {
  name: 'serve-pdf-worker-with-stable-js-url',
  configureServer(server: any) {
    server.middlewares.use('/pdf.worker.min.js', async (_request: any, response: any, next: any) => {
      try {
        response.setHeader('Content-Type', 'text/javascript; charset=utf-8')
        response.end(await readFile(pdfWorkerSource))
      } catch (error) { next(error) }
    })
  },
  async writeBundle(options: any) {
    const outputDirectory = resolve(options.dir || 'dist')
    await mkdir(outputDirectory, { recursive: true })
    await copyFile(pdfWorkerSource, resolve(outputDirectory, 'pdf.worker.min.js'))
  }
}

// Vite configuration for the SBM frontend
// The proxy routes API calls through Vite during development,
// so the browser always talks to the same origin (no CORS hassle in dev).
export default defineConfig({
  plugins: [react(), pdfWorkerPlugin],
  build: {
    manifest: 'offline-assets.json'
  },
  server: {
    port: 3000,
    host: '0.0.0.0',
    proxy: {
      '/v1/close-reports': {
        target: process.env.VITE_CASH_CLOSE_READER_URL || 'http://localhost:8081',
        changeOrigin: true
      },
      // Forward /api/auth/* to the Auth API container
      '/api/auth': {
        target: process.env.VITE_AUTH_API_URL || 'http://localhost:8080',
        changeOrigin: true
      },
      // Forward /api/auth/users/* to the Auth API container
      '/api/users': {
        target: process.env.VITE_AUTH_API_URL || 'http://localhost:8080',
        changeOrigin: true
      },
      '/api/admin/users': {
        target: process.env.VITE_AUTH_API_URL || 'http://localhost:8080',
        changeOrigin: true
      },
      // Forward BPR business routes to the shared BPR API.
      '/api/bpr': {
        target: process.env.VITE_BPR_API_URL || 'http://localhost:8081',
        changeOrigin: true
      },
      '/api/admin/bpr': {
        target: process.env.VITE_BPR_API_URL || 'http://localhost:8081',
        changeOrigin: true
      },
      '/api': {
        target: process.env.VITE_BPR_API_URL || 'http://localhost:8081',
        changeOrigin: true
      }
    }
  }
})
