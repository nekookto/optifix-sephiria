"""Workshop images. Run: python workshop/images.py  (needs Pillow)

- package/thumbnail.png   512x512 pixel-art preview (Workshop list + in-game mod panel)
- workshop/gallery/power.png     1280x720 GPU power chart from the power test
- workshop/gallery/features.png  1280x720 feature overview
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parent
package = root.parent / "package"
gallery = root / "gallery"
FONTS = Path("C:/Windows/Fonts")

# ---- shared colours ---------------------------------------------------------------------
BG = (20, 24, 40)
BG2 = (28, 34, 56)
INK = (239, 239, 239)
INK2 = (156, 156, 156)
BLUE = (0x33, 0x8C, 0xED)     # dataviz slot 1 (dark), validated on #191919
GREEN = (61, 220, 132)
YELLOW = (255, 210, 63)
WHITE = (232, 240, 255)
ICE = (140, 210, 255)


def font(name, size):
    return ImageFont.truetype(str(FONTS / name), size)


# ---- 5x7 pixel font for the thumbnail ---------------------------------------------------
GLYPHS = {
    "P": ["1111.", "1...1", "1...1", "1111.", "1....", "1....", "1...."],
    "O": [".111.", "1...1", "1...1", "1...1", "1...1", "1...1", ".111."],
    "W": ["1...1", "1...1", "1...1", "1.1.1", "1.1.1", "11.11", "1...1"],
    "E": ["11111", "1....", "1....", "1111.", "1....", "1....", "11111"],
    "R": ["1111.", "1...1", "1...1", "1111.", "1.1..", "1..1.", "1...1"],
    "S": [".1111", "1....", "1....", ".111.", "....1", "....1", "1111."],
    "A": [".111.", "1...1", "1...1", "11111", "1...1", "1...1", "1...1"],
    "V": ["1...1", "1...1", "1...1", "1...1", "1...1", ".1.1.", "..1.."],
    "T": ["11111", "..1..", "..1..", "..1..", "..1..", "..1..", "..1.."],
    "I": ["11111", "..1..", "..1..", "..1..", "..1..", "..1..", "11111"],
    "F": ["11111", "1....", "1....", "1111.", "1....", "1....", "1...."],
    "X": ["1...1", "1...1", ".1.1.", "..1..", ".1.1.", "1...1", "1...1"],
}


def pixel_text(img, text, x, y, colour, scale=1, shadow=None):
    px = img.load()
    for i, ch in enumerate(text):
        for row, bits in enumerate(GLYPHS[ch]):
            for col, bit in enumerate(bits):
                if bit != "1":
                    continue
                for dy in range(scale):
                    for dx in range(scale):
                        gx, gy = x + (i * 6 + col) * scale + dx, y + row * scale + dy
                        if shadow:
                            px[gx + 1, gy + 1] = shadow
                        px[gx, gy] = colour
    return len(text) * 6 * scale - scale


def thumbnail():
    n = 64
    img = Image.new("RGB", (n, n), BG)
    d = ImageDraw.Draw(img)
    # dithered vertical gradient
    for y in range(n):
        for x in range(n):
            if y > 40 or (y > 30 and (x + y) % 2 == 0):
                img.putpixel((x, y), BG2)
    # battery: outline, terminal, two of four cells lit
    bx0, by0, bx1, by1 = 9, 6, 51, 29
    d.rectangle((bx0, by0, bx1, by1), fill=WHITE)
    d.rectangle((bx0 + 2, by0 + 2, bx1 - 2, by1 - 2), fill=BG)
    d.rectangle((bx1 + 1, 13, bx1 + 4, 22), fill=WHITE)
    cell_w = (bx1 - bx0 - 7) // 4
    for i in range(4):
        cx = bx0 + 4 + i * (cell_w + 1)
        colour = GREEN if i < 2 else (48, 58, 90)
        d.rectangle((cx, by0 + 4, cx + cell_w - 1, by1 - 4), fill=colour)
    # lightning bolt over the cells, with a dark outline so it reads at small sizes
    bolt = [(33, 8), (24, 19), (29, 19), (26, 28), (36, 15), (31, 15), (34, 8)]
    d.polygon([(x + 1, y + 1) for x, y in bolt], fill=(10, 12, 20))
    d.polygon(bolt, fill=YELLOW, outline=(10, 12, 20))
    # snowflake: heat reduction
    sx, sy = 54, 4
    for dx, dy in [(0, 0), (-2, 0), (2, 0), (0, -2), (0, 2), (-1, -1), (1, 1), (-1, 1), (1, -1)]:
        img.putpixel((sx + dx, sy + dy), ICE)
    # title, two lines, 2x pixel font
    shadow = (8, 10, 18)
    w = pixel_text(Image.new("RGB", (200, 20)), "OPTI", 0, 0, INK, 2)
    pixel_text(img, "OPTI", (n - w) // 2, 34, WHITE, 2, shadow)
    w = pixel_text(Image.new("RGB", (200, 20)), "FIX", 0, 0, INK, 2)
    pixel_text(img, "FIX", (n - w) // 2, 49, GREEN, 2, shadow)
    out = img.resize((512, 512), Image.NEAREST)
    out.save(package / "thumbnail.png", optimize=True)


# ---- power chart ------------------------------------------------------------------------
def rounded_bar(d, x0, y0, x1, y1, colour, r=4):
    """Square at the baseline (x0), rounded at the data end (x1)."""
    d.rectangle((x0, y0, x1 - r, y1), fill=colour)
    d.rounded_rectangle((x0, y0, x1, y1), radius=r, fill=colour)


def power_chart():
    W, H = 1280, 720
    surface = (25, 25, 25)
    img = Image.new("RGB", (W, H), surface)
    d = ImageDraw.Draw(img)
    title, sub, lab, val, tick = (font("segoeuib.ttf", 46), font("segoeui.ttf", 26),
                                  font("segoeui.ttf", 30), font("segoeuib.ttf", 32), font("segoeui.ttf", 22))
    d.text((80, 60), "GPU power at 100 FPS", font=title, fill=INK)
    d.text((80, 122), "Lower is better. RTX 3060 Laptop GPU, 3440×1440.", font=sub, fill=INK2)

    rows = [("Game as shipped", 44), ("OptiFix, 50% render", 30), ("OptiFix, 25% render", 29)]
    left, right, top = 470, 1160, 230
    bar_h, gap = 64, 56
    scale = (right - left) / 50
    bottom = top + len(rows) * bar_h + (len(rows) - 1) * gap
    for w in range(0, 51, 10):
        x = left + w * scale
        d.line((x, top - 20, x, bottom + 16), fill=(52, 52, 52), width=1)
        t = f"{w} W"
        tw = d.textlength(t, font=tick)
        d.text((x - tw / 2, bottom + 26), t, font=tick, fill=INK2)
    for i, (name, watts) in enumerate(rows):
        y = top + i * (bar_h + gap)
        tw = d.textlength(name, font=lab)
        d.text((left - 24 - tw, y + bar_h / 2), name, font=lab, fill=INK, anchor="lm")
        x1 = left + watts * scale
        rounded_bar(d, left, y, x1, y + bar_h, BLUE)
        d.text((x1 + 14, y + bar_h / 2), f"{watts} W", font=val, fill=INK, anchor="lm")
    d.line((left, top - 20, left, bottom + 16), fill=INK2, width=2)
    d.text((80, H - 70), "Results depend on hardware. GPU power read from the NVIDIA driver.",
           font=tick, fill=INK2)
    img.save(gallery / "power.png", optimize=True)


# ---- features ---------------------------------------------------------------------------
FEATURES = [
    ("Render resolution", "50% by default, 25% for lowest power.\nSharp pixel upscaling, UI stays crisp."),
    ("Screen effects", "Glitch and distortion passes only\nrun while they are on screen."),
    ("HDR rendering off", "Lower internal colour precision.\nMonitor HDR is not affected."),
    ("Worker threads", "4 instead of one per CPU thread,\nso idle cores can sleep."),
    ("Solo network skip", "No network updates sent to yourself\nwhen you play alone."),
    ("Background FPS", "15 FPS while the window is in the\nbackground. Optional frame cap."),
]


def features():
    W, H = 1280, 720
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    title, head, body, small = (font("segoeuib.ttf", 46), font("segoeuib.ttf", 30),
                                font("segoeui.ttf", 21), font("segoeui.ttf", 22))
    d.text((W / 2, 70), "Less heat, less noise, less power", font=title, fill=INK, anchor="mm")
    d.text((W / 2, 122), "Same frame rate. Every setting is in Options › OptiFix.", font=small, fill=INK2, anchor="mm")
    cols, cw, ch, gx, gy = 3, 384, 210, 20, 28
    x0 = (W - cols * cw - (cols - 1) * gx) // 2
    y0 = 180
    accents = [BLUE, ICE, YELLOW, GREEN, BLUE, ICE]
    for i, (name, text) in enumerate(FEATURES):
        x = x0 + (i % cols) * (cw + gx)
        y = y0 + (i // cols) * (ch + gy)
        d.rounded_rectangle((x, y, x + cw, y + ch), radius=14, fill=BG2)
        d.rectangle((x + 28, y + 34, x + 40, y + 46), fill=accents[i])
        d.text((x + 56, y + 40), name, font=head, fill=INK, anchor="lm")
        d.multiline_text((x + 28, y + 82), text, font=body, fill=INK2, spacing=10)
    d.text((W / 2, H - 46), "Only you need it: friends can join without installing. No game files are changed.",
           font=small, fill=INK2, anchor="mm")
    img.save(gallery / "features.png", optimize=True)


if __name__ == "__main__":
    gallery.mkdir(exist_ok=True)
    thumbnail()
    power_chart()
    features()
    for p in [package / "thumbnail.png", gallery / "power.png", gallery / "features.png"]:
        print(p, p.stat().st_size // 1024, "KB")
