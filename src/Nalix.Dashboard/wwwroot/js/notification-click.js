// Imported by both service workers: shows the notifications of js/notifications.js and answers a click on them.
self.addEventListener("message", event => {
  if (event.data?.type !== "NOTIFY") return;
  const { title, options } = event.data;
  options.data.client = event.source?.id;
  event.waitUntil(self.registration.showNotification(title, options));
});

self.addEventListener("notificationclick", event => {
  event.notification.close();
  event.waitUntil(open(event.notification.data ?? {}));
});

// The tab that sent it comes back; if it is gone, any other tab of the dashboard, and only then a new one.
async function open({ page = "", client }) {
  const tabs = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
  const tab = tabs.find(known => known.id === client) ?? tabs[0];
  if (!tab) {
    await self.clients.openWindow(new URL(page, self.registration.scope).href);
    return;
  }
  tab.postMessage({ type: "OPEN", page });
  await tab.focus();
}
