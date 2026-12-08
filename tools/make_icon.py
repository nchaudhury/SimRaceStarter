"""Generate src/app.ico: dark tile + forward-slanted red chevron (matches the dashboard accent).
Each size is drawn separately at 8x and downsampled, so 16/24 px stay crisp. Run: python tools/make_icon.py"""
from pathlib import Path
from PIL import Image, ImageDraw

RED, RED_DIM, TILE, EDGE = (225, 6, 0, 255), (225, 6, 0, 110), (18, 19, 23, 255), (46, 51, 59, 255)
SIZES = [16, 24, 32, 48, 64, 256]
OUT = Path(__file__).resolve().parent.parent / "src" / "app.ico"


def chevron(x0, w, thick, top, bot):
    """Right-pointing chevron in a 32-unit box: left edge x0, depth w, stroke thickness thick."""
    mid = (top + bot) / 2
    return [(x0, top), (x0 + thick, top), (x0 + thick + w, mid), (x0 + thick, bot), (x0, bot), (x0 + w, mid)]


def frame(size):
    ss = 8
    s = size * ss
    k = s / 32
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    pad = 0 if size <= 24 else 1  # small sizes use the full canvas
    d.rounded_rectangle([pad * k, pad * k, s - 1 - pad * k, s - 1 - pad * k], radius=7 * k, fill=TILE,
                        outline=EDGE if size >= 48 else None, width=max(1, int(k * 0.6)))
    sc = lambda pts: [(x * k, y * k) for x, y in pts]
    if size >= 48:  # double chevron like the wordmark
        d.polygon(sc(chevron(14.5, 8.0, 4.6, 7, 25)), fill=RED_DIM)
        d.polygon(sc(chevron(4.5, 8.0, 7.5, 7, 25)), fill=RED)
    else:  # one fat chevron reads better at 16-32 px
        d.polygon(sc(chevron(7.5, 9.5, 8.5, 4.5, 27.5)), fill=RED)
    return img.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    frames = [frame(n) for n in SIZES]
    OUT.parent.mkdir(parents=True, exist_ok=True)
    frames[-1].save(OUT, format="ICO", sizes=[(n, n) for n in SIZES], append_images=frames[:-1])
    got = sorted(Image.open(OUT).info["sizes"])
    assert got == [(n, n) for n in SIZES], got
    print(OUT, OUT.stat().st_size, "bytes", got)
