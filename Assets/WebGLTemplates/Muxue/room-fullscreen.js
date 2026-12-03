function installRoomFullscreen(stage, enter, leave) {
  const canvas = stage.querySelector("canvas");
  const entry = stage.querySelector("#entry-room");
  const root = document.documentElement;
  const viewport = window.visualViewport;
  let immersive = false;
  let wasNative = false;

  function nativeElement() {
    return document.fullscreenElement || document.webkitFullscreenElement;
  }

  function resize() {
    if (immersive) {
      stage.style.setProperty("--screen-width", (viewport?.width ?? window.innerWidth) + "px");
      stage.style.setProperty("--screen-height", (viewport?.height ?? window.innerHeight) + "px");
      const style = getComputedStyle(stage);
      const left = parseFloat(style.paddingLeft);
      const top = parseFloat(style.paddingTop);
      const width = stage.clientWidth - left - parseFloat(style.paddingRight);
      const height = stage.clientHeight - top - parseFloat(style.paddingBottom);
      // Put the exit control in a black margin, including when the display is 16:9.
      const side = width / height >= 16 / 9;
      const rail = leave.offsetWidth + 4;
      const scale = Math.max(0, Math.min((width - (side ? rail : 0)) / 16,
                                          (height - (side ? 0 : rail)) / 9));
      const w = scale * 16;
      const h = scale * 9;
      const x = side ? Math.min((width - w) / 2, width - w - rail) : (width - w) / 2;
      const y = side ? (height - h) / 2 : Math.max((height - h) / 2, rail);
      for (const surface of [canvas, entry]) Object.assign(surface.style, {width: w + "px", height: h + "px",
        left: (left + x) + "px", top: (top + y) + "px"});
    }
    // The CSS content size is in room coordinates even when the stage is turned.
    const density = window.devicePixelRatio || 1;
    const w = Math.max(1, Math.round(canvas.clientWidth * density));
    const h = Math.max(1, Math.round(canvas.clientHeight * density));
    if (canvas.width !== w) canvas.width = w;
    if (canvas.height !== h) canvas.height = h;
  }

  function setImmersive(on) {
    immersive = on;
    root.classList.toggle("room-immersive", on);
    stage.classList.toggle("room-immersive", on);
    stage.classList.toggle("room-immersive-phone", on &&
      (navigator.maxTouchPoints > 0 || matchMedia("(pointer: coarse)").matches));
    if (!on) {
      for (const surface of [canvas, entry])
        for (const prop of ["width", "height", "top", "left"]) surface.style.removeProperty(prop);
    }
    resize();
    (on ? leave : enter).focus({preventScroll: true});
  }

  enter.addEventListener("click", () => {
    setImmersive(true);
    // Request native mode when available. The viewport layout is already active
    // when a browser declines the request or only supports fullscreen video.
    const target = stage.classList.contains("room-immersive-phone") ? root : stage;
    const request = target.requestFullscreen || target.webkitRequestFullscreen;
    try { Promise.resolve(request?.call(target)).catch(() => {}); } catch (_) {}
  });
  function close() {
    setImmersive(false);
    if (nativeElement()) {
      const exit = document.exitFullscreen || document.webkitExitFullscreen;
      try { Promise.resolve(exit?.call(document)).catch(() => {}); } catch (_) {}
    }
  }
  leave.addEventListener("click", close);
  function nativeChanged() {
    const native = Boolean(nativeElement());
    if (wasNative && !native && immersive) setImmersive(false);
    if (!immersive && native) close();
    wasNative = native;
    resize();
  }
  document.addEventListener("fullscreenchange", nativeChanged);
  document.addEventListener("webkitfullscreenchange", nativeChanged);
  document.addEventListener("keydown", e => {
    if (e.key === "Escape" && immersive) close();
  });
  window.addEventListener("resize", resize);
  viewport?.addEventListener("resize", resize);
  new ResizeObserver(resize).observe(canvas);
  resize();
}
