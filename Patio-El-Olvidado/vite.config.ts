import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

const certPath = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '.certs/dev-cert.pfx')
const https = fs.existsSync(certPath)
  ? {
      pfx: fs.readFileSync(certPath),
      passphrase: 'PatioDevCert1',
    }
  : undefined

// https://vite.dev/config/
export default defineConfig({
  plugins: [vue()],
  server: {
    host: 'localhost',
    port: 5173,
    strictPort: true,
    https,
  },
})
