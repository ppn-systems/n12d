// One listener for every number of a table, and the rows in view of a windowed one (data-windowed).
// .NET draws the rows; this script only says which are in view and keeps them still when rows above come or go.

export function attach(root, dotnet) {
  let live = true;
  let frame = 0;
  let rowHeight = 0;
  let sent = "";

  const windowed = () => root.dataset.windowed !== undefined;

  // Every row of a windowed table has the same height; it changes with the font size and the width of the page.
  const measure = () => { rowHeight = root.querySelector("tbody tr[data-row]")?.getBoundingClientRect().height ?? 0; };

  const report = () => {
    frame = 0;
    if (!live) return;
    const focused = !!root.querySelector("tbody :focus");
    let top = 0;
    let visible = 0;
    if (windowed()) {
      if (!rowHeight) measure();
      if (!rowHeight) return;
      top = Math.floor(root.scrollTop / rowHeight);
      visible = Math.ceil(root.clientHeight / rowHeight);
    }
    const holds = focused || (!windowed() && root.scrollTop > 0);
    const view = `${top} ${visible} ${holds}`;
    if (view === sent) return;
    sent = view;
    dotnet.invokeMethodAsync("View", top, visible, holds);
  };

  const later = () => { frame ||= requestAnimationFrame(report); };

  const click = event => {
    const cell = event.target.closest?.("button")?.closest("td");
    const row = cell?.closest("tr[data-row]");
    if (row) dotnet.invokeMethodAsync("Open", Number(row.dataset.row), cell.cellIndex - row.querySelectorAll("th").length);
  };

  const events = { click, scroll: later, focusin: later, focusout: later };
  for (const [name, handler] of Object.entries(events)) root.addEventListener(name, handler, { passive: true });
  const resized = new ResizeObserver(() => { rowHeight = 0; later(); });
  resized.observe(root);

  return {
    shift(rows) {
      if (!rowHeight) measure();
      root.scrollTop += rows * rowHeight;
    },
    reset() { root.scrollTop = 0; },
    detach() {
      live = false;
      cancelAnimationFrame(frame);
      resized.disconnect();
      for (const [name, handler] of Object.entries(events)) root.removeEventListener(name, handler);
    }
  };
}
