"""Measure the six ambience sources using the gains in a built RoomAudio manifest."""

import argparse
from concurrent.futures import ThreadPoolExecutor
import json
import math
from pathlib import Path
import random
import re
import shutil
import subprocess
import wave

import numpy as np


MODULES = ("board", "bowls", "clock", "hearth", "lamp", "window")
LEVELS = ("quiet", "loud")
SAMPLE_RATE = 24000
MIX_SECONDS = 60


def load_tracks(audio_root):
    manifest = json.loads((audio_root / "manifest.json").read_text(encoding="utf-8"))["modules"]
    samples_by_path = {}
    tracks = {}
    for module in MODULES:
        for level in LEVELS:
            state = manifest[module][level]
            path = audio_root / state["file"]
            if path not in samples_by_path:
                with wave.open(str(path), "rb") as wav:
                    if (wav.getframerate(), wav.getnchannels(), wav.getsampwidth()) != (SAMPLE_RATE, 2, 2):
                        raise ValueError(f"{path} must be 24 kHz stereo 16-bit PCM")
                    frame_count = wav.getnframes()
                    if not frame_count:
                        raise ValueError(f"{path} contains no audio")
                    data = wav.readframes(frame_count)
                    if len(data) != frame_count * 4:
                        raise ValueError(f"{path} ended before the declared number of frames")
                samples_by_path[path] = np.frombuffer(data, dtype="<i2").reshape(-1, 2).astype(np.float32) / 32768
            gain = float(state["gain"])
            if not math.isfinite(gain) or gain < 0:
                raise ValueError(f"Invalid gain for {module} ({level}): {gain}")
            tracks[module, level] = samples_by_path[path] * gain
    return tracks


def measure(ffmpeg, samples):
    result = subprocess.run(
        [ffmpeg, "-hide_banner", "-nostats", "-f", "f32le", "-ar", str(SAMPLE_RATE),
         "-ac", "2", "-i", "-", "-af", "ebur128=peak=true:framelog=info", "-f", "null", "-"],
        input=samples.astype("<f4", copy=False).tobytes(), capture_output=True,
    )
    log = result.stderr.decode(errors="replace")
    if result.returncode or "Summary:" not in log:
        raise RuntimeError(f"FFmpeg ebur128 failed:\n{log[-2000:]}")
    frames, summary = log.rsplit("Summary:", 1)
    number = r"(-?(?:\d+(?:\.\d+)?|inf))"
    integrated = float(re.search(r"I:\s+" + number + r" LUFS", summary)[1])
    peak = float(re.search(r"Peak:\s+" + number + r" dB(?:FS|TP)", summary)[1])
    momentary = [float(value) for value in re.findall(r"M:\s+" + number, frames)]
    active = sorted(value for value in momentary if value > max(-70, integrated - 10))
    p90 = active[math.ceil(0.9 * len(active)) - 1] if active else None
    return integrated, p90, peak


def render(indices, layers, offsets):
    mixed = np.zeros((len(indices), 2), dtype=np.float32)
    for track, offset in zip(layers, offsets):
        mixed += track[(indices + offset) % len(track)]
    return mixed


def fmt(values):
    return " / ".join(f"{value:.1f}" if value is not None else "n/a" for value in values)


def report_mixes(ffmpeg, tracks, phases):
    indices = np.arange(MIX_SECONDS * SAMPLE_RATE)
    combinations = [
        ("hearth", "lamp"), ("window", "board"), ("window", "hearth", "lamp"),
        ("window", "board", "hearth", "lamp"), MODULES,
    ]
    scenarios = [(f"{'+'.join(modules)} ({level})", [(module, level) for module in modules])
                 for level in LEVELS for modules in combinations]
    for window, others in (("loud", "quiet"), ("quiet", "loud")):
        scenarios.append((
            f"window ({window}) + board+hearth+lamp ({others})",
            [("window", window), *((module, others) for module in ("board", "hearth", "lamp"))],
        ))

    with ThreadPoolExecutor(max_workers=4) as pool:
        for label, keys in scenarios:
            layers = [tracks[key] for key in keys]

            def phase_measurement(seed):
                rng = random.Random(seed)
                offsets = [rng.randrange(len(track)) if seed is not None else 0 for track in layers]
                return measure(ffmpeg, render(indices, layers, offsets))

            phase_zero, *random_phases = pool.map(phase_measurement, [None, *range(phases)])
            print(f"{label}: {fmt(phase_zero)}")
            if random_phases:
                metric_values = [[value for value in values if value is not None]
                                 for values in zip(*random_phases)]
                low = [min(values, default=None) for values in metric_values]
                high = [max(values, default=None) for values in metric_values]
                print(f"  random min [{fmt(low)}], max [{fmt(high)}]")

    print("\nSame-polarity peak alignment stress case, all six loud (dBTP)")
    layers = [tracks[module, "loud"] for module in MODULES]
    for channel, label in enumerate(("left", "right")):
        for polarity in (1, -1):
            offsets = [int(np.argmax(polarity * track[:, channel])) - SAMPLE_RATE for track in layers]
            peak = measure(ffmpeg, render(indices, layers, offsets))[2]
            print(f"{label} {polarity:+}: {peak:.1f}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--web-root", type=Path, required=True, help="directory containing RoomAudio/")
    parser.add_argument("--phases", type=int, default=12,
                        help="number of seeded offsets per mix, in addition to phase zero")
    args = parser.parse_args()
    if args.phases < 0:
        parser.error("--phases cannot be negative")
    ffmpeg = shutil.which("ffmpeg")
    if not ffmpeg:
        parser.error("install FFmpeg and ensure the ffmpeg executable is on PATH")

    try:
        tracks = load_tracks(args.web_root / "RoomAudio")
        print("Integrated LUFS / active 400 ms P90 LUFS / true peak dBTP")
        print("P90 uses 100 ms hops above max(-70 LUFS, integrated - 10 LU).")
        print("\nSingles (one WAV per level)")
        for (module, level), samples in tracks.items():
            print(f"{module} {level}: {fmt(measure(ffmpeg, samples))}")
        print(f"\nMixes ({MIX_SECONDS} seconds, looped stereo PCM before encoding)")
        report_mixes(ffmpeg, tracks, args.phases)
    except (OSError, ValueError, KeyError, RuntimeError, wave.Error) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
