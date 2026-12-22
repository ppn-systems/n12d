// The native <dialog> does the work: it keeps the rest of the page out of reach, holds the focus and gives it back.
// This only reports when the user wants to close it.
export function attach(dialog, dotnet) {
  let locked = false;
  let pressed = false;
  const dismissed = () => dotnet.invokeMethodAsync("Dismissed");

  const cancel = event => {
    if (event.target !== dialog) return;
    // The page decides, so that its state and the dialog never disagree.
    event.preventDefault();
    if (!locked) dismissed();
  };

  // A browser may close the dialog in spite of all that, for example on a second Escape.
  const close = () => { if (dialog.dataset.open !== undefined) { delete dialog.dataset.open; dismissed(); } };

  // Beside the panel means on the dialog element itself. Both halves of the click count: a text selection that ends out there does not close.
  const down = event => { pressed = event.target === dialog; };
  const click = event => { if (pressed && event.target === dialog && !locked) dismissed(); };

  const events = { cancel, close, pointerdown: down, click };
  for (const [name, handler] of Object.entries(events)) dialog.addEventListener(name, handler);

  const title = () => dialog.querySelector("[autofocus]");
  return {
    open() { if (!dialog.open) { dialog.showModal(); dialog.dataset.open = ""; title()?.focus(); } },
    close() { delete dialog.dataset.open; if (dialog.open) dialog.close(); },
    lock(on) { locked = on; },
    restart() { title()?.focus(); dialog.querySelector(".ui-dialog__body")?.scrollTo(0, 0); },
    detach() {
      for (const [name, handler] of Object.entries(events)) dialog.removeEventListener(name, handler);
      delete dialog.dataset.open;
      if (dialog.open) dialog.close();
    }
  };
}
