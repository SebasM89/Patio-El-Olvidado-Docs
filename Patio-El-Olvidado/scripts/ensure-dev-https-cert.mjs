import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const password = 'PatioDevCert1'
const dir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../.certs')
const pfx = path.join(dir, 'dev-cert.pfx')

fs.mkdirSync(dir, { recursive: true })

if (!fs.existsSync(pfx)) {
  execFileSync(
    'dotnet',
    ['dev-certs', 'https', '--export-path', pfx, '--password', password, '--trust'],
    { stdio: 'inherit' },
  )
}
