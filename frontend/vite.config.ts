import { createHash } from 'node:crypto'
import { readdirSync, readFileSync, writeFileSync } from 'node:fs'
import { join, relative, resolve } from 'node:path'
import react from '@vitejs/plugin-react'
import { defineConfig, type Plugin } from 'vite'

// Carimba o service worker (public/sw.js) com os arquivos do build e uma versão
// tirada do conteúdo deles: é o que faz o app aberto perceber a versão nova.
function stampServiceWorker(): Plugin {
  let outDir = ''
  return {
    name: 'stamp-service-worker',
    apply: 'build',
    configResolved(config) {
      outDir = resolve(config.root, config.build.outDir)
    },
    closeBundle() {
      const files = readdirSync(outDir, {
        recursive: true,
        withFileTypes: true,
      })
        .filter(
          (entry) => entry.isFile() && !/^sw\.js$|\.apk$/.test(entry.name),
        )
        .map((entry) => relative(outDir, join(entry.parentPath, entry.name)))
        .sort()
      const hash = createHash('sha256')
      for (const file of files) {
        hash.update(file).update(readFileSync(join(outDir, file)))
      }
      const build = {
        version: hash.digest('hex').slice(0, 12),
        files: files.map((file) => `/${file}`),
      }
      const worker = join(outDir, 'sw.js')
      writeFileSync(
        worker,
        readFileSync(worker, 'utf8').replace(
          "{ version: 'dev', files: [] }",
          JSON.stringify(build),
        ),
      )
    },
  }
}

// O `Host` da página segue até a API, que confere por ele a origem dos pedidos
// feitos com o cookie da sessão.
const api = { target: 'http://localhost:5080', changeOrigin: false }

export default defineConfig({
  plugins: [react(), stampServiceWorker()],
  // Em produção a API serve o front; em desenvolvimento, o Vite repassa.
  // `/r/{token}` é o link público do relatório, servido pela API.
  server: {
    proxy: { '/api': api, '/r/': api },
  },
})
