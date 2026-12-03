"""Regenerate the Unity WebGL template's startup poster, overlays and hit map."""

import argparse
from io import BytesIO
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
from urllib.parse import parse_qsl, urlencode, urlsplit, urlunsplit
from uuid import uuid4

from PIL import Image
from playwright.sync_api import sync_playwright


TOOL_DIR = Path(__file__).resolve().parent
ROOM_SIZE = (1672, 941)
HIT_IDS = {"Window": 1, "Lamp": 2, "Bowls": 3, "Hearth": 4, "GoBoard": 5, "Clock": 6}
# Coordinates in ROOM_SIZE units. Crops correspond to [data-light] in the template.
LIGHTS = {
    "lamp": ((480, 365), (170, 140, 655, 700)),
    "hearth": ((1515, 227), (1362, 130, 1672, 359)),
    "window": ((180, 190), (30, 50, 480, 340)),
}
OUTPUTS = ("hit.png", "room.webp", *(f"{name}.webp" for name in LIGHTS))


def write_hit_map(art, output):
    layout = json.loads((TOOL_DIR / "layout.json").read_text(encoding="utf-8"))
    rects = json.loads((TOOL_DIR / "rects.json").read_text(encoding="utf-8"))
    hit_map = Image.new("L", ROOM_SIZE)
    for layer in sorted(layout, key=lambda layer: layer["order"]):
        asset = layer["asset"]
        x, y, width, height = rects[asset]
        with Image.open(art / f"{asset}.png") as sprite:
            alpha = sprite.convert("RGBA").getchannel("A")
        alpha = alpha.resize((width, height), Image.Resampling.BILINEAR)
        mask = alpha.point(lambda value: 255 if value >= 31 else 0)
        hit_map.paste(HIT_IDS.get(asset, 0), (x, y, x + width, y + height), mask)
    hit_map.resize((836, 470), Image.Resampling.NEAREST).save(output / "hit.png", optimize=True)


def write_light_overlay(frame, crop, output):
    room_width, room_height = ROOM_SIZE
    width, height = frame.size
    left, top, right, bottom = crop
    box = (round(left * width / room_width), round(top * height / room_height),
           round(right * width / room_width), round(bottom * height / room_height))
    overlay = frame.crop(box).convert("RGBA")
    patch_width, patch_height = overlay.size
    alpha = Image.new("L", overlay.size)
    alpha.putdata([
        min(255, int(255 * min(x + 1, y + 1, patch_height - y,
                              patch_width - x if right < room_width else 16) / 16))
        for y in range(patch_height) for x in range(patch_width)
    ])
    overlay.putalpha(alpha)
    overlay.save(output, quality=83, method=6)
    return (box[0] / width, box[1] / height, patch_width / width, patch_height / height)


def without_mix_preset(url):
    parts = urlsplit(url)
    query = [(key, value) for key, value in parse_qsl(parts.query, keep_blank_values=True)
             if key != "mix"]
    return urlunsplit(parts._replace(query=urlencode(query)))


def capture_room(url, output, timeout, channel):
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(channel=channel, args=["--enable-unsafe-swiftshader"])
        page = browser.new_page(viewport={"width": 1048, "height": 720})
        page.add_init_script("""
            window.entryExportLevels = {};
            window.addEventListener("muxue-engine-ready", () => {
                window.entryExportReady = true;
            }, {once: true});
            window.addEventListener("muxue-level", ({detail}) => {
                window.entryExportLevels[detail.id] = detail.level;
            });
        """)
        page.goto(without_mix_preset(url), wait_until="domcontentloaded", timeout=timeout)
        # Both elements can start hidden before the poster has decoded.
        page.wait_for_function("window.entryExportReady === true", timeout=timeout)
        page.locator("#entry-room[hidden]").wait_for(state="attached", timeout=timeout)
        page.locator("#loading[hidden]").wait_for(state="attached", timeout=timeout)
        canvas = page.locator("#unity-canvas")
        canvas.wait_for(state="visible", timeout=timeout)
        page.wait_for_timeout(1050)
        box = canvas.bounding_box()
        with Image.open(BytesIO(canvas.screenshot())) as screenshot:
            screenshot.convert("RGB").save(output / "room.webp", quality=81, method=6)
        for name, (point, crop) in LIGHTS.items():
            x = box["x"] + box["width"] * point[0] / ROOM_SIZE[0]
            y = box["y"] + box["height"] * point[1] / ROOM_SIZE[1]
            for level in (1, 2):
                page.mouse.click(x, y)
                page.wait_for_function("([id, level]) => window.entryExportLevels[id] === level",
                                       arg=[name, level], timeout=timeout)
                page.wait_for_timeout(250)
            page.wait_for_timeout(600)
            with Image.open(BytesIO(canvas.screenshot())) as screenshot:
                rect = write_light_overlay(screenshot, crop, output / f"{name}.webp")
            print(f"{name}: CSS left/top/width/height = " + ", ".join(f"{value:.3%}" for value in rect))
            page.mouse.click(x, y)
            page.wait_for_function("id => window.entryExportLevels[id] === 0", arg=name,
                                   timeout=timeout)
            page.wait_for_timeout(500)
        browser.close()


def ensure_meta(asset):
    meta = asset.with_name(asset.name + ".meta")
    folder = "folderAsset: yes\n" if asset.is_dir() else ""
    try:
        with meta.open("x", encoding="utf-8") as handle:
            handle.write(
                f"fileFormatVersion: 2\nguid: {uuid4().hex}\n{folder}"
                "DefaultImporter:\n"
                "  externalObjects: {}\n"
                "  userData: \n"
                "  assetBundleName: \n"
                "  assetBundleVariant: \n"
            )
    except FileExistsError:
        pass


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--url", required=True, help="URL of a running Unity WebGL build")
    parser.add_argument("--project-root", type=Path, default=TOOL_DIR.parents[1],
                        help="Unity project root (default: this repository)")
    parser.add_argument("--timeout", type=int, default=120, help="browser wait limit in seconds")
    parser.add_argument("--channel", choices=("chromium", "chrome", "msedge"),
                        help="browser channel (default: Playwright Chromium)")
    args = parser.parse_args()
    art = args.project_root / "Assets/Muxue/Art"
    entry = args.project_root / "Assets/WebGLTemplates/Muxue/Entry"
    if not art.is_dir() or not (entry.parent / "index.html").is_file():
        parser.error(f"Unity project assets or WebGL template are missing under {args.project_root}")
    if args.timeout <= 0:
        parser.error("--timeout must be positive")

    with TemporaryDirectory() as temp:
        staging = Path(temp)
        write_hit_map(art, staging)
        capture_room(args.url, staging, args.timeout * 1000, args.channel)
        entry.mkdir(exist_ok=True)
        ensure_meta(entry)
        for name in OUTPUTS:
            asset = entry / name
            shutil.copyfile(staging / name, asset)
            ensure_meta(asset)
    print(f"Exported {len(OUTPUTS)} entry assets to {entry}")


if __name__ == "__main__":
    main()
