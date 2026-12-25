// A casca do app sem rede. O build troca a linha de baixo pela versão e pela
// lista de arquivos (vite.config.ts): versão nova, cache novo.
const BUILD = { version: 'dev', files: [] }
const CACHE = `zelar-${BUILD.version}`

self.addEventListener('install', (event) => {
  const files = BUILD.files.map(
    (file) => new Request(file, { cache: 'reload' }),
  )
  event.waitUntil(caches.open(CACHE).then((cache) => cache.addAll(files)))
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((names) =>
        Promise.all(
          names
            .filter((name) => name !== CACHE)
            .map((name) => caches.delete(name)),
        ),
      )
      .then(() => self.clients.claim()),
  )
})

// A versão nova espera a pessoa tocar em "Atualizar".
self.addEventListener('message', (event) => {
  if (event.data === 'activate') self.skipWaiting()
})

// Só os arquivos do app vêm do cache. A API, o link público do relatório e as
// outras origens vão sempre à rede: dado de saúde não entra aqui.
self.addEventListener('fetch', (event) => {
  const { request } = event
  const url = new URL(request.url)
  if (request.method !== 'GET' || url.origin !== location.origin) return
  if (/^\/(api|r|health)(\/|$)/.test(url.pathname)) return
  const cached = request.mode === 'navigate' ? '/index.html' : request
  // Os arquivos são os mesmos para qualquer pedido: o `Vary` do servidor não
  // pode esconder o que está guardado.
  event.respondWith(
    caches
      .match(cached, { cacheName: CACHE, ignoreVary: true })
      .then((response) => response ?? fetch(request)),
  )
})
