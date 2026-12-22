// Development: no caching, so every build is what you see. `dotnet publish` replaces this file with
// service-worker.published.js. If a published build ran on this origin before, its caches are dropped.

self.importScripts("./js/notification-click.js");

self.addEventListener("install", () => self.skipWaiting());

self.addEventListener("activate", event => event.waitUntil((async () => {
  for (const key of await caches.keys()) {
    if (key.startsWith("n12d-")) await caches.delete(key);
  }
  await self.clients.claim();
})()));
