function installRoomInput(canvas, instance) {
  const activePointers = new Set();
  const outsidePointers = new Set();
  canvas.style.webkitTouchCallout = "none";
  canvas.addEventListener("contextmenu", e => {
    if (activePointers.size) e.preventDefault();
  });
  function notify(message) {
    instance.SendMessage("Room Camera", "BrowserPointer", message);
  }
  function reset() {
    activePointers.clear();
    notify("reset");
  }
  function send(phase, id, x, y) {
    if (phase === "begin") {
      instance.SendMessage("Room Camera", "EnableBrowserInput");
      activePointers.add(id);
    } else if (!activePointers.has(id)) {
      return;
    }
    if (phase === "end" || phase === "cancel") activePointers.delete(id);
    const rect = canvas.getBoundingClientRect();
    if (!rect.width || !rect.height) {
      reset();
      return;
    }
    const screenX = (x - rect.left) / rect.width;
    const screenY = (y - rect.top) / rect.height;
    const turned = getComputedStyle(canvas).getPropertyValue("--room-turned").trim() === "1";
    const nx = turned ? screenY : screenX;
    const ny = turned ? screenX : 1 - screenY;
    window.muxueListeningGesture = phase === "end";
    try {
      notify([phase, id, nx, ny].join(","));
      if (phase === "begin" && outsidePointers.size) notify("interrupt");
      if (phase === "end") window.muxueResumeListeningGesture?.();
    } finally {
      window.muxueListeningGesture = false;
    }
  }

  for (const [event, phase] of [["touchstart","begin"],["touchmove","move"],["touchend","end"],["touchcancel","cancel"]]) {
    canvas.addEventListener(event, e => {
      if (!e.isTrusted) return;
      for (const touch of e.changedTouches) {
        send(phase, touch.identifier, touch.clientX, touch.clientY);
      }
      if (phase === "begin" && e.touches.length > 1) notify("interrupt");
    }, {capture:true, passive:true});
  }
  for (const [event, phase] of [["pointerdown","begin"],["pointermove","move"],["pointerup","end"],["pointercancel","cancel"],["lostpointercapture","cancel"]]) {
    canvas.addEventListener(event, e => {
      if (!e.isTrusted || e.pointerType === "touch" || (phase === "begin" && e.button !== 0)) return;
      // Touch identifiers are nonnegative. Keep mouse and pen IDs separate.
      if (phase === "begin") canvas.setPointerCapture(e.pointerId);
      send(phase, -1 - e.pointerId, e.clientX, e.clientY);
    }, {capture:true});
  }
  window.addEventListener("touchstart", e => {
    if (e.isTrusted && !canvas.contains(e.target) && activePointers.size) notify("interrupt");
  }, {capture:true, passive:true});
  window.addEventListener("pointerdown", e => {
    if (!e.isTrusted || (e.pointerType !== "touch" && e.button !== 0)) return;
    if (!canvas.contains(e.target)) outsidePointers.add(e.pointerId);
    if (outsidePointers.size && activePointers.size) notify("interrupt");
  }, {capture:true});
  for (const event of ["pointerup", "pointercancel"]) {
    window.addEventListener(event, e => outsidePointers.delete(e.pointerId), {capture:true});
  }
  function leaveRoom() {
    outsidePointers.clear();
    reset();
  }
  window.addEventListener("blur", leaveRoom);
  window.addEventListener("pagehide", leaveRoom);
  window.addEventListener("muxue-viewport-change", leaveRoom);
  document.addEventListener("visibilitychange", () => {
    if (document.hidden) leaveRoom();
  });
}
