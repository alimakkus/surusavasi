# İttifak bölgesi haritasının zemin ve süs görsellerini üretir (Assets/Resources/Art/map_*.png).
# Çalıştırma: python Tools/artgen/gen_map.py   (Pillow + numpy)
import os, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Art")
rng = np.random.default_rng(7)
random.seed(7)


def tile_noise(n, cells, seed):
    """Döşenebilir değer gürültüsü (0..1): rastgele ızgara, kenarları sarar, yumuşak büyütülür."""
    r = np.random.default_rng(seed).random((cells, cells))
    x = np.linspace(0, cells, n, endpoint=False)
    i0 = np.floor(x).astype(int); f = x - i0; f = f * f * (3 - 2 * f)
    i1 = (i0 + 1) % cells
    a = r[i0][:, i0]; b = r[i0][:, i1]; c = r[i1][:, i0]; d = r[i1][:, i1]
    fy = f[:, None]; fx = f[None, :]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(n, seed, octaves=((4, .5), (8, .25), (16, .15), (32, .1))):
    s = np.zeros((n, n))
    for k, (c, w) in enumerate(octaves):
        s += tile_noise(n, c, seed + k) * w
    return s / sum(w for _, w in octaves)


def lerp(a, b, t):
    return a + (b - a) * t


def grass(n=512):
    t = fbm(n, 11)
    t2 = fbm(n, 31, ((3, .6), (6, .4)))
    dark = np.array([62, 112, 48]); mid = np.array([92, 148, 62]); light = np.array([128, 176, 78])
    tt = np.clip((t - .22) / .62, 0, 1)[..., None]
    col = np.where(tt < .5, lerp(dark, mid, tt * 2), lerp(mid, light, (tt - .5) * 2))
    col = col * (0.9 + 0.18 * t2[..., None])
    img = Image.fromarray(np.clip(col, 0, 255).astype(np.uint8), "RGB").convert("RGBA")
    # çim tutamları: kısa açık/koyu çizgiler, döşenebilir olsun diye 3x3 kopya ile
    big = Image.new("RGBA", (n * 3, n * 3), (0, 0, 0, 0)); dr = ImageDraw.Draw(big)
    for _ in range(2600):
        x, y = random.random() * n, random.random() * n
        L = random.uniform(5, 11); a = random.uniform(-.5, .5) - math.pi / 2
        light_ = random.random() < .55
        c = (170, 210, 100, 120) if light_ else (40, 85, 34, 110)
        for ox in (0, n, 2 * n):
            for oy in (0, n, 2 * n):
                dr.line([(x + ox, y + oy), (x + ox + math.cos(a) * L * .4, y + oy + math.sin(a) * L)], fill=c, width=2)
    for _ in range(90):  # minik çiçekler
        x, y = random.random() * n, random.random() * n
        c = random.choice([(255, 240, 150, 230), (255, 255, 255, 220), (240, 160, 200, 220)])
        for ox in (0, n, 2 * n):
            for oy in (0, n, 2 * n):
                dr.ellipse([x + ox - 2, y + oy - 2, x + ox + 2, y + oy + 2], fill=c)
    img.alpha_composite(big.crop((n, n, 2 * n, 2 * n)))
    return img.resize((256, 256), Image.LANCZOS)


S = 4  # süsler için örnekleme çarpanı


def canvas(w, h):
    im = Image.new("RGBA", (w * S, h * S), (0, 0, 0, 0)); return im, ImageDraw.Draw(im)


def shade_blob(dr, cx, cy, rx, ry, base, light=(1.25, 1.25, 1.25), dark=(.65, .65, .65), steps=10):
    """Üstten ışıklı yuvarlak kütle: koyu alt, açık üst parlama."""
    for i in range(steps):
        t = i / (steps - 1)
        k = [lerp(dark[j], light[j], t ** 1.3) for j in range(3)]
        c = tuple(int(min(255, base[j] * k[j])) for j in range(3)) + (255,)
        s = 1 - t * .55
        ox = -rx * .18 * t; oy = -ry * .28 * t
        dr.ellipse([(cx + ox - rx * s) * S, (cy + oy - ry * s) * S, (cx + ox + rx * s) * S, (cy + oy + ry * s) * S], fill=c)


def finish(im, w, h):
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
    a = im.split()[3].point(lambda v: 255 if v > 160 else 0)
    outline = a.filter(ImageFilter.MaxFilter(5 if S >= 4 else 3))
    ol = Image.new("RGBA", im.size, (28, 34, 24, 255)); ol.putalpha(outline.point(lambda v: int(v * .85)))
    sh.alpha_composite(ol); sh.alpha_composite(im)
    return sh.resize((w, h), Image.LANCZOS)


def ground_shadow(dr, cx, cy, rx, ry):
    dr.ellipse([(cx - rx) * S, (cy - ry) * S, (cx + rx) * S, (cy + ry) * S], fill=(0, 0, 0, 70))


def rock(big=True):
    im, dr = canvas(128, 128)
    ground_shadow(dr, 64, 100, 46 if big else 40, 12)
    if big:
        shade_blob(dr, 60, 76, 40, 28, (140, 142, 150)); shade_blob(dr, 86, 86, 22, 15, (128, 130, 138))
        dr.line([(52 * S, 62 * S), (64 * S, 78 * S), (60 * S, 92 * S)], fill=(90, 92, 100, 255), width=2 * S)
        dr.ellipse([66 * S, 90 * S, 76 * S, 96 * S], fill=(110, 160, 70, 255))  # yosun
    else:
        for (x, y, r) in [(44, 88, 16), (70, 92, 13), (88, 84, 11), (60, 78, 12)]:
            shade_blob(dr, x, y, r, r * .75, (150, 148, 140))
    return finish(im, 128, 128)


def bush(berries=False):
    im, dr = canvas(128, 128)
    ground_shadow(dr, 64, 104, 44, 11)
    for (x, y, r) in [(44, 82, 24), (84, 82, 24), (64, 66, 28), (64, 88, 26)]:
        shade_blob(dr, x, y, r, r * .9, (70, 132, 52))
    if berries:
        for _ in range(9):
            x, y = 40 + random.random() * 48, 58 + random.random() * 34
            dr.ellipse([(x - 3.5) * S, (y - 3.5) * S, (x + 3.5) * S, (y + 3.5) * S], fill=(210, 50, 60, 255))
            dr.ellipse([(x - 1.5) * S, (y - 2.5) * S, (x) * S, (y - 1) * S], fill=(255, 190, 190, 255))
    return finish(im, 128, 128)


def flowers(col):
    im, dr = canvas(128, 128)
    for _ in range(14):
        x, y = 30 + random.random() * 68, 60 + random.random() * 44
        dr.line([(x * S, y * S), (x * S, (y + 10) * S)], fill=(60, 120, 50, 255), width=2 * S)
        for k in range(5):
            a = k / 5 * math.pi * 2
            px, py = x + math.cos(a) * 3.2, y + math.sin(a) * 3.2
            dr.ellipse([(px - 2.6) * S, (py - 2.6) * S, (px + 2.6) * S, (py + 2.6) * S], fill=col + (255,))
        dr.ellipse([(x - 1.8) * S, (y - 1.8) * S, (x + 1.8) * S, (y + 1.8) * S], fill=(255, 200, 60, 255))
    return im.resize((128, 128), Image.LANCZOS)


def tuft():
    im, dr = canvas(128, 128)
    for _ in range(26):
        x = 40 + random.random() * 48; a = random.uniform(-.7, .7) - math.pi / 2; L = random.uniform(14, 30)
        c = random.choice([(80, 140, 56), (104, 166, 66), (60, 112, 46)]) + (255,)
        dr.line([(x * S, 100 * S), ((x + math.cos(a) * L * .5) * S, (100 + math.sin(a) * L) * S)], fill=c, width=3 * S)
    return finish(im, 128, 128)


def stump():
    im, dr = canvas(128, 128)
    ground_shadow(dr, 64, 98, 30, 9)
    dr.rectangle([46 * S, 72 * S, 82 * S, 96 * S], fill=(120, 80, 48, 255))
    for x in range(48, 82, 6): dr.line([(x * S, 74 * S), (x * S, 95 * S)], fill=(96, 62, 36, 255), width=S)
    dr.ellipse([46 * S, 64 * S, 82 * S, 80 * S], fill=(200, 160, 110, 255))
    for r in (13, 9, 5): dr.ellipse([(64 - r) * S, (72 - r * .45) * S, (64 + r) * S, (72 + r * .45) * S], outline=(160, 118, 76, 255), width=S)
    return finish(im, 128, 128)


def deco_sheet():
    cells = [rock(True), rock(False), bush(False), bush(True), flowers((255, 240, 120)), flowers((250, 250, 255)), tuft(), stump()]
    sheet = Image.new("RGBA", (128 * 8, 128), (0, 0, 0, 0))
    for i, c in enumerate(cells): sheet.alpha_composite(c, (i * 128, 0))
    return sheet


def tree_round(leaf, trunk=(110, 72, 44), h=192):
    im, dr = canvas(128, h)
    fy = h - 26
    ground_shadow(dr, 64, fy, 40, 10)
    dr.polygon([(58 * S, fy * S), (70 * S, fy * S), (68 * S, (fy - 52) * S), (60 * S, (fy - 52) * S)], fill=trunk + (255,))
    dr.line([(66 * S, fy * S), (67 * S, (fy - 50) * S)], fill=tuple(int(c * .7) for c in trunk) + (255,), width=2 * S)
    cy = fy - 92
    for (x, y, r) in [(40, cy + 22, 30), (88, cy + 22, 30), (64, cy + 34, 32), (50, cy - 6, 30), (80, cy - 6, 30), (64, cy - 26, 28)]:
        shade_blob(dr, x, y, r, r * .92, leaf, steps=12)
    for _ in range(10):  # yaprak parıltıları
        x, y = 36 + random.random() * 56, cy - 30 + random.random() * 50
        c = tuple(min(255, int(v * 1.45)) for v in leaf) + (200,)
        dr.ellipse([(x - 3) * S, (y - 2) * S, (x + 3) * S, (y + 2) * S], fill=c)
    return finish(im, 128, h)


def tree_pine(col, h=192, snow=False):
    im, dr = canvas(128, h)
    fy = h - 26
    ground_shadow(dr, 64, fy, 34, 9)
    dr.rectangle([59 * S, (fy - 30) * S, 69 * S, fy * S], fill=(96, 62, 38, 255))
    layers = 4
    for i in range(layers):
        t = i / (layers - 1)
        top = fy - 150 + i * 26; bot = top + 62; half = 22 + i * 9
        light = tuple(min(255, int(c * 1.25)) for c in col) + (255,)
        dark = tuple(int(c * .72) for c in col) + (255,)
        dr.polygon([(64 * S, top * S), ((64 - half) * S, bot * S), (64 * S, (bot - 6) * S)], fill=light)
        dr.polygon([(64 * S, top * S), ((64 + half) * S, bot * S), (64 * S, (bot - 6) * S)], fill=dark)
        if snow:
            dr.polygon([(64 * S, top * S), ((64 - half * .45) * S, (top + 26) * S), (64 * S, (top + 20) * S), ((64 + half * .45) * S, (top + 26) * S)], fill=(240, 248, 255, 255))
    return finish(im, 128, h)


def trees_sheet():
    cells = [tree_round((76, 150, 58)), tree_round((96, 160, 62)), tree_pine((52, 116, 70)), tree_pine((44, 100, 66)),
             tree_round((214, 132, 52), trunk=(100, 66, 40)), tree_round((120, 170, 70))]
    sheet = Image.new("RGBA", (128 * len(cells), 192), (0, 0, 0, 0))
    for i, c in enumerate(cells): sheet.alpha_composite(c, (i * 128, 0))
    return sheet


def plaza(n=512):
    im = Image.new("RGBA", (n * 2, n * 2), (0, 0, 0, 0)); dr = ImageDraw.Draw(im)
    c = n; R = n * .94
    dr.ellipse([c - R, c - R, c + R, c + R], fill=(150, 140, 120, 255))
    # taşlar: halkalar halinde
    ring = 0; r = 40
    while r < R - 20:
        k = max(6, int(2 * math.pi * r / 70))
        for i in range(k):
            a = (i + (ring % 2) * .5) / k * 2 * math.pi
            x, y = c + math.cos(a) * r, c + math.sin(a) * r
            s = 26 + random.random() * 8
            g = random.randint(150, 190)
            dr.rounded_rectangle([x - s, y - s * .8, x + s, y + s * .8], radius=12, fill=(g, g - 8, g - 22, 255), outline=(110, 100, 86, 255), width=4)
        r += 62; ring += 1
    dr.ellipse([c - R, c - R, c + R, c + R], outline=(120, 108, 90, 255), width=18)
    im = im.resize((n, n), Image.LANCZOS)
    # kenarı yumuşat
    a = Image.new("L", (n, n), 0); ImageDraw.Draw(a).ellipse([n * .05, n * .05, n * .95, n * .95], fill=255)
    a = a.filter(ImageFilter.GaussianBlur(n * .02))
    im.putalpha(Image.fromarray(np.minimum(np.array(im.split()[3]), np.array(a))))
    return im


def soft(n, col, edge=.5, grain=0):
    y, x = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1
    d = np.sqrt(x * x + y * y)
    a = np.clip((1 - d) / edge, 0, 1) ** 1.5
    if grain:
        g = np.random.default_rng(3).random((n, n))
        a = a * (1 - grain + grain * g)
        rgb = np.stack([np.full((n, n), col[i]) * (0.85 + .3 * g) for i in range(3)], -1)
    else:
        rgb = np.stack([np.full((n, n), col[i]) for i in range(3)], -1)
    return Image.fromarray(np.dstack([np.clip(rgb, 0, 255), a * 255]).astype(np.uint8), "RGBA")


def ring(n=256):
    y, x = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1
    d = np.sqrt(x * x + y * y)
    a = np.exp(-((d - .78) / .09) ** 2) + .25 * np.clip(1 - d, 0, 1)
    a = np.clip(a, 0, 1)
    return Image.fromarray(np.dstack([np.full((n, n), 255)] * 3 + [a * 255]).astype(np.uint8), "RGBA")


def vignette(n=256):
    y, x = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1
    d = np.sqrt(x * x * .8 + y * y)
    a = np.clip((d - .55) / .7, 0, 1) ** 1.6 * .55
    return Image.fromarray(np.dstack([np.full((n, n), 10)] * 3 + [a * 255]).astype(np.uint8), "RGBA")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    grass().save(os.path.join(OUT, "map_grass.png"))
    deco_sheet().save(os.path.join(OUT, "map_deco.png"))
    trees_sheet().save(os.path.join(OUT, "map_trees.png"))
    plaza().save(os.path.join(OUT, "map_plaza.png"))
    soft(128, (150, 112, 70), edge=.75, grain=.35).save(os.path.join(OUT, "map_dirt.png"))
    soft(128, (0, 0, 0), edge=.9).save(os.path.join(OUT, "map_shadow.png"))
    ring().save(os.path.join(OUT, "map_ring.png"))
    vignette().save(os.path.join(OUT, "map_vignette.png"))
    print("ok")
