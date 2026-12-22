// Pointer, touch and arrow-key reading for every plot (marked data-plot) inside a chart.
// The guide line follows the pointer here through the --guide property; .NET only supplies the values.

const TOUCH_LINGER_MS = 2500;

export function attach(root, dotnet) {
  let fraction = -1;
  let sent = -1;
  let frame = 0;
  let linger = 0;
  let live = true;

  const send = () => {
    frame = 0;
    if (live && fraction !== sent) {
      sent = fraction;
      dotnet.invokeMethodAsync("Point", fraction);
    }
  };

  const point = value => {
    clearTimeout(linger);
    fraction = value;
    if (value < 0) {
      delete root.dataset.pointing;
    } else {
      root.style.setProperty("--guide", value);
      root.dataset.pointing = "";
    }
    frame ||= requestAnimationFrame(send);
  };

  const move = event => {
    const plot = event.target.closest?.("[data-plot]");
    if (!plot) {
      if (event.pointerType === "mouse") point(-1);
      return;
    }
    const box = plot.getBoundingClientRect();
    point(Math.min(1, Math.max(0, (event.clientX - box.left) / box.width)));
  };

  // A finger covers what it points at, so the reading stays for a moment after it lifts.
  const lift = event => {
    if (event.pointerType === "mouse") return;
    clearTimeout(linger);
    linger = setTimeout(() => point(-1), TOUCH_LINGER_MS);
  };

  const leave = event => { if (event.pointerType === "mouse") point(-1); };

  const key = event => {
    if (!event.target.matches?.("[data-plot]")) return;
    const step = { ArrowLeft: -0.01, ArrowRight: 0.01 }[event.key];
    if (step) {
      event.preventDefault();
      point(Math.min(1, Math.max(0, (fraction < 0 ? 1 : fraction) + step)));
    } else if (event.key === "Escape") {
      point(-1);
    }
  };

  const blur = () => point(-1);

  const events = { pointermove: move, pointerdown: move, pointerup: lift, pointercancel: lift, pointerleave: leave, keydown: key, focusout: blur };
  for (const [name, handler] of Object.entries(events)) root.addEventListener(name, handler);

  return {
    detach() {
      live = false;
      clearTimeout(linger);
      cancelAnimationFrame(frame);
      for (const [name, handler] of Object.entries(events)) root.removeEventListener(name, handler);
    }
  };
}
