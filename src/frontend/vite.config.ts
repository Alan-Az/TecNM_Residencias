import fs from 'node:fs'
import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

const useDevHttps = process.env.VITE_DEV_HTTPS === 'true'
const httpsConfig = useDevHttps
  ? {
      cert: fs.readFileSync(process.env.VITE_DEV_CERT || '/etc/nginx/certs/residencias.crt'),
      key: fs.readFileSync(process.env.VITE_DEV_KEY || '/etc/nginx/certs/residencias.key'),
    }
  : undefined

// https://vite.dev/config/
export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    port: Number(process.env.VITE_DEV_PORT || 5085),
    strictPort: true,
    allowedHosts: useDevHttps ? true : undefined,
    https: httpsConfig,
    hmr: useDevHttps ? { clientPort: 8443, protocol: 'wss' } : undefined,
    proxy: {
      '/api': {
        target: 'https://localhost:5185',
        changeOrigin: true,
        secure: false,
      },
      '/hubs': {
        target: 'https://localhost:5185',
        ws: true,
        changeOrigin: true,
        secure: false,
      },
    },
  },
})
