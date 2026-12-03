// Room framing and the visible sprite alpha map use the same normalized coordinates as Unity.
function createRoomEntry(element, preset) {
  const ids = ["window", "lamp", "bowls", "hearth", "board", "clock"];
  const levels = /^[012]{6}$/.test(preset) ? Array.from(preset, Number) : ids.map(() => 0);
  const image = element.querySelector(".entry-image");
  const mask = new Image();
  mask.src = "Entry/hit.png";
  let pixels, press, completeHold;
  const ready = Promise.all([image.decode(), mask.decode()]).then(() => {
    const surface = document.createElement("canvas");
    surface.width = mask.naturalWidth;
    surface.height = mask.naturalHeight;
    const drawing = surface.getContext("2d", {willReadFrequently: true});
    drawing.drawImage(mask, 0, 0);
    pixels = drawing.getImageData(0, 0, surface.width, surface.height).data;
    levels.forEach((_, index) => updateLight(index));
  });

  function updateLight(index) {
    const light = element.querySelector('[data-light="' + ids[index] + '"]');
    if (!light) return;
    const level = levels[index];
    if (level && !light.getAttribute("src")) light.src = light.dataset.src;
    light.style.opacity = level === 2 ? "1" : level === 1 ? ".52" : "0";
  }
  function position(event) {
    const rect = element.getBoundingClientRect();
    const x = (event.clientX - rect.left) / rect.width;
    const y = (event.clientY - rect.top) / rect.height;
    const turned = getComputedStyle(element).getPropertyValue("--room-turned").trim() === "1";
    return turned ? [y, 1-x] : [x,y];
  }
  function indexAt(x, y) {
    if (!pixels || x < 0 || y < 0 || x >= 1 || y >= 1) return -1;
    return pixels[4 * (Math.floor(y * mask.height) * mask.width + Math.floor(x * mask.width))] - 1;
  }
  function release() {
    press = null;
    if (completeHold) { completeHold(); completeHold = null; }
  }
  element.addEventListener("pointerdown", event => {
    if (!event.isPrimary || event.button !== 0) { release(); return; }
    const [x, y] = position(event);
    const index = indexAt(x, y);
    if (index < 0) return;
    press = {id: event.pointerId, index, x, y};
    element.setPointerCapture(event.pointerId);
  });
  element.addEventListener("pointermove", event => {
    if (!press || press.id !== event.pointerId) return;
    const [x, y] = position(event);
    if (Math.hypot(x-press.x, y-press.y) > .025) release();
  });
  element.addEventListener("pointerup", event => {
    if (!press || press.id !== event.pointerId) return;
    const index = press.index;
    const [x,y] = position(event);
    if (index === indexAt(x,y) && Math.hypot(x-press.x,y-press.y) <= .025) {
      levels[index] = (levels[index] + 1) % 3;
      updateLight(index);
      window.dispatchEvent(new CustomEvent("muxue-level", {
        detail: {id:ids[index], level:levels[index], gesture:event.isTrusted}
      }));
      const ripple = element.querySelector(".entry-touch");
      ripple.style.left = x*100+"%";
      ripple.style.top = y*100+"%";
      ripple.animate([{opacity:.9,scale:".45"},{opacity:0,scale:"1.2"}], 410);
    }
    release();
  });
  for (const name of ["pointercancel","lostpointercapture"]) element.addEventListener(name, release);
  window.addEventListener("blur", release);
  return {ready, code: () => levels.join(""), settled: () => press ?
    new Promise(resolve => {completeHold = resolve;}) : Promise.resolve()};
}
