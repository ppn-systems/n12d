// One listener for every number of a table, and the rows in view of a windowed one (data-windowed).
// .NET draws the rows; this script only says which are in view and keeps them still when rows above come or go.

let hint;

function hideHint() {
  hint?.remove();
  hint = undefined;
}

function showHint(cell, text, scope) {
  if (hint?.cell === cell && hint.firstChild.textContent === text) return;
  hideHint();
  hint = document.createElement("div");
  hint.cell = cell;
  hint.className = "ui-hint";
  hint.setAttribute("aria-hidden", "true"); // The cell itself has the whole text.
  hint.append(Object.assign(document.createElement("strong"), { textContent: text }));
  if (scope) hint.append(Object.assign(document.createElement("span"), { textContent: scope }));
  document.body.append(hint);
  const at = cell.getBoundingClientRect();
  const { width, height } = hint.getBoundingClientRect();
  hint.style.left = `${Math.max(8, Math.min(at.left, innerWidth - width - 8))}px`;
  hint.style.top = `${at.bottom + height + 8 > innerHeight ? at.top - height - 4 : at.bottom + 4}px`;
}

addEventListener("keydown", event => { if (event.key === "Escape") hideHint(); });
addEventListener("scroll", hideHint, { capture: true, passive: true });
addEventListener("pointerdown", hideHint, { capture: true, passive: true });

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

  // Pointing at a type, or at a text that is cut off, shows it in full; on a touch screen a tap does.
  const point = event => {
    const cell = event.target.closest?.("tbody .is-text, tbody th");
    const text = cell?.querySelector("span");
    const scope = cell?.querySelector("small");
    if (text && (scope || [text, cell].some(e => e.scrollWidth > e.clientWidth))) showHint(cell, text.textContent, scope?.textContent);
    else hideHint();
  };

  const click = event => {
    point(event);
    const cell = event.target.closest?.("button")?.closest("td");
    const row = cell?.closest("tr[data-row]");
    if (row) dotnet.invokeMethodAsync("Open", Number(row.dataset.row), cell.cellIndex - row.querySelectorAll("th").length);
  };

  const events = { click, pointerover: point, pointerleave: hideHint, scroll: later, focusin: later, focusout: later };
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
      hideHint();
      cancelAnimationFrame(frame);
      resized.disconnect();
      for (const [name, handler] of Object.entries(events)) root.removeEventListener(name, handler);
    }
  };
}
