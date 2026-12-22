// Installing the dashboard as an app. Loaded before Blazor: the browser offers the prompt early, and only once.
window.n12dInstall = (() => {
  const watchers = new Set();
  let deferred = null;
  let done = false;

  const standalone = () => navigator.standalone === true
    || ["standalone", "minimal-ui", "window-controls-overlay", "fullscreen"].some(mode => matchMedia(`(display-mode: ${mode})`).matches);

  // iPadOS calls itself a Mac; the touch screen gives it away.
  const ios = () => /iPad|iPhone|iPod/.test(navigator.userAgent) || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1);

  const state = () => done || standalone() ? "installed" : deferred ? "prompt" : ios() ? "ios" : "menu";
  const tell = () => watchers.forEach(ref => ref.invokeMethodAsync("Changed", state()));

  window.addEventListener("beforeinstallprompt", event => {
    event.preventDefault();
    deferred = event;
    tell();
  });
  window.addEventListener("appinstalled", () => {
    done = true;
    deferred = null;
    tell();
  });

  return {
    ios,
    standalone,
    // Answers with the state instead of calling back: the component may be gone again before a call arrives.
    watch(ref) {
      watchers.add(ref);
      return state();
    },
    // A reference arrives as a new object each time, so it is found by its id.
    unwatch(ref) { watchers.forEach(known => { if (known._id === ref._id) watchers.delete(known); }); },
    async prompt() {
      const event = deferred;
      if (!event) return;
      deferred = null;             // a prompt works once; the browser sends another event if it may be asked again
      await event.prompt();
      tell();
    }
  };
})();
