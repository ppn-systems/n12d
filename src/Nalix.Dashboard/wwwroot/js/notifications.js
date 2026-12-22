// Notifications of the browser itself, without a push service: they come from this page, so they need it to be open.
window.n12dNotifications = (() => {
  const TAG = "n12d-";
  let page = null;

  const access = () => {
    if (n12dInstall.ios() && !n12dInstall.standalone()) return "install";
    if (!window.isSecureContext || !("Notification" in window) || !("serviceWorker" in navigator)) return "unsupported";
    return Notification.permission;
  };

  const report = () => page?.invokeMethodAsync("Report", access(), document.hidden);

  // Whoever looks at the dashboard needs no notification any more.
  const clear = async () => {
    const registration = await navigator.serviceWorker?.getRegistration();
    for (const shown of await registration?.getNotifications?.() ?? []) {
      if (shown.tag.startsWith(TAG)) shown.close();
    }
  };

  document.addEventListener("visibilitychange", () => {
    report();
    if (!document.hidden) clear();
  });

  // A click on a notification (js/notification-click.js): go there without a reload, which would drop the samples.
  navigator.serviceWorker?.addEventListener("message", event => {
    if (event.data?.type === "OPEN") Blazor.navigateTo(event.data.page);
  });

  return {
    async watch(ref) {
      page = ref;
      await report();

      // The permission can change in the browser's settings while the page is open.
      try {
        (await navigator.permissions.query({ name: "notifications" })).onchange = report;
      } catch { }
    },
    async request() {
      if (access() === "default") await Notification.requestPermission();
      return access();
    },
    // The worker shows it: Android has no other way, and a worker knows which window to bring back.
    async show(tag, title, body, target, silent) {
      if (!document.hidden || access() !== "granted") return;
      const registration = await navigator.serviceWorker.ready;
      registration.active.postMessage({
        type: "NOTIFY",
        title,
        options: {
          tag: TAG + tag,
          body,
          silent,
          renotify: !silent,
          lang: document.documentElement.lang,
          icon: new URL("brand/icon-192.png", document.baseURI).href,
          data: { page: target }
        }
      });
    }
  };
})();
