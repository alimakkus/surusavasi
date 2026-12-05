# İzometrik bina çizim kitaplığı (Pillow + numpy): dokulu kutular, kırma çatılar, yuvarlak kuleler, bayraklar.
# Tuval 512x768 (2 kat örneklenir); zemin plakasının ortası (256, 600), plaka genişliği 420 px (Art.cs ile aynı).
import math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

S = 2
W, H = 512 * S, 768 * S
CX, CY = 256 * S, 600 * S
LIGHT = np.array([-0.55, -0.35, 0.75])  # sol-üst-önden ışık
K = 1.0  # dünya ölçeği: binaları plakaya göre büyütmek için (plaka boyu sabit kalır)


def P(x, y, z=0):
    """Dünya (x, y, z) → ekran. 2:1 izometri; +x sağ-ön, +y sol-ön, z yukarı."""
    return (CX + (x - y) * K, CY + ((x + y) / 2 - z) * K)


def rgb(c, k=1.0, a=255):
    return tuple(int(max(0, min(255, v * k))) for v in c[:3]) + (a,)


# ---------------- Dokular ----------------
def noise(w, h, seed, scale=6):
    r = np.random.default_rng(abs(int(seed)))
    small = r.random((max(2, h // scale), max(2, w // scale)))
    return np.array(Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)) / 255.0


def bricks(w, h, base, bw=30, bh=15, mortar=(112, 104, 94), seed=1, var=.12, rows_offset=True):
    r = random.Random(seed)
    im = Image.new("RGBA", (w, h), rgb(mortar)); dr = ImageDraw.Draw(im)
    y = 0; row = 0
    while y < h:
        off = (bw // 2 if row % 2 and rows_offset else 0) - r.randint(0, 6)
        x = -off
        while x < w:
            k = 1 + r.uniform(-var, var)
            bwr = bw + r.randint(-4, 4)
            dr.rounded_rectangle([x + 1, y + 1, x + bwr - 2, y + bh - 2], radius=3, fill=rgb(base, k))
            dr.line([x + 2, y + 2, x + bwr - 4, y + 2], fill=rgb(base, k * 1.18), width=2)  # üst kenar parlaması
            dr.line([x + 2, y + bh - 3, x + bwr - 3, y + bh - 3], fill=rgb(base, k * .78), width=2)
            x += bwr
        y += bh; row += 1
    a = np.array(im).astype(float)
    n = noise(w, h, seed + 9, 3)[..., None]
    a[..., :3] *= (0.9 + 0.2 * n)
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def planks(w, h, base, seed=2, pw=14, vertical=True):
    r = random.Random(seed)
    im = Image.new("RGBA", (w, h), rgb(base, .6)); dr = ImageDraw.Draw(im)
    x = 0
    while x < w:
        k = 1 + r.uniform(-.12, .12)
        dr.rectangle([x + 1, 0, x + pw - 1, h], fill=rgb(base, k))
        for _ in range(3):
            yy = r.randint(0, h); dr.line([x + 3, yy, x + pw - 4, yy + r.randint(-3, 3)], fill=rgb(base, k * .8), width=1)
        x += pw
    if not vertical: im = im.rotate(90, expand=True).resize((w, h))
    return im


def shingles(w, h, base, seed=3, sw=22, sh=14):
    r = random.Random(seed)
    im = Image.new("RGBA", (w, h), rgb(base, .55)); dr = ImageDraw.Draw(im)
    y = h; row = 0
    while y > -sh:
        x = -(sw // 2 if row % 2 else 0)
        while x < w + sw:
            k = 1 + r.uniform(-.1, .1)
            dr.rounded_rectangle([x, y - sh * 1.6, x + sw - 2, y], radius=sw // 2, fill=rgb(base, k * .8))
            dr.rounded_rectangle([x + 1, y - sh * 1.6, x + sw - 3, y - 3], radius=sw // 2, fill=rgb(base, k))
            dr.line([x + 4, y - sh * 1.3, x + sw - 6, y - sh * 1.3], fill=rgb(base, k * 1.25), width=2)
            x += sw
        y -= sh; row += 1
    return im


def cobbles(w, h, base, seed=4):
    r = random.Random(seed)
    im = Image.new("RGBA", (w, h), rgb(base, .55)); dr = ImageDraw.Draw(im)
    for _ in range(int(w * h / 500)):
        x, y = r.randint(-10, w), r.randint(-10, h); s = r.randint(12, 22); k = 1 + r.uniform(-.15, .12)
        dr.rounded_rectangle([x, y, x + s * 1.3, y + s], radius=6, fill=rgb(base, k), outline=rgb(base, .6), width=2)
    return im


# ---------------- Doku → paralelkenar ----------------
def warp(canvas, tex, O, U, V, mask_poly=None):
    """Dokuyu (sol-üst O, sağa U, aşağı V ekran vektörleri) paralelkenara eşler ve tuvale yapıştırır."""
    tw, th = tex.size
    M = np.array([[U[0] / tw, V[0] / th], [U[1] / tw, V[1] / th]])
    Mi = np.linalg.inv(M)
    a, b = Mi[0]; d, e = Mi[1]
    c = -(a * O[0] + b * O[1]); f = -(d * O[0] + e * O[1])
    layer = tex.transform((W, H), Image.AFFINE, (a, b, c, d, e, f), resample=Image.BICUBIC)
    if mask_poly is None:
        mask_poly = [O, (O[0] + U[0], O[1] + U[1]), (O[0] + U[0] + V[0], O[1] + U[1] + V[1]), (O[0] + V[0], O[1] + V[1])]
    m = Image.new("L", (W, H), 0); ImageDraw.Draw(m).polygon(mask_poly, fill=255)
    la = np.array(layer); la[..., 3] = np.minimum(la[..., 3], np.array(m))
    canvas.alpha_composite(Image.fromarray(la))


def shade_img(im, k, grad=None):
    a = np.array(im).astype(float)
    a[..., :3] *= k
    if grad is not None:  # dikey ortam gölgesi (alt koyu)
        h = a.shape[0]; g = np.linspace(grad[0], grad[1], h)[:, None, None]
        a[..., :3] *= g
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


# ---------------- Yapı parçaları ----------------
class Scene:
    def __init__(self):
        self.items = []  # (derinlik, çizim fonksiyonu)

    def add(self, depth, fn): self.items.append((depth, fn))

    def render(self, canvas):
        for _, fn in sorted(self.items, key=lambda t: t[0]): fn(canvas)


def grassy(w, h, seed=12):
    """Çimenli toprak: yeşil gürültü + toprak lekeleri."""
    n = noise(w, h, seed, 18); n2 = noise(w, h, seed + 1, 5)
    g = np.stack([88 + 40 * n, 140 + 40 * n, 60 + 20 * n], -1) * (0.88 + .2 * n2[..., None])
    dirt = np.array([150, 116, 76]); m = (noise(w, h, seed + 2, 40) > .62)[..., None]
    g = np.where(m, dirt * (0.9 + .15 * n2[..., None]), g)
    a = np.dstack([np.clip(g, 0, 255), np.full((h, w), 255)]).astype(np.uint8)
    return Image.fromarray(a, "RGBA")


def plate(canvas, A=210, thick=14, top=(150, 142, 126), side=(104, 92, 76), kind="cobble"):
    """Zemin plakası: taş döşeli (ya da çimenli) elmas + kalınlık. Ölçek K'dan bağımsız aynı boyda."""
    A = A / K; thick = thick / K
    t = cobbles(420, 420, top, seed=11) if kind == "cobble" else grassy(420, 420)
    if kind != "cobble": side = (110, 84, 54)
    warp(canvas, shade_img(t, 1.05), P(-A, -A, 0), (P(A, -A)[0] - P(-A, -A)[0], P(A, -A)[1] - P(-A, -A)[1]),
         (P(-A, A)[0] - P(-A, -A)[0], P(-A, A)[1] - P(-A, -A)[1]))
    dr = ImageDraw.Draw(canvas)
    dr.polygon([P(-A, A), P(A, A), P(A, A, -thick), P(-A, A, -thick)], fill=rgb(side, 1.0))
    dr.polygon([P(A, A), P(A, -A), P(A, -A, -thick), P(A, A, -thick)], fill=rgb(side, .78))
    dr.line([P(-A, A), P(A, A), P(A, -A)], fill=rgb(top, 1.25), width=3)


def box(canvas, x0, y0, x1, y1, z0, z1, tex_fn, top=None, win=None, door=False, seed=0):
    """Dokulu kutu: sol-ön (y=y1) ve sağ-ön (x=x1) yüzler + üst. tex_fn(w,h,seed) → doku."""
    hz = z1 - z0
    for face in ("left", "right"):
        L = (x1 - x0) if face == "left" else (y1 - y0)
        tw, th = int(L * 1.2) + 2, int(hz) + 2
        t = tex_fn(tw, th, seed + (1 if face == "left" else 2))
        dr = ImageDraw.Draw(t)
        if win:
            n, wc = win
            for i in range(n):
                wx = tw * (i + .5) / n; ww = min(26, tw / n * .42); wy0 = th * .22
                if door and face == "left" and i == n // 2 and hz > 60: continue
                for fl in range(max(1, int(hz // 90))):
                    yy = wy0 + fl * 90
                    if yy + ww * 1.6 > th - 20: break
                    dr.rounded_rectangle([wx - ww / 2 - 3, yy - 3, wx + ww / 2 + 3, yy + ww * 1.6 + 3], radius=int(ww / 2) + 3, fill=(70, 62, 54, 255))
                    dr.rounded_rectangle([wx - ww / 2, yy, wx + ww / 2, yy + ww * 1.6], radius=int(ww / 2), fill=wc)
                    dr.line([wx, yy + 2, wx, yy + ww * 1.6], fill=(90, 70, 50, 255), width=2)
        if door and face == "left":
            dw, dh = min(46, tw * .3), min(70, th * .55)
            dx = tw / 2
            dr.rounded_rectangle([dx - dw / 2 - 5, th - dh - 5, dx + dw / 2 + 5, th], radius=int(dw / 2) + 5, fill=(96, 90, 84, 255))
            pl = planks(int(dw), int(dh), (120, 76, 42), pw=9)
            m = Image.new("L", pl.size, 0); ImageDraw.Draw(m).rounded_rectangle([0, 0, dw - 1, dh + 20], radius=int(dw / 2), fill=255)
            t.paste(pl, (int(dx - dw / 2), int(th - dh)), m)
            dr.ellipse([dx + dw * .22, th - dh * .45, dx + dw * .22 + 5, th - dh * .45 + 5], fill=(230, 190, 80, 255))
        k = 1.0 if face == "left" else .74
        t = shade_img(t, k, grad=(1.08, .82))
        if face == "left":
            O = P(x0, y1, z1); U = (P(x1, y1)[0] - P(x0, y1)[0], P(x1, y1)[1] - P(x0, y1)[1])
        else:
            O = P(x1, y1, z1); U = (P(x1, y0)[0] - P(x1, y1)[0], P(x1, y0)[1] - P(x1, y1)[1])
        warp(canvas, t, O, U, (0, hz))
    if top is not None:
        dr = ImageDraw.Draw(canvas)
        dr.polygon([P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1)], fill=rgb(top, 1.12))
    # kenar çizgileri
    dr = ImageDraw.Draw(canvas)
    dr.line([P(x1, y1, z0), P(x1, y1, z1)], fill=(255, 255, 255, 60), width=2)


def crenels(canvas, x0, y0, x1, y1, z, base, step=22, h=16, d=10):
    """Mazgallar: kutunun ön iki kenarı boyunca küçük taş dişler."""
    def tooth(x, y):
        box(canvas, x - d / 2, y - d / 2, x + d / 2, y + d / 2, z, z + h, lambda w, hh, s: bricks(w, hh, base, bw=14, bh=8, seed=s), top=base)
    n = max(2, int((x1 - x0) / step))
    pts = []
    for i in range(n + 1): pts.append((x0 + (x1 - x0) * i / n, y0 + d / 2))
    for i in range(n + 1): pts.append((x0 + d / 2, y0 + (y1 - y0) * i / n))
    for i in range(n + 1): pts.append((x0 + (x1 - x0) * i / n, y1 - d / 2))
    for i in range(n + 1): pts.append((x1 - d / 2, y0 + (y1 - y0) * i / n))
    for (x, y) in sorted(set(pts), key=lambda p: p[0] + p[1]): tooth(x, y)


def hip_roof(canvas, x0, y0, x1, y1, z, hr, col, over=10, seed=5):
    """Piramit çatı (ön iki yüz görünür): kiremit dokulu, ışıklı/gölgeli."""
    xa, ya, xb, yb = x0 - over, y0 - over, x1 + over, y1 + over
    apex = P((x0 + x1) / 2, (y0 + y1) / 2, z + hr)
    for face in ("left", "right"):
        if face == "left": e0, e1 = P(xa, yb, z), P(xb, yb, z)
        else: e0, e1 = P(xb, yb, z), P(xb, ya, z)
        mid = ((e0[0] + e1[0]) / 2, (e0[1] + e1[1]) / 2)
        U = (e1[0] - e0[0], e1[1] - e0[1])
        Vup = (apex[0] - mid[0], apex[1] - mid[1])
        O = (e0[0] + Vup[0], e0[1] + Vup[1])
        tw = int(math.hypot(*U)); th = int(math.hypot(*Vup)) + 2
        t = shingles(max(8, tw), max(8, th), col, seed=seed + (0 if face == "left" else 1))
        t = shade_img(t, 1.1 if face == "left" else .72, grad=(1.15, .9))
        warp(canvas, t, O, U, (-Vup[0], -Vup[1]), mask_poly=[e0, e1, apex])
    dr = ImageDraw.Draw(canvas)
    dr.line([P(xb, yb, z), apex], fill=rgb(col, 1.35), width=3)
    dr.line([P(xa, yb, z), P(xb, yb, z), P(xb, ya, z)], fill=rgb(col, .5), width=3)
    return apex


def cyl_tower(canvas, x, y, r, z0, z1, wall, roof, roof_h=None, wins=2, seed=7, glow=None):
    """Yuvarlak kule: silindir gövde (sütun sütun gölgelenir) + konik kiremit çatı."""
    a = r * math.sqrt(2) * K; b = a / 2
    bx, by = P(x, y, z0); tx, ty = P(x, y, z1)
    h = int(by - ty)
    tex = np.array(bricks(int(a * 3.2) + 4, h + int(b) + 4, wall, bw=22, bh=12, seed=seed)).astype(float)
    layer = np.zeros((H, W, 4), float)
    x0, x1 = int(bx - a), int(bx + a)
    for px in range(x0, x1 + 1):
        dx = (px - bx) / a
        if abs(dx) > 1: continue
        th = math.asin(dx); e = b * math.sqrt(1 - dx * dx)
        ytop, ybot = int(ty + e), int(by + e)
        nrm = np.array([math.sin(th) * .9, 0.0, math.cos(th)])  # yüzey normali (ekran)
        lam = max(0.0, -LIGHT[0] * nrm[0] + LIGHT[2] * nrm[2] * .5 + .45)
        lam = .45 + .75 * min(1.0, lam)
        u = int((th / math.pi + .5) * (tex.shape[1] - 1))
        for py in range(max(0, ytop), min(H, ybot)):
            v = min(tex.shape[0] - 1, py - ytop)
            c = tex[v, u, :3] * lam * (0.82 + .22 * (1 - (py - ytop) / max(1, ybot - ytop)) ** .3)
            layer[py, px, :3] = c; layer[py, px, 3] = 255
    im = Image.fromarray(np.clip(layer, 0, 255).astype(np.uint8))
    dr = ImageDraw.Draw(im)
    # pencereler (ön yüzde)
    for i in range(wins):
        for wx in (-.35, .35) if wins > 1 else (0,):
            pass
    for f in range(max(1, int((z1 - z0) // 80))):
        wy = ty + 40 + f * 80
        if wy > by - 30: break
        ww = max(8, a * .22)
        dr.rounded_rectangle([bx - ww / 2 - 3, wy - 3, bx + ww / 2 + 3, wy + ww * 1.7 + 3], radius=int(ww / 2) + 3, fill=(70, 62, 54, 255))
        dr.rounded_rectangle([bx - ww / 2, wy, bx + ww / 2, wy + ww * 1.7], radius=int(ww / 2), fill=glow or (255, 214, 120, 255))
    canvas.alpha_composite(im)
    # tepe halkası (mazgal bandı)
    dr = ImageDraw.Draw(canvas)
    dr.ellipse([tx - a - 6, ty - b - 6, tx + a + 6, ty + b + 6], fill=rgb(wall, .95))
    dr.ellipse([tx - a - 6, ty - b - 6 + 10, tx + a + 6, ty + b + 6 + 10], outline=rgb(wall, .6), width=4)
    if roof is None: return (tx, ty)
    rh = (roof_h * K) if roof_h else a * 2.2
    ra, rb = a + 14, b + 7
    apex = (tx, ty - rh)
    cone = np.zeros((H, W, 4), float)
    sh = np.array(shingles(int(ra * 3.2), int(rh + rb) + 4, roof, seed=seed + 3)).astype(float)
    for px in range(int(tx - ra), int(tx + ra) + 1):
        dx = (px - tx) / ra
        if abs(dx) > 1: continue
        th = math.asin(dx); e = rb * math.sqrt(1 - dx * dx)
        ytop = apex[1] + rh * abs(dx) * .98; ybot = ty + e
        lam = .5 + .7 * max(0.0, min(1.0, -dx * .8 + .55))
        u = int((th / math.pi + .5) * (sh.shape[1] - 1))
        for py in range(int(max(0, ytop)), int(min(H, ybot))):
            v = int((py - apex[1]) / (ybot - apex[1] + 1e-3) * (sh.shape[0] - 1))
            cone[py, px, :3] = sh[min(sh.shape[0] - 1, v), u, :3] * lam; cone[py, px, 3] = 255
    canvas.alpha_composite(Image.fromarray(np.clip(cone, 0, 255).astype(np.uint8)))
    return apex


def flag(canvas, x, y, pole_h, col, size=60, wave=0.0):
    dr = ImageDraw.Draw(canvas)
    dr.line([(x, y), (x, y - pole_h)], fill=(70, 50, 34, 255), width=5)
    dr.ellipse([x - 6, y - pole_h - 8, x + 6, y - pole_h + 4], fill=(230, 190, 80, 255))
    pts = []
    for i in range(11):
        t = i / 10; pts.append((x + 3 + t * size, y - pole_h + 4 + math.sin(t * 5 + wave) * 6))
    for i in range(10, -1, -1):
        t = i / 10; pts.append((x + 3 + t * size, y - pole_h + 4 + size * .55 + math.sin(t * 5 + wave) * 6 - t * 8))
    dr.polygon(pts, fill=rgb(col))
    dr.line(pts[:11], fill=rgb(col, 1.3), width=3)


def banner(canvas, x, y, w, h, col, emblem=(240, 200, 80)):
    dr = ImageDraw.Draw(canvas)
    dr.rectangle([x - w / 2 - 4, y - 4, x + w / 2 + 4, y + 6], fill=(90, 62, 40, 255))
    dr.polygon([(x - w / 2, y), (x + w / 2, y), (x + w / 2, y + h), (x, y + h - w * .35), (x - w / 2, y + h)], fill=rgb(col))
    dr.polygon([(x - w / 2, y), (x - w / 2 + 6, y), (x - w / 2 + 6, y + h - 4), (x - w / 2, y + h)], fill=rgb(col, 1.3))
    dr.ellipse([x - w * .22, y + h * .28, x + w * .22, y + h * .28 + w * .44], fill=rgb(emblem))


def finish(canvas, glow=None):
    """Dış çizgi + yumuşak gölge + (isteğe bağlı) parıltı, sonra 512x768'e küçült."""
    a = canvas.split()[3]
    solid = a.point(lambda v: 255 if v > 128 else 0)
    ol = solid.filter(ImageFilter.MaxFilter(5))
    out = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    # zemin gölgesi
    sh = Image.new("L", canvas.size, 0); ImageDraw.Draw(sh).ellipse([CX - 470, CY - 110, CX + 470, CY + 150], fill=110)
    sh = sh.filter(ImageFilter.GaussianBlur(30))
    shl = Image.new("RGBA", canvas.size, (0, 0, 0, 255)); shl.putalpha(sh); out.alpha_composite(shl)
    if glow:
        g = solid.filter(ImageFilter.MaxFilter(21)).filter(ImageFilter.GaussianBlur(26))
        gl = Image.new("RGBA", canvas.size, glow + (255,)); gl.putalpha(g.point(lambda v: int(v * .55))); out.alpha_composite(gl)
    oll = Image.new("RGBA", canvas.size, (34, 28, 26, 255)); oll.putalpha(ol); out.alpha_composite(oll)
    out.alpha_composite(canvas)
    return out.resize((512, 768), Image.LANCZOS)
