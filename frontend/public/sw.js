const CACHE_NAME = 'krikbuzz-live-v1'
const SHELL = ['/', '/index.html', '/favicon.svg', '/icons.svg', '/manifest.webmanifest']

self.addEventListener('install', (event) => {
  event.waitUntil(caches.open(CACHE_NAME).then((cache) => cache.addAll(SHELL)))
  self.skipWaiting()
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys
        .filter((key) => key !== CACHE_NAME)
        .map((key) => caches.delete(key))))
      .then(() => self.clients.claim()),
  )
})

self.addEventListener('fetch', (event) => {
  const request = event.request
  if (request.method !== 'GET') return

  const url = new URL(request.url)
  if (url.origin !== self.location.origin) return

  if (url.pathname === '/api/matches'
      || url.pathname.startsWith('/api/matches/')
        && (url.pathname.endsWith('/balls/recent') || url.pathname.endsWith('/leaderboard'))) {
    event.respondWith(
      fetch(request)
        .then((response) => {
          if (response.ok) {
            const copy = response.clone()
            void caches.open(CACHE_NAME).then((cache) => cache.put(request, copy))
          }
          return response
        })
        .catch(() => caches.match(request)),
    )
    return
  }

  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request)
        .then((response) => {
          const copy = response.clone()
          void caches.open(CACHE_NAME).then((cache) => cache.put('/', copy))
          return response
        })
        .catch(() => caches.match('/')),
    )
    return
  }

  event.respondWith(
    caches.match(request).then((cached) => cached || fetch(request)
      .then((response) => {
        if (response.ok && (
          url.pathname.startsWith('/assets/')
          || url.pathname.endsWith('.svg')
          || url.pathname.endsWith('.webmanifest')
        )) {
          const copy = response.clone()
          void caches.open(CACHE_NAME).then((cache) => cache.put(request, copy))
        }
        return response
      })),
  )
})

self.addEventListener('push', (event) => {
  let payload = {
    title: 'Wicket! Krikbuzz Live',
    body: 'A wicket has fallen in the live match.',
    url: '/#match',
  }
  if (event.data) {
    try {
      payload = { ...payload, ...event.data.json() }
    } catch {
      payload.body = event.data.text()
    }
  }

  event.waitUntil(
    self.registration.showNotification(payload.title, {
      body: payload.body,
      icon: '/favicon.svg',
      badge: '/favicon.svg',
      tag: `krikbuzz-${payload.title}`,
      data: { url: payload.url || '/#match' },
    }),
  )
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  event.waitUntil(
    self.clients.matchAll({ type: 'window', includeUncontrolled: true })
      .then(async (clients) => {
        const target = new URL(event.notification.data?.url || '/#match', self.location.origin).href
        const existing = clients.find((client) => 'focus' in client)
        if (existing) {
          await existing.navigate(target)
          return existing.focus()
        }
        return self.clients.openWindow(target)
      }),
  )
})
