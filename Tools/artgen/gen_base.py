# Üs ekranı küçük görselleri: boş arsa / inşaat iskelesi (base_misc 0-1 hücreleri) ve "yükseltilebilir" rozeti (UI/ic_up.png).
# Çalıştırma: python Tools/artgen/gen_base.py
import os, math, random
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources")
S = 4
random.seed(3)


def c(v, k=1.0, a=255): return tuple(int(max(0, min(255, x * k))) for x in v) + (a,)


def plot(scaffold=False):
    im = Image.new("RGBA", (320 * S, 320 * S), (0, 0, 0, 0)); dr = ImageDraw.Draw(im)
    cx, cy, hw, hh = 160 * S, 228 * S, 86 * S, 43 * S   # elmas arsa
    # gölge
    sh = Image.new("L", im.size, 0); ImageDraw.Draw(sh).ellipse([cx - hw - 14 * S, cy - hh, cx + hw + 14 * S, cy + hh + 18 * S], fill=90)
    sh = sh.filter(ImageFilter.GaussianBlur(8 * S)); shl = Image.new("RGBA", im.size, (0, 0, 0, 255)); shl.putalpha(sh); im.alpha_composite(shl)
    dirt = (150, 112, 72)
    dr.polygon([(cx, cy + hh + 10 * S), (cx + hw, cy + 10 * S), (cx + hw, cy), (cx, cy + hh)], fill=c(dirt, .62))
    dr.polygon([(cx, cy + hh + 10 * S), (cx - hw, cy + 10 * S), (cx - hw, cy), (cx, cy + hh)], fill=c(dirt, .78))
    dr.polygon([(cx, cy - hh), (cx + hw, cy), (cx, cy + hh), (cx - hw, cy)], fill=c(dirt))
    for _ in range(140):  # taneler, çakıl
        u, v = random.uniform(-1, 1), random.uniform(-1, 1)
        if abs(u) + abs(v) > .95: continue
        x, y = cx + u * hw * .5 + v * hw * .5, cy - u * hh * .5 + v * hh * .5
        r = random.uniform(1.5, 4) * S; k = random.uniform(.75, 1.25)
        dr.ellipse([x - r, y - r * .6, x + r, y + r * .6], fill=c(dirt, k))
    # kazıklar ve ip
    corners = [(cx, cy - hh + 6 * S), (cx + hw - 8 * S, cy), (cx, cy + hh - 6 * S), (cx - hw + 8 * S, cy)]
    tops = [(x, y - 26 * S) for x, y in corners]
    for i in range(4):
        a, b = tops[i], tops[(i + 1) % 4]
        mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2 + 7 * S)
        dr.line([a, mid, b], fill=(236, 220, 180, 255), width=2 * S)
    for (x, y), (tx, ty) in sorted(zip(corners, tops), key=lambda p: p[0][1]):
        dr.rectangle([x - 3 * S, ty, x + 3 * S, y], fill=(122, 82, 46, 255))
        dr.rectangle([x - 3 * S, ty, x - 1 * S, y], fill=(160, 112, 66, 255))
        dr.polygon([(x - 3 * S, ty), (x + 3 * S, ty), (x, ty - 5 * S)], fill=(122, 82, 46, 255))
    if scaffold:
        wood, dark = (176, 124, 70), (120, 80, 44)
        poles = [(cx - 48 * S, cy - 4 * S), (cx + 48 * S, cy - 4 * S), (cx, cy - 26 * S), (cx, cy + 22 * S)]
        Ht = 96 * S
        for x, y in sorted(poles, key=lambda p: p[1]):
            dr.rectangle([x - 4 * S, y - Ht, x + 4 * S, y], fill=c(wood)); dr.rectangle([x, y - Ht, x + 4 * S, y], fill=c(dark))
        for f in (0.38, 0.78):
            for (a, b) in [(poles[0], poles[3]), (poles[3], poles[1]), (poles[2], poles[0]), (poles[2], poles[1])]:
                ya, yb = a[1] - Ht * f, b[1] - Ht * f
                dr.polygon([(a[0], ya - 5 * S), (b[0], yb - 5 * S), (b[0], yb + 5 * S), (a[0], ya + 5 * S)], fill=c(wood, 1.05))
                dr.line([(a[0], ya + 5 * S), (b[0], yb + 5 * S)], fill=c(dark), width=2 * S)
        dr.line([(poles[0][0], poles[0][1] - Ht * .38), (poles[3][0], poles[3][1] - Ht * .78)], fill=c(dark), width=3 * S)
        # taş yığını
        for i, (dx, dy) in enumerate([(-62, 24), (-50, 30), (-56, 18)]):
            x, y = cx + dx * S, cy + dy * S
            dr.rounded_rectangle([x - 12 * S, y - 7 * S, x + 12 * S, y + 7 * S], radius=3 * S, fill=c((170, 164, 150), 1 - i * .08), outline=c((110, 104, 94)), width=S)
    # dış çizgi
    a = im.split()[3].point(lambda v: 255 if v > 200 else 0).filter(ImageFilter.MaxFilter(2 * S + 1))
    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ol = Image.new("RGBA", im.size, (40, 30, 22, 255)); ol.putalpha(a.point(lambda v: int(v * .8))); out.alpha_composite(ol); out.alpha_composite(im)
    out = out.resize((320, 320), Image.LANCZOS)
    # rozet (+ ya da çekiç)
    b = Image.new("RGBA", (64 * S, 64 * S), (0, 0, 0, 0)); bd = ImageDraw.Draw(b)
    bd.ellipse([2 * S, 4 * S, 62 * S, 64 * S], fill=(90, 60, 10, 160))
    bd.ellipse([2 * S, 2 * S, 62 * S, 62 * S], fill=(120, 80, 20, 255))
    bd.ellipse([5 * S, 5 * S, 59 * S, 59 * S], fill=(255, 205, 60, 255))
    bd.ellipse([10 * S, 7 * S, 54 * S, 30 * S], fill=(255, 232, 140, 255))
    if scaffold:
        bd.rectangle([29 * S, 22 * S, 35 * S, 50 * S], fill=(90, 56, 20, 255)); bd.rounded_rectangle([18 * S, 15 * S, 46 * S, 27 * S], radius=3 * S, fill=(70, 70, 80, 255))
    else:
        bd.rounded_rectangle([28 * S, 15 * S, 36 * S, 49 * S], radius=2 * S, fill=(90, 56, 20, 255)); bd.rounded_rectangle([15 * S, 28 * S, 49 * S, 36 * S], radius=2 * S, fill=(90, 56, 20, 255))
    b = b.resize((48, 48), Image.LANCZOS)
    out.alpha_composite(b, (160 - 24, 160 - 6))
    return out


def ic_up():
    n = 96 * S; im = Image.new("RGBA", (n, n), (0, 0, 0, 0)); dr = ImageDraw.Draw(im)
    dr.ellipse([4 * S, 8 * S, 92 * S, 96 * S], fill=(10, 50, 20, 140))
    dr.ellipse([4 * S, 4 * S, 92 * S, 92 * S], fill=(18, 92, 36, 255))
    dr.ellipse([9 * S, 9 * S, 87 * S, 87 * S], fill=(64, 196, 84, 255))
    dr.ellipse([16 * S, 12 * S, 80 * S, 46 * S], fill=(140, 236, 140, 255))
    arrow = [(48, 18), (76, 50), (59, 50), (59, 76), (37, 76), (37, 50), (20, 50)]
    dr.polygon([(x * S + 2 * S, y * S + 3 * S) for x, y in arrow], fill=(12, 70, 26, 200))
    dr.polygon([(x * S, y * S) for x, y in arrow], fill=(255, 255, 255, 255))
    return im.resize((96, 96), Image.LANCZOS)


def ic_energy():
    n = 96 * S; im = Image.new("RGBA", (n, n), (0, 0, 0, 0)); dr = ImageDraw.Draw(im)
    bolt = [(56, 6), (22, 54), (44, 54), (36, 90), (76, 38), (52, 38), (62, 6)]
    dr.polygon([(x * S + 3 * S, y * S + 3 * S) for x, y in bolt], fill=(90, 50, 0, 170))
    dr.polygon([(x * S, y * S) for x, y in bolt], fill=(150, 80, 0, 255))
    inner = [(55, 13), (30, 50), (49, 50), (43, 77), (68, 42), (47, 42), (58, 13)]
    dr.polygon([(x * S, y * S) for x, y in inner], fill=(255, 196, 40, 255))
    dr.polygon([(x * S, y * S) for x, y in [(55, 13), (40, 36), (47, 36), (58, 13)]], fill=(255, 240, 150, 255))
    return im.resize((96, 96), Image.LANCZOS)


def ic_point():
    """Görev hedefini gösteren altın ok (aşağı bakar)."""
    n = 96 * S; im = Image.new("RGBA", (n, n), (0, 0, 0, 0)); dr = ImageDraw.Draw(im)
    arrow = [(30, 6), (66, 6), (66, 44), (86, 44), (48, 88), (10, 44), (30, 44)]
    dr.polygon([(x * S + 3 * S, y * S + 4 * S) for x, y in arrow], fill=(60, 30, 0, 150))
    dr.polygon([(x * S, y * S) for x, y in arrow], fill=(120, 70, 10, 255))
    inner = [(36, 12), (60, 12), (60, 50), (74, 50), (48, 80), (22, 50), (36, 50)]
    dr.polygon([(x * S, y * S) for x, y in inner], fill=(255, 200, 50, 255))
    dr.polygon([(x * S, y * S) for x, y in [(36, 12), (46, 12), (46, 50), (36, 50)]], fill=(255, 238, 150, 255))
    return im.resize((96, 96), Image.LANCZOS)


if __name__ == "__main__":
    ic_point().save(os.path.join(ROOT, "UI", "ic_point.png"))
    ic_energy().save(os.path.join(ROOT, "UI", "ic_energy.png"))
    p = os.path.join(ROOT, "Art", "base_misc.png")
    sheet = Image.open(p).convert("RGBA")
    for i, cell in enumerate([plot(False), plot(True)]):
        sheet.paste(Image.new("RGBA", (320, 320), (0, 0, 0, 0)), (i * 320, 0))
        sheet.alpha_composite(cell, (i * 320, 0))
    sheet.save(p)
    ic_up().save(os.path.join(ROOT, "UI", "ic_up.png"))
    print("ok")
