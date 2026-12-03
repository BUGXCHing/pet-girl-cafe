(() => {
  "use strict";

  const presetIds = ["window", "lamp", "bowls", "hearth", "board", "clock"];
  const characterId = "girl";
  const ids = [...presetIds, characterId];
  const selected = new URLSearchParams(location.search).get("mix") || "";
  const levels = [...(/^[012]{6}$/.test(selected) ? Array.from(selected, Number) : presetIds.map(() => 0)), 0];
  const resume = document.getElementById("resume-room");
  const status = document.getElementById("sleep-status");
  const AudioContext = window.AudioContext || window.webkitAudioContext;
  const OfflineAudioContext = window.OfflineAudioContext || window.webkitOfflineAudioContext;
  const manifestUrl = new URL("RoomAudio/manifest.json", location.href).href;
  const fadeSeconds = 0.38;
  let config;
  let manifest;
  let context;
  let mixBus;
  let loading;
  let ready = false;
  let cached = false;
  let fetchFailed = false;
  let playbackFailed = false;
  let paused = false;
  let idleSuspending = false;
  let previousAudioSessionType;
  let characterResumePending = false;
  const tracks = new Map();
  const voices = new Map();

  // The Unity voices remain the fallback on browsers without Web Audio.
  window.muxueNativeAudioActive = Boolean(AudioContext && OfflineAudioContext);

  function updateControls() {
    const hasMix = levels.some(Boolean);
    const playing = hasMix && context?.state === "running" && !paused;
    const needsResume = playbackFailed || [...voices.values()].some(voice => voice.mediaFailed);
    const audible = playing && ids.some((id, index) => {
      const track = manifest?.[id]?.[levels[index] === 1 ? "quiet" : "loud"];
      const voice = voices.get(track?.file);
      return levels[index] > 0 && voice && (!voice.media || (voice.mediaPlaying && !voice.media.paused));
    });
    resume.hidden = !window.muxueNativeAudioActive ||
      (!fetchFailed && (!hasMix || (playing && !needsResume)));
    resume.textContent = fetchFailed ? "重试加载" : "继续播放";
    status.dataset.audioReady = String(ready);
    status.dataset.audioCached = String(cached);

    let message;
    if (!window.muxueNativeAudioActive) message = "点击棋室里的物件，开启或调节声音。";
    else if (fetchFailed) message = "部分棋室音频加载失败，可以重试。";
    else if (hasMix && (!playing || needsResume)) message = "点「继续播放」收听当前组合。";
    else if (!ready) message = audible ? "正在播放，其他音轨仍在加载…" : "正在加载棋室音轨…";
    else if (audible) message = "正在播放，断网后可继续切换声音。";
    else message = "音轨已就绪，点选道具即可收听。";
    if (status.textContent !== message) status.textContent = message;
  }

  function openCache() {
    return new Promise((resolve) => {
      try {
        const request = indexedDB.open("muxue-room-wav-v1", 1);
        request.onupgradeneeded = () => request.result.createObjectStore("assets");
        request.onsuccess = () => resolve(request.result);
        request.onerror = request.onblocked = () => resolve(null);
      } catch (_) {
        resolve(null);
      }
    });
  }

  function cacheRequest(database, url, content) {
    if (!database) return Promise.resolve(null);
    return new Promise((resolve) => {
      try {
        const reading = content === undefined;
        const transaction = database.transaction("assets", reading ? "readonly" : "readwrite");
        const assets = transaction.objectStore("assets");
        const request = reading ? assets.get(url) : assets.put(content, url);
        transaction.oncomplete = () => resolve(request.result ?? null);
        transaction.onabort = transaction.onerror = () => resolve(null);
      } catch (_) {
        resolve(null);
      }
    });
  }

  function validateManifest(value) {
    const supportedIds = value?.modules?.[characterId] === undefined ? presetIds : ids;
    if (value?.version !== 1 || !supportedIds.every((id) => ["quiet", "loud"].every((mode) => {
      const track = value.modules?.[id]?.[mode];
      const format = id === characterId ? /^[\w-]+\.(wav|mp3)$/ : /^[\w-]+\.wav$/;
      return format.test(track?.file || "") &&
        Number.isFinite(track.gain) && track.gain >= 0 && track.gain <= 1;
    }))) throw new Error("Invalid room audio manifest");
    if (value.revision !== undefined && !/^[a-f0-9]{64}$/.test(value.revision))
      throw new Error("Invalid room audio revision");
    return value;
  }

  function prepareTrack(file, data, decoder) {
    if (!file.endsWith(".mp3")) return decoder.decodeAudioData(data).then(buffer => ({ buffer }));
    if (!data.byteLength) throw new Error("Empty room MP3: " + file);
    // A self-contained source stays playable in WebKit after a network change.
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () => resolve({ mediaUrl: reader.result });
      reader.onerror = () => reject(reader.error);
      reader.readAsDataURL(new Blob([data], { type: "audio/mpeg" }));
    });
  }

  async function readManifest(database) {
    const stored = await cacheRequest(database, manifestUrl);
    let value;
    try {
      const response = await fetch(manifestUrl, { cache: "no-cache" });
      if (!response.ok) throw new Error("Room audio manifest HTTP " + response.status);
      value = validateManifest(await response.json());
    } catch (error) {
      if (stored === null) throw error;
      return validateManifest(stored);
    }
    return value;
  }

  async function readTrack(database, file, revision, decoder) {
    const url = new URL(file, manifestUrl);
    if (revision) url.searchParams.set("v", revision);
    const key = url.href;
    const stored = await cacheRequest(database, key);
    if (stored instanceof ArrayBuffer) {
      try {
        return { ...await prepareTrack(file, stored, decoder), persisted: true };
      } catch (_) {
        // Replace an unreadable entry with a fresh copy.
      }
    }

    const response = await fetch(url, stored === null ? undefined : { cache: "reload" });
    if (!response.ok) throw new Error("Room audio HTTP " + response.status + ": " + url);
    const data = await response.arrayBuffer();
    const track = await prepareTrack(file, file.endsWith(".mp3") ? data : data.slice(0), decoder);
    const persisted = await cacheRequest(database, key, data) !== null;
    return { ...track, persisted };
  }

  let requestTrack;
  let backgroundAllowed = false;

  function selectedFiles() {
    return ids.flatMap((id, index) => {
      if (!levels[index]) return [];
      const track = manifest?.[id]?.[levels[index] === 1 ? "quiet" : "loud"];
      return track ? [track.file] : [];
    });
  }

  function loadSelected() {
    if (!requestTrack) return;
    // A tap can start immediately even while another file is filling the cache.
    for (const file of selectedFiles()) requestTrack(file).catch(() => {});
  }

  function preload() {
    if (loading || ready || !window.muxueNativeAudioActive) return;
    fetchFailed = false;
    loading = (async () => {
      const database = await openCache();
      try {
        config ??= await readManifest(database);
        manifest = config.modules;
        const decoder = new OfflineAudioContext(2, 1, 24000);
        const pending = new Map();
        requestTrack = file => {
          if (tracks.has(file)) return Promise.resolve();
          if (!pending.has(file)) {
            const task = readTrack(database, file, config.revision, decoder).then(audio => {
              tracks.set(file, audio);
              applyMix();
              updateControls();
            }).finally(() => pending.delete(file));
            pending.set(file, task);
          }
          return pending.get(file);
        };
        const files = new Set([...selectedFiles(), ...["lamp", "clock", "bowls", "hearth", "window", "board", "girl"]
          .flatMap(id => manifest[id] ? [manifest[id].quiet.file, manifest[id].loud.file] : [])]);
        loadSelected();
        let failed;
        for (const file of files) {
          // Let Unity use the connection during startup. Requested tracks bypass this wait.
          if (!backgroundAllowed && file !== manifest.lamp.quiet.file) await engineOrIdle;
          try { await requestTrack(file); } catch (error) { failed = error; }
        }
        if (failed && [...files].some(file => !tracks.has(file))) throw failed;
        if ([...files].every(file => tracks.get(file)?.persisted))
          cached = await cacheRequest(database, manifestUrl, config) !== null;
        ready = true;
      } finally {
        requestTrack = null;
        database?.close();
      }
    })().catch(error => {
      console.warn("Could not prepare room audio", error);
      fetchFailed = true;
    }).finally(() => { loading = null; updateControls(); });
    updateControls();
  }

  let allowBackground;
  const engineOrIdle = new Promise(resolve => { allowBackground = resolve; });
  function fillCache() { backgroundAllowed = true; allowBackground(); }
  window.addEventListener("muxue-engine-ready", fillCache, {once: true});
  window.addEventListener("muxue-room-visible", () => {
    preload();
    setTimeout(fillCache, 15000);
  }, {once: true});

  function connectMixBus(audio) {
    const bus = audio.createGain();
    const shaper = audio.createWaveShaper();
    // Scale into the shaper's [-1, 1] input domain before applying the curve.
    // The manifest gains together are below this input range.
    const inputRange = 4;
    const knee = 0.7;
    const ceiling = 0.8;
    const curve = new Float32Array(8193);
    for (let i = 0; i < curve.length; i++) {
      const sample = (2 * i / (curve.length - 1) - 1) * inputRange;
      const magnitude = Math.abs(sample);
      const limited = magnitude <= knee ? magnitude :
        knee + (ceiling - knee) * Math.tanh((magnitude - knee) / (ceiling - knee));
      curve[i] = Math.sign(sample) * limited;
    }
    bus.gain.value = 1 / inputRange;
    shaper.curve = curve;
    shaper.oversample = "4x";
    bus.connect(shaper);
    shaper.connect(audio.destination);
    return bus;
  }

  function startVoice(file, when) {
    const track = tracks.get(file);
    const gain = context.createGain();
    let source, media;
    if (track.mediaUrl) {
      media = new Audio();
      media.loop = true;
      media.preload = "none";
      media.src = track.mediaUrl;
      source = context.createMediaElementSource(media);
    } else {
      source = context.createBufferSource();
      source.buffer = track.buffer;
      source.loop = true;
    }
    source.connect(gain);
    gain.connect(mixBus);
    gain.gain.setValueAtTime(0, when);
    if (!media) source.start(when);
    const voice = { source, gain, media, mediaGeneration: 0, from: 0, to: 0, start: when, end: when, stopTimer: null };
    voices.set(file, voice);
    return voice;
  }

  function playMedia(voice, trusted) {
    if (!voice.media || (voice.mediaPlaying && !voice.media.paused) ||
        (!trusted && (voice.mediaPending || voice.mediaFailed))) return;
    const generation = ++voice.mediaGeneration;
    voice.mediaPending = true;
    voice.mediaFailed = false;
    voice.media.play().then(() => {
      if (voice.mediaGeneration !== generation) return;
      voice.mediaPlaying = true;
    }).catch(() => {
      if (voice.mediaGeneration !== generation) return;
      voice.mediaFailed = true;
    }).finally(() => {
      if (voice.mediaGeneration !== generation) return;
      voice.mediaPending = false;
      updateControls();
    });
  }

  function pauseMedia(voice) {
    ++voice.mediaGeneration;
    voice.media.pause();
    voice.mediaPlaying = voice.mediaPending = voice.mediaFailed = false;
  }

  function fadeVoice(file, voice, target, when) {
    if (voice.to === target) return;
    const { start, end, from, to } = voice;
    const current = when >= end ? to : from + (to - from) * (when - start) / (end - start);
    const volume = voice.gain.gain;
    volume.cancelScheduledValues(when);
    volume.setValueAtTime(current, when);
    volume.linearRampToValueAtTime(target, when + fadeSeconds);
    voice.from = current;
    voice.to = target;
    voice.start = when;
    voice.end = when + fadeSeconds;
    clearTimeout(voice.stopTimer);
    if (target === 0) {
      if (voice.media && !voice.mediaPlaying) pauseMedia(voice);
      const stopWhenQuiet = () => {
        const remaining = voice.end - context.currentTime;
        if (remaining > 0) {
          // A suspended clock resumes from the same point. Check again on resume.
          if (context.state === "running") voice.stopTimer = setTimeout(stopWhenQuiet, remaining * 1000 + 20);
          else voice.stopTimer = null;
          return;
        }
        stopVoice(file, voice);
        suspendWhenSilent();
      };
      voice.stopWhenQuiet = stopWhenQuiet;
      voice.stopTimer = setTimeout(stopWhenQuiet, fadeSeconds * 1000 + 20);
    }
  }

  function stopVoice(file, voice) {
    clearTimeout(voice.stopTimer);
    if (voice.media) {
      pauseMedia(voice);
      voice.media.removeAttribute("src");
      voice.media.load();
    } else {
      voice.source.stop();
    }
    voice.source.disconnect();
    voice.gain.disconnect();
    voices.delete(file);
  }

  function setAudioSession(active) {
    const session = navigator.audioSession;
    if (!session) return;
    try {
      if (active && previousAudioSessionType === undefined) {
        const previous = session.type;
        session.type = "playback";
        previousAudioSessionType = previous;
      } else if (!active && previousAudioSessionType !== undefined) {
        session.type = previousAudioSessionType;
        previousAudioSessionType = undefined;
      }
    } catch (_) {
      // The browser may decline a change in audio session type.
    }
  }

  function suspendWhenSilent() {
    if (!context || levels.some(Boolean)) return;
    if (context.state !== "running") {
      for (const [file, voice] of voices) stopVoice(file, voice);
    }
    if (voices.size) return;
    setAudioSession(false);
    if (context.state === "running" && !idleSuspending) {
      idleSuspending = true;
      context.suspend().catch(() => {}).finally(() => {
        idleSuspending = false;
        updateControls();
      });
    }
  }

  function applyMix(trusted = false) {
    if (!manifest || !context || paused) {
      suspendWhenSilent();
      return;
    }
    const running = context.state === "running";
    const targets = new Map();
    for (const [index, id] of ids.entries()) {
      if (levels[index] === 0) continue;
      const track = manifest[id]?.[levels[index] === 1 ? "quiet" : "loud"];
      if (track && tracks.has(track.file)) targets.set(track.file, track.gain);
    }
    const now = context.currentTime;
    for (const [file, gain] of targets) {
      if (gain <= 0 || !(running || (trusted && tracks.get(file).mediaUrl))) continue;
      const voice = voices.get(file) || startVoice(file, now);
      playMedia(voice, trusted);
    }
    for (const [file, voice] of voices) {
      if (!running && !targets.has(file)) {
        stopVoice(file, voice);
        continue;
      }
      fadeVoice(file, voice, targets.get(file) || 0, now);
      if (voice.to === 0 && voice.stopTimer === null) voice.stopWhenQuiet();
    }
    suspendWhenSilent();
  }

  function updateMediaSession() {
    const session = navigator.mediaSession;
    if (session) {
      const active = levels.some(Boolean);
      session.playbackState = active ? (context?.state === "running" && !paused ? "playing" : "paused") : "none";
    }
  }

  function unlock(trusted = false) {
    if (!window.muxueNativeAudioActive || !levels.some(Boolean)) return;
    paused = false;
    playbackFailed = false;
    try {
      if (!context) {
        context = new AudioContext();
        mixBus = connectMixBus(context);
        context.addEventListener("statechange", () => {
          applyMix();
          updateControls();
          updateMediaSession();
        });
        try {
          if (navigator.mediaSession) {
            navigator.mediaSession.metadata = new MediaMetadata({ title: "墨雪" });
            navigator.mediaSession.setActionHandler("play", () => unlock(true));
            navigator.mediaSession.setActionHandler("pause", () => {
              paused = true;
              for (const voice of voices.values()) if (voice.media) pauseMedia(voice);
              context.suspend().catch(() => {});
              updateControls();
              updateMediaSession();
            });
          }
        } catch (_) {
          // Audio and media session controls are browser-dependent.
        }
      }
      // Call resume in the original pointer or button event, before loading or decoding.
      setAudioSession(true);
      const starting = context.resume();
      if (trusted) applyMix(true);
      starting.then(() => {
        if (context.state === "running") characterResumePending = false;
        applyMix();
        updateControls();
        updateMediaSession();
      }).catch(() => {
        playbackFailed = true;
        updateControls();
      });
    } catch (_) {
      playbackFailed = true;
      updateControls();
    }
  }

  window.addEventListener("muxue-level", ({ detail }) => {
    const index = ids.indexOf(detail?.id);
    if (index < 0 || ![0, 1, 2].includes(detail.level)) return;
    levels[index] = detail.level;
    const trusted = detail.gesture === true;
    const characterSelected = detail.id === characterId && detail.level > 0;
    const needsUnlock = (trusted || characterSelected) &&
      (context?.state !== "running" || idleSuspending || paused);
    if (detail.id === characterId && detail.level === 0) characterResumePending = false;
    if (trusted || characterSelected) { preload(); loadSelected(); }
    if (needsUnlock && levels.some(Boolean)) {
      if (characterSelected && !trusted) characterResumePending = true;
      unlock(trusted);
    } else {
      applyMix(trusted);
    }
    updateControls();
    updateMediaSession();
  });

  // The character hold can complete between browser gestures. Retry inside
  // the trusted release if the browser has left its audio context suspended.
  window.muxueResumeListeningGesture = () => {
    if (characterResumePending) unlock(true);
    else applyMix(true);
  };

  resume.addEventListener("click", () => {
    unlock(true);
    preload();
  });
  window.addEventListener("pageshow", updateControls);
  document.addEventListener("visibilitychange", updateControls);

  updateControls();
})();
