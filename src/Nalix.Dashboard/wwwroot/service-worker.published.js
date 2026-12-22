// The published service worker: keeps the whole app on the device, so only the first visit downloads it and
// the dashboard opens without a network. Server data never passes through here (it travels over a WebSocket).
//
// service-worker-assets.js is written by the SDK at publish: every file of the build with its SHA-256.
// A version is installed completely or not at all, so a page never mixes files of two builds. The old version
// keeps serving until the new one is told to take over (js/app-update.js).

self.importScripts("./service-worker-assets.js", "./js/notification-click.js");

const CACHE_PREFIX = "n12d-app-";
const CACHE = CACHE_PREFIX + self.assetsManifest.version;
const SHELL = "index.html";
const PARALLEL = 6;

// Never kept: host configuration, the worker itself, and the pictures of the install dialog.
const EXCLUDED = [/^_headers$/, /^_redirects$/, /^service-worker/, /\.(br|gz)$/, /^brand\/screen-/];

// Kept once asked for: the font of the Vietnamese interface.
const ON_DEMAND = [/\/be-vietnam-pro\//];

const base = new URL("./", self.location.href);
const assets = self.assetsManifest.assets.filter(asset => !EXCLUDED.some(pattern => pattern.test(asset.url)));
const known = new Set(assets.map(asset => new URL(asset.url, base).href));
const onDemand = new Set(assets.filter(asset => ON_DEMAND.some(pattern => pattern.test(asset.url))).map(asset => new URL(asset.url, base).href));

self.addEventListener("install", event => event.waitUntil(install()));
self.addEventListener("activate", event => event.waitUntil(activate()));

self.addEventListener("message", event => {
  if (event.data?.type === "SKIP_WAITING") self.skipWaiting();
});

// Only files of this build are answered here; anything else is left to the browser untouched.
self.addEventListener("fetch", event => {
  const { request } = event;
  if (request.method !== "GET") return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;

  if (request.mode === "navigate" && !known.has(url.href)) {
    event.respondWith(answer(new URL(SHELL, base).href, request));   // a route of the app
  } else if (known.has(url.href)) {
    event.respondWith(answer(url.href, request));
  }
});

async function answer(key, request) {
  const cache = await caches.open(CACHE);
  const kept = await cache.match(key);
  if (kept) return kept;
  const response = await fetch(request);
  if (response.ok && onDemand.has(key)) await cache.put(key, response.clone());
  return response;
}

async function install() {
  const cache = await caches.open(CACHE);
  const previous = await openPrevious();
  const queue = [...assets];
  const worker = async () => {
    for (let asset = queue.shift(); asset; asset = queue.shift()) await store(cache, asset, previous);
  };
  await Promise.all(Array.from({ length: PARALLEL }, worker));
}

async function activate() {
  for (const key of await caches.keys()) {
    if (key.startsWith(CACHE_PREFIX) && key !== CACHE) await caches.delete(key);
  }
  await self.clients.claim();
}

async function store(target, asset, previous) {
  const url = new URL(asset.url, base).href;
  const unchanged = await reuse(url, asset.hash, previous);
  if (unchanged) {
    await target.put(url, unchanged);
    return;
  }
  if (onDemand.has(url)) return;

  // The host may add to the page on its way out (analytics, for one), so the shell alone is not hash-checked.
  const integrity = asset.url === SHELL ? "" : asset.hash;

  // Framework files have their hash in the name, so the copy this visit just downloaded is as good as a new one.
  const mode = asset.url.startsWith("_framework/") ? "default" : "no-cache";
  const response = await fetch(new Request(url, { cache: mode, integrity }));
  if (!response.ok) throw new Error(`${asset.url}: ${response.status}`);

  // Cloudflare Pages redirects /index.html to /, and a redirected response may not answer a navigation.
  await target.put(url, response.redirected ? await copy(response) : response);
}

// Files that did not change since the last version are copied over instead of downloaded again.
async function reuse(url, hash, previous) {
  for (const cache of previous) {
    const response = await cache.match(url);
    if (!response) continue;
    const digest = await crypto.subtle.digest("SHA-256", await response.clone().arrayBuffer());
    if (hash === "sha256-" + btoa(String.fromCharCode(...new Uint8Array(digest)))) return response;
  }
  return null;
}

async function openPrevious() {
  const keys = (await caches.keys()).filter(key => key.startsWith(CACHE_PREFIX) && key !== CACHE);
  return Promise.all(keys.map(key => caches.open(key)));
}

async function copy(response) {
  return new Response(await response.blob(), { status: response.status, statusText: response.statusText, headers: response.headers });
}
