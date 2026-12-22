// Registers the service worker and decides when a new version may take over.
//
// Before the dashboard is open (splash, connect screen, or a build that fails to start) there is nothing to
// lose, so a new version is applied at once: a broken build can never lock anyone out. While it is open the
// page is asked instead (UpdateNotice.razor).
window.n12dUpdate = (() => {
  const CHECK_EVERY_MS = 60 * 60 * 1000;
  let registration = null;
  let page = null;
  let reloading = false;

  const offer = () => {
    if (!registration?.waiting || !navigator.serviceWorker.controller) return;
    if (page) page.invokeMethodAsync("Ready");
    else registration.waiting.postMessage({ type: "SKIP_WAITING" });
  };

  if ("serviceWorker" in navigator) {
    // The first install also takes control; only a replaced version calls for a reload.
    let controlled = !!navigator.serviceWorker.controller;
    navigator.serviceWorker.addEventListener("controllerchange", () => {
      if (controlled && !reloading) {
        reloading = true;
        location.reload();
      }
      controlled = true;
    });

    // After load, so that a first visit does not compete with its own download.
    window.addEventListener("load", async () => {
      try {
        registration = await navigator.serviceWorker.register("service-worker.js", { updateViaCache: "none" });
      } catch {
        return;   // private windows and blocked storage: the app works, it is only not kept
      }
      offer();
      registration.addEventListener("updatefound", () => {
        const next = registration.installing;
        next?.addEventListener("statechange", () => { if (next.state === "installed") offer(); });
      });

      // A dashboard stays open for days, so it also has to ask.
      const check = () => registration.update().catch(() => { });
      setInterval(check, CHECK_EVERY_MS);
      document.addEventListener("visibilitychange", () => { if (!document.hidden) check(); });
    });
  }

  return {
    hold(ref) { page = ref; offer(); },
    release() { page = null; },
    apply() {
      if (registration?.waiting) registration.waiting.postMessage({ type: "SKIP_WAITING" });
      else location.reload();
    }
  };
})();
