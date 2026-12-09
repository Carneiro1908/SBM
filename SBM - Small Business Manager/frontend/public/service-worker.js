const CACHE_NAME = 'sbm-app-v5'
const APP_SHELL = ['/', '/manifest.webmanifest', '/icons/app-icon.svg']

self.addEventListener('install', (event) => {
  event.waitUntil(
    fetch('/').then(async (response) => {
      if (!response.ok) throw new Error('Could not download the app shell for offline use.')
      const html = await response.clone().text()
      const manifestResponse = await fetch('/offline-assets.json')
      if (!manifestResponse.ok) throw new Error('Could not download the offline asset list.')
      const manifest = await manifestResponse.json()
      const manifestAssets = Object.values(manifest).flatMap((entry) => [
        entry.file,
        ...(entry.css || []),
        ...(entry.assets || [])
      ]).filter((path) => typeof path === 'string')
      const htmlAssets = [...html.matchAll(/(?:src|href)="([^"]*\/assets\/[^"]+)"/g)]
        .map((match) => match[1])
      const assets = [...new Set([...htmlAssets, ...manifestAssets]
        .map((path) => new URL(path, self.location.origin + '/').href))]
      const cache = await caches.open(CACHE_NAME)
      await cache.put('/', response)
      await cache.addAll([...APP_SHELL.filter((path) => path !== '/'), ...assets])
    })
      .then(() => self.skipWaiting())
  )
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(
        keys.filter((key) => key.startsWith('sbm-app-') && key !== CACHE_NAME)
          .map((key) => caches.delete(key))
      ))
      .then(() => self.clients.claim())
  )
})

self.addEventListener('fetch', (event) => {
  const request = event.request
  const url = new URL(request.url)

  if (request.method !== 'GET' || url.origin !== self.location.origin || url.pathname.startsWith('/api/')) {
    return
  }

  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request).then(async (response) => {
        if (response.ok) {
          await (await caches.open(CACHE_NAME)).put('/', response.clone())
        }
        return response
      }).catch(async () => {
        const cached = await caches.match(request)
        return cached || caches.match('/')
      })
    )
    return
  }

  event.respondWith(
    caches.match(request).then((cached) => {
      if (cached) return cached

      return fetch(request).then(async (response) => {
        if (response.ok) {
          await (await caches.open(CACHE_NAME)).put(request, response.clone())
        }
        return response
      })
    })
  )
})
