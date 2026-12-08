# Uygulama ikonu ve mağaza görselleri.
#  Assets/Art/Icon: icon_full.png (1024), icon_fg.png + icon_bg.png (Android uyarlanabilir, 432), icon_round.png (1024)
#  Tools/release/store: icon_512.png (Play ikon), feature_1024x500.png (tanıtım görseli)
# Çalıştırma: python Tools/artgen/gen_icon.py
import os, sys, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gen_chars as gc
from gen_chars import Cv, head, hx, k, mix

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
ICON = os.path.join(ROOT, "Assets", "Art", "Icon")
STORE = os.path.join(ROOT, "Tools", "release", "store")
ART = os.path.join(ROOT, "Assets", "Resources", "Art")


def background(n):
    """Koyu kenarlı, ortası alev turuncusu ışıklı arka plan + ışınlar."""
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n
    d = np.sqrt((x - .5) ** 2 + (y - .46) ** 2) / .72
    c0, c1, c2 = np.array([255, 150, 60.]), np.array([170, 40, 45.]), np.array([36, 14, 40.])
    t = np.clip(d, 0, 1)[..., None]
    col = np.where(t < .45, c0 + (c1 - c0) * (t / .45), c1 + (c2 - c1) * ((t - .45) / .55))
    ang = np.arctan2(y - .46, x - .5)
    rays = (np.sin(ang * 14) > .55).astype(np.float32)[..., None] * np.clip(1 - d, 0, 1)[..., None] * .18
    col = col * (1 + rays)
    img = Image.fromarray(np.clip(col, 0, 255).astype(np.uint8), "RGB").convert("RGBA")
    return img


def zombie_group(cell):
    """Öndeki iri zombi başı + arkada iki sürü başı. cell: tuval boyu (mantıksal piksel)."""
    s = cell / 432.0
    cv = Cv(cell)
    skin, eye = hx("#8fca6e"), (255, 232, 80)
    back = k(skin, .62)
    for side in (-1, 1):  # arkadaki sürü
        A = dict(hx=216 * s + side * 112 * s, hy=168 * s, R=58 * s, u=s, f=0)
        head(cv, A, back, (255, 120, 60), hair=(40, 30, 34), mouth="teeth", wide=1.0, ears=False)
    # öndeki zombinin omuzları ve yırtık gömleği
    shirt = (70, 96, 150)
    cv.part([("e", (92 * s, 318 * s, 340 * s, 470 * s))], shirt, sh=.4)
    cv.part([("p", [(170 * s, 322 * s), (262 * s, 322 * s), (216 * s, 372 * s)])], k(skin, .9), sh=.2, edge=.6)
    A = dict(hx=216 * s, hy=236 * s, R=98 * s, u=s, f=0)
    head(cv, A, skin, eye, hair=(46, 34, 30), mouth="teeth", wound=True, wide=1.04, sock=.3)
    return cv.finish(ow=4.5)


def make_icons():
    os.makedirs(ICON, exist_ok=True); os.makedirs(STORE, exist_ok=True)
    # Uyarlanabilir: 432, içerik ortadaki güvenli alanda (~%66)
    fg = Image.new("RGBA", (432, 432))
    z = zombie_group(432).resize((300, 300), Image.LANCZOS)
    fg.alpha_composite(z, (66, 70))
    fg.save(os.path.join(ICON, "icon_fg.png"))
    background(432).save(os.path.join(ICON, "icon_bg.png"))
    # Tam ikon (eski tip ve mağaza): içerik daha büyük
    full = background(1024)
    zf = zombie_group(1024).resize((900, 900), Image.LANCZOS)
    full.alpha_composite(zf, (62, 92))
    full.save(os.path.join(ICON, "icon_full.png"))
    m = Image.new("L", (1024, 1024)); ImageDraw.Draw(m).ellipse([0, 0, 1023, 1023], fill=255)
    rnd = Image.new("RGBA", (1024, 1024)); rnd.paste(full, (0, 0), m)
    rnd.save(os.path.join(ICON, "icon_round.png"))
    full.convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(STORE, "icon_512.png"))
    return full


def crop_cell(sheet, cols, cell, i):
    return sheet.crop(((i % cols) * cell, (i // cols) * cell, (i % cols + 1) * cell, (i // cols + 1) * cell))


def font(size):
    for f in ("ariblk.ttf", "seguibl.ttf", "impact.ttf", "arialbd.ttf"):
        p = os.path.join("C:\\Windows\\Fonts", f)
        if os.path.exists(p): return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def make_feature():
    W, H = 1024, 500
    img = Image.new("RGBA", (W, H))
    # gökyüzü + ufuk ışığı
    y = np.linspace(0, 1, H)[:, None, None]
    sky = np.array([40, 16, 44.]) + (np.array([235, 110, 50.]) - np.array([40, 16, 44.])) * np.clip(y * 1.6 - .2, 0, 1)
    img = Image.fromarray(np.repeat(np.clip(sky, 0, 255).astype(np.uint8), W, axis=1), "RGB").convert("RGBA")
    d = ImageDraw.Draw(img)
    d.rectangle([0, 360, W, H], fill=(52, 40, 36, 255))
    d.polygon([(380, 500), (560, 330), (660, 330), (1024, 500)], fill=(96, 84, 74, 255))
    for i in range(14):  # yol taşları
        yy = 340 + i * 12; d.line([(560 - i * 13, yy), (660 + i * 26, yy)], fill=(80, 70, 62, 255), width=2)
    ga = Image.new("RGBA", (W, H)); ImageDraw.Draw(ga).ellipse([560, 180, 1080, 520], fill=(255, 140, 60, 90))
    img.alpha_composite(ga.filter(ImageFilter.GaussianBlur(40)))
    sh = Image.new("RGBA", (W, H)); sd = ImageDraw.Draw(sh)
    layers = []
    en = Image.open(os.path.join(ART, "enemies_m00.png")).convert("RGBA")
    bosses = Image.open(os.path.join(ART, "bosses.png")).convert("RGBA")
    units = Image.open(os.path.join(ART, "units.png")).convert("RGBA")
    # patron (arka sağ), dev ve canavar, yürüyen sürü
    layers.append((crop_cell(bosses, 5, 400, 5 * 2), 900, 360, .95))
    layers.append((crop_cell(en, 8, 256, 7 * 2), 760, 372, 1.05))
    layers.append((crop_cell(en, 8, 256, 5 * 2), 650, 400, 1.0))
    for j, (ti, x, yb, s) in enumerate([(0, 560, 420, .95), (3, 620, 446, 1.0), (1, 700, 452, .95), (6, 840, 430, .9), (2, 920, 470, 1.0), (0, 980, 455, .9), (4, 500, 470, 1.0), (0, 760, 490, 1.05)]):
        layers.append((crop_cell(en, 8, 256, ti * 2 + (j & 1)), x, yb, s))
    layers.sort(key=lambda t: t[2])
    for (im, x, yb, s) in layers:
        cw = int(im.width * s); im2 = im.resize((cw, cw), Image.LANCZOS)
        foot = int(im.height * (200 / 256 if im.width == 256 else 340 / 400) * s)
        sd.ellipse([x - 40 * s, yb - 8 * s, x + 40 * s, yb + 8 * s], fill=(0, 0, 0, 110))
        img.alpha_composite(sh); sh = Image.new("RGBA", (W, H)); sd = ImageDraw.Draw(sh)
        img.alpha_composite(im2, (int(x - cw / 2), int(yb - foot)))
    # kahraman ve askerler (sol alt)
    hero = crop_cell(units, 10, 192, 0).resize((300, 300), Image.LANCZOS)
    for j, (x, yb) in enumerate([(70, 470), (150, 486), (230, 478), (120, 440), (205, 446)]):
        so = crop_cell(units, 10, 192, 6 + (j & 3)).resize((170, 170), Image.LANCZOS)
        img.alpha_composite(so, (int(x - 85), int(yb - 170 * 128 / 192)))
    img.alpha_composite(hero, (110, int(486 - 300 * 158 / 192)))
    # başlık
    t = Image.new("RGBA", (W, H)); td = ImageDraw.Draw(t)
    f1, f2 = font(96), font(34)
    title = "SÜRÜ SAVAŞI"
    td.text((40, 40), title, font=f1, fill=(255, 214, 80, 255), stroke_width=9, stroke_fill=(40, 12, 16, 255))
    td.text((46, 160), "Orduyu büyüt, sürüyü durdur!", font=f2, fill=(255, 255, 255, 255), stroke_width=4, stroke_fill=(40, 12, 16, 255))
    glow = t.filter(ImageFilter.GaussianBlur(10))
    img.alpha_composite(glow); img.alpha_composite(t)
    img.convert("RGB").save(os.path.join(STORE, "feature_1024x500.png"))


if __name__ == "__main__":
    full = make_icons()
    make_feature()
    prev = sys.argv[1] if len(sys.argv) > 1 else None
    if prev:
        bg = Image.new("RGB", (1600, 560), (40, 40, 44))
        bg.paste(full.resize((300, 300)).convert("RGB"), (10, 10))
        r = Image.open(os.path.join(ICON, "icon_round.png")).resize((200, 200))
        bg.paste(r.convert("RGB"), (320, 10), r)
        fgi = Image.open(os.path.join(ICON, "icon_fg.png")); bgi = Image.open(os.path.join(ICON, "icon_bg.png")).convert("RGBA"); bgi.alpha_composite(fgi)
        m = Image.new("L", (432, 432)); ImageDraw.Draw(m).ellipse([36, 36, 396, 396], fill=255)
        ad = Image.new("RGBA", (432, 432), (40, 40, 44, 255)); ad.paste(bgi, (0, 0), m)
        bg.paste(ad.resize((200, 200)).convert("RGB"), (540, 10))
        sm = full.resize((96, 96)); bg.paste(sm.convert("RGB"), (760, 10))
        bg.paste(Image.open(os.path.join(STORE, "feature_1024x500.png")).resize((1024, 500)).crop((0, 0, 1024, 240)).resize((780, 183)), (800, 120))
        f = Image.open(os.path.join(STORE, "feature_1024x500.png"))
        bg.paste(f.resize((560, 273)), (10, 280))
        bg.save(prev, quality=88)
