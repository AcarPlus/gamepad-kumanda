"""Navi logosunu (pusula, aurora kadran) PNG ve ICO olarak üretir.

Kullanım: python tools/logo-uret.py
Çıktı: src/GamepadKumanda/Assets/app.ico, src/GamepadKumanda/Assets/logo.png, genel/site/logo.png
Tasarım 256'lık tuvalde tanımlı; büyük çizip küçültülür (yumuşak kenar).
"""
from pathlib import Path
from PIL import Image, ImageDraw

KOK = Path(__file__).resolve().parent.parent
TILE = (14, 20, 48, 255)          # gece #0E1430
AURORA = [(0x5E, 0xF2, 0xB0), (0x3F, 0xD8, 0xE0), (0x8F, 0x7B, 0xFF), (0xFF, 0x9F, 0xCB)]
WHITE = (255, 255, 255, 255)


def lerp(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def aurora_at(t):
    t = min(max(t, 0.0), 1.0) * (len(AURORA) - 1)
    i = min(int(t), len(AURORA) - 2)
    return lerp(AURORA[i], AURORA[i + 1], t - i)


def rounded_poly(draw, pts, width, fill):
    """Köşeleri yuvarlatılmış dolu üçgen (SVG'deki stroke-linejoin=round karşılığı)."""
    draw.polygon(pts, fill=fill)
    draw.line(pts + [pts[0]], fill=fill, width=width, joint="curve")
    r = width / 2
    for x, y in pts:
        draw.ellipse([x - r, y - r, x + r, y + r], fill=fill)


def render(size=1024, tile=True):
    k = size / 256
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    if tile:
        d.rounded_rectangle([0, 0, size - 1, size - 1], radius=64 * k, fill=TILE)

    # aurora kadran: çapraz geçiş, daireyle maskelenir
    c, r = 128 * k, 90 * k
    grad = Image.new("RGBA", (size, size))
    gp = grad.load()
    for y in range(size):
        for x in range(size):
            gp[x, y] = aurora_at((x + y - 2 * (c - r)) / (4 * r)) + (255,)
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).ellipse([c - r, c - r, c + r, c + r], fill=255)
    img.paste(grad, (0, 0), mask)

    d = ImageDraw.Draw(img)
    sw = round(14 * k)
    north = [(128 * k, 60 * k), (152 * k, 128 * k), (104 * k, 128 * k)]
    south = [(128 * k, 196 * k), (152 * k, 128 * k), (104 * k, 128 * k)]
    rounded_poly(d, south, sw, TILE)
    rounded_poly(d, north, sw, WHITE)
    hr = 9 * k
    d.ellipse([c - hr, c - hr, c + hr, c + hr], fill=WHITE)
    return img


def main():
    big = render(1024)
    assets = KOK / "src" / "GamepadKumanda" / "Assets"
    sizes = [256, 128, 64, 48, 32, 24, 16]
    frames = [big.resize((s, s), Image.LANCZOS) for s in sizes]
    frames[0].save(assets / "app.ico", sizes=[(s, s) for s in sizes], append_images=frames[1:])
    big.resize((128, 128), Image.LANCZOS).save(assets / "logo.png")
    big.resize((256, 256), Image.LANCZOS).save(KOK / "genel" / "site" / "logo.png")
    print("tamam:", assets / "app.ico", assets / "logo.png", KOK / "genel" / "site" / "logo.png")


if __name__ == "__main__":
    main()
