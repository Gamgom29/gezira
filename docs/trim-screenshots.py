"""Crops the raw renders to the island: trim-screenshots.py <raw folder> <output folder>"""
import sys
from pathlib import Path
from PIL import Image, ImageChops

raw, out = Path(sys.argv[1]), Path(sys.argv[2])
out.mkdir(parents=True, exist_ok=True)


def wallpaper(w, h, a=(201, 214, 223), b=(127, 155, 176)):
    g = Image.new("RGB", (1, h))
    for y in range(h):
        g.putpixel((0, y), tuple(int(a[i] + (b[i] - a[i]) * y / h) for i in range(3)))
    return g.resize((w, h))


def on_wallpaper(path, box=None):
    im = Image.open(path).convert("RGBA")
    im = im.crop(box) if box else im
    b = wallpaper(*im.size).convert("RGBA")
    b.alpha_composite(im)
    return b.convert("RGB")


def trim(im, margin=70):
    edge = im.crop((0, 0, 1, im.height)).resize(im.size)
    x0, _, x1, y1 = ImageChops.difference(im, edge).convert("L").point(lambda v: 255 if v > 14 else 0).getbbox()
    c = im.width // 2
    half = max(c - x0, x1 - c) + margin
    return im.crop((max(0, c - half), 0, min(im.width, c + half), min(im.height, y1 + margin)))


def save(im, name):
    im.thumbnail((1800, 1800))
    im.save(out / f"{name}.png", optimize=True)


for name, source in {
    "home": "home", "week": "home-week", "reading": "read-daily", "adhkar": "read-morning", "ramadan": "ramadan", "reminders": "reminders", "prayer": "prayer", "calendar": "calendar", "music": "music", "radio": "radio", "youtube": "youtube",
    "focus": "focus", "timer": "focus-timer", "files": "files", "clipboard": "clipboard", "camera": "camera",
    "game-snake": "game-snake", "game-2048": "game-tiles", "game-memory": "game-memory", "game-xo": "game-xo",
    "monitor": "monitor", "tools": "tools",
}.items():
    save(trim(Image.open(raw / f"snap/{source}.png").convert("RGB")), name)

for name, source in {"look-white": "home-white", "look-glass": "home-glass", "adhan-open": "horizon-open-call"}.items():
    save(trim(on_wallpaper(raw / f"live/{source}.png", (0, 0, 2940, 760))), name)


def rows(names, name, half):
    parts = [on_wallpaper(raw / f"{d}/{n}.png", (1470 - half, 0, 1470 + half, 110)) for d, n in names]
    sheet = Image.new("RGB", (2 * half, 118 * len(parts) - 8), "white")
    for i, p in enumerate(parts):
        sheet.paste(p, (0, 118 * i))
    sheet.save(out / f"{name}.png", optimize=True)


# The same page through the day.
parts = [Image.open(raw / f"snap/home-{n}.png").convert("RGB") for n in ["fajr", "morning", "asr", "night"]]
k = parts[0].width / 1470
parts = [p.crop((int(200 * k), 0, int(1270 * k), int(340 * k))) for p in parts]
sheet = Image.new("RGB", (parts[0].width, (parts[0].height + 16) * len(parts) - 16), "white")
for i, p in enumerate(parts):
    sheet.paste(p, (0, i * (p.height + 16)))
save(sheet, "day")
rows([("live", "horizon-noon"), ("live", "horizon-call"), ("live", "horizon-night")], "horizon", 400)
rows([("snap", n) for n in ["live-music", "live-radio", "live-timer", "live-headphones", "alert-prayer", "alert-task", "alert-companion"]], "closed", 700)
for p in sorted((raw / "snap").glob("settings-*.png")):
    save(Image.open(p).convert("RGB"), p.stem)
