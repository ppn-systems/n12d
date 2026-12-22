// Browser storage, theme switching and file download.
window.n12d = {
  storage: {
    area(kind) { return kind === "session" ? window.sessionStorage : window.localStorage; },
    get(kind, key) { try { return this.area(kind).getItem(key); } catch { return null; } },
    set(kind, key, value) { try { this.area(kind).setItem(key, value); } catch { } },
    remove(kind, key) { try { this.area(kind).removeItem(key); } catch { } }
  },
  setTheme(theme) {
    if (theme === "light" || theme === "dark") document.documentElement.dataset.theme = theme;
    else delete document.documentElement.dataset.theme;

    this.paintBars();
  },
  // The page's language picks the font (tokens.css) and what a screen reader sounds like.
  setLanguage(code) { document.documentElement.lang = code; },
  // Calls back when the tab is shown again or the network returns. One listener at a time; null removes it.
  onReturn(ref) { this.returned = ref; },
  // While on, the browser asks before it closes or reloads the page.
  guard(on) { window.onbeforeunload = on ? event => event.preventDefault() : null; },
  paintBars() {
    // The browser's own bars take the page colour, also when the theme was chosen here and not by the OS.
    const color = getComputedStyle(document.documentElement).getPropertyValue("--surface-page").trim();
    for (const meta of document.querySelectorAll('meta[name="theme-color"]')) meta.content = color;
  },
  isDark() {
    const theme = document.documentElement.dataset.theme;
    return theme ? theme === "dark" : window.matchMedia("(prefers-color-scheme: dark)").matches;
  },
  // Brings the current item of a sideways-scrolling strip into view.
  reveal(strip) {
    strip?.querySelector?.("[aria-current]")?.scrollIntoView({ block: "nearest", inline: "center", behavior: "smooth" });
  },
  async download(fileName, contentType, streamRef) {
    const buffer = await streamRef.arrayBuffer();
    const url = URL.createObjectURL(new Blob([buffer], { type: contentType }));
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
};

// index.html applied the stored theme before first paint; the stylesheets are in by now.
if (document.documentElement.dataset.theme) window.n12d.paintBars();

document.addEventListener("visibilitychange", () => { if (!document.hidden) window.n12d.returned?.invokeMethodAsync("Returned"); });
window.addEventListener("online", () => window.n12d.returned?.invokeMethodAsync("Returned"));
