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

// Só os arquivos do app vêm do cache. A API, o link público do relatório, o APK
// e as outras origens vão sempre à rede: dado de saúde não entra aqui.
self.addEventListener('fetch', (event) => {
  const { request } = event
  const url = new URL(request.url)
  if (request.method !== 'GET' || url.origin !== location.origin) return
  if (/^\/(api|r|health)(\/|$)|\.apk$/.test(url.pathname)) return
  const cached = request.mode === 'navigate' ? '/index.html' : request
  // Os arquivos são os mesmos para qualquer pedido: o `Vary` do servidor não
  // pode esconder o que está guardado.
  event.respondWith(
    caches
      .match(cached, { cacheName: CACHE, ignoreVary: true })
      .then((response) => response ?? fetch(request)),
  )
})

// Os avisos com o app fechado. Sem título, o servidor manda calar o que já foi
// mostrado com a mesma marca.
self.addEventListener('push', (event) => {
  const { title, alarm, link, tag, patientId } = event.data.json()
  if (!title) {
    event.waitUntil(
      self.registration
        .getNotifications({ tag })
        .then((shown) => shown.forEach((notification) => notification.close())),
    )
    return
  }
  event.waitUntil(
    self.registration.showNotification(title, {
      tag,
      icon: '/icons/icon-192.png',
      requireInteraction: alarm,
      renotify: alarm,
      vibrate: alarm ? [400, 200, 400, 200, 400] : undefined,
      // A emergência se resolve em Tarefas.
      data: { link: alarm ? '/tarefas' : link, patientId },
    }),
  )
})

// Só caminho do próprio app: um endereço de fora cai no início.
function appPath({ link, patientId }) {
  const url = new URL(link || '/assistente', location.origin)
  if (url.origin !== location.origin) return '/assistente'
  if (patientId) url.searchParams.set('paciente', patientId)
  return url.pathname + url.search
}

// Com o app aberto, a janela vem para a frente e troca de tela sem recarregar.
async function open(path) {
  const windows = await self.clients.matchAll({
    type: 'window',
    includeUncontrolled: true,
  })
  const app = windows.find(
    (client) => !new URL(client.url).pathname.startsWith('/r/'),
  )
  if (!app) return self.clients.openWindow(path)
  await app.focus()
  app.postMessage({ open: path })
}

self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  event.waitUntil(open(appPath(event.notification.data)))
})
