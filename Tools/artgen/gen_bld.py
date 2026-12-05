# Üs binalarının kademe görselleri (Art/bld/<bina>_t1..t5.png): çiftlik, altın madeni, taş ocağı (demir), silahhane,
# hastane, gözetleme kulesi, pazar. Kışla ve karargâhın kendi dosyaları var (gen_hq.py, elde çizim).
# Çalıştırma: python Tools/artgen/gen_bld.py [önizleme.jpg]
import os, sys, math, random
from PIL import Image, ImageDraw, ImageFilter
import iso
from iso import P, box, hip_roof, cyl_tower, crenels, flag, banner, plate, bricks, planks, finish, rgb

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Art", "bld")
WIN = (255, 210, 110, 255)
# kademe: duvar dokusu, duvar rengi, çatı rengi
TIER = {
    1: ("wood", (150, 104, 62), (150, 96, 50)),
    2: ("stone", (196, 176, 140), (176, 70, 50)),
    3: ("stone", (186, 178, 164), (60, 96, 172)),
    4: ("stone", (190, 184, 172), (52, 88, 170)),
    5: ("stone", (230, 226, 214), (214, 168, 58)),
}


def walls(t):
    kind, col, _ = TIER[t]
    if kind == "wood": return lambda w, h, s: planks(w, h, col, seed=s, pw=16)
    return lambda w, h, s: bricks(w, h, col, seed=s)


GRASSY = {"farm", "mine", "quarry", "tower"}


def new(name=""):
    c = Image.new("RGBA", (iso.W, iso.H), (0, 0, 0, 0)); plate(c, kind="grass" if name in GRASSY else "cobble"); return c


def house(c, t, x0, y0, x1, y1, z, wins=2, door=True, roof_k=1.5, seed=1, roof=None):
    box(c, x0, y0, x1, y1, 0, z, walls(t), win=(wins, WIN), door=door, seed=seed)
    s = min(x1 - x0, y1 - y0)
    return hip_roof(c, x0, y0, x1, y1, z, s * roof_k * .5 + 20, roof or TIER[t][2], over=10, seed=seed + 3)


def blob(dr, x, y, rx, ry, col, steps=9):
    rx *= iso.K; ry *= iso.K
    for i in range(steps):
        k = i / (steps - 1); s = 1 - k * .55
        cc = rgb(col, .62 + .6 * k ** 1.2)
        dr.ellipse([x - rx * s - rx * .18 * k, y - ry * s - ry * .3 * k, x + rx * s - rx * .18 * k, y + ry * s - ry * .3 * k], fill=cc)


def smoke(c, x, y, n=4):
    lay = Image.new("RGBA", (iso.W, iso.H), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    for i in range(n):
        r = 18 + i * 9
        dr.ellipse([x - r + i * 14, y - i * 34 - r, x + r + i * 14, y - i * 34 + r], fill=(235, 235, 235, 150 - i * 25))
    c.alpha_composite(lay.filter(ImageFilter.GaussianBlur(4)))


def field(c, x0, y0, x1, y1, ripe=True):
    dr = ImageDraw.Draw(c)
    dr.polygon([P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)], fill=(122, 88, 52, 255))
    rows = int((x1 - x0) / 14)
    for i in range(rows):
        x = x0 + 7 + i * 14
        col = (222, 190, 70) if ripe else (110, 170, 60)
        dr.line([P(x, y0 + 4, 2), P(x, y1 - 4, 2)], fill=rgb(col, .7), width=10)
        dr.line([P(x - 2, y0 + 4, 6), P(x - 2, y1 - 4, 6)], fill=rgb(col), width=6)
        for k in range(int((y1 - y0) / 12)):
            y = y0 + 6 + k * 12; px, py = P(x, y, 4)
            dr.line([(px, py), (px - 2, py - 12)], fill=rgb(col, 1.15), width=2)


def windmill(c, x, y, t):
    top = cyl_tower(c, x, y, 26, 0, 150 + t * 16, TIER[t][1] if TIER[t][0] == "stone" else (190, 170, 140), TIER[t][2], roof_h=60, seed=60 + t)
    hx, hy = P(x + 26, y + 26, 130 + t * 16)
    dr = ImageDraw.Draw(c)
    for k in range(4):
        a = math.radians(30 + k * 90); L = 120
        ex, ey = hx + math.cos(a) * L, hy + math.sin(a) * L * .9
        nx, ny = -math.sin(a) * 16, math.cos(a) * 16
        dr.line([(hx, hy), (ex, ey)], fill=(110, 76, 44, 255), width=6)
        dr.polygon([(hx + (ex - hx) * .25, hy + (ey - hy) * .25), (ex, ey), (ex + nx, ey + ny), (hx + (ex - hx) * .25 + nx, hy + (ey - hy) * .25 + ny)], fill=(236, 226, 200, 255), outline=(150, 120, 90, 255))
    dr.ellipse([hx - 9, hy - 9, hx + 9, hy + 9], fill=(90, 60, 36, 255))


def hay(c, x, y):
    dr = ImageDraw.Draw(c); px, py = P(x, y, 0)
    dr.ellipse([px - 26, py - 30, px + 26, py + 6], fill=(206, 170, 70, 255), outline=(150, 112, 40, 255), width=3)
    dr.ellipse([px - 14, py - 22, px + 6, py - 6], outline=(170, 130, 50, 255), width=3)


def crate(c, x, y, s=26, z=0, col=(170, 120, 70)):
    box(c, x - s / 2, y - s / 2, x + s / 2, y + s / 2, z, z + s, lambda w, h, sd: planks(w, h, col, seed=sd, pw=10), top=col)


def ore_pile(c, x, y, col, n=12, glow=False):
    dr = ImageDraw.Draw(c); px, py = P(x, y, 0); r = random.Random(int(x * 7 + y))
    if glow:
        g = Image.new("RGBA", (iso.W, iso.H), (0, 0, 0, 0)); ImageDraw.Draw(g).ellipse([px - 70, py - 60, px + 70, py + 20], fill=col + (90,))
        c.alpha_composite(g.filter(ImageFilter.GaussianBlur(14)))
    for i in range(n):
        a = r.random() * math.pi * 2; d = r.random() ** .6 * 34 * iso.K
        ox, oy = px + math.cos(a) * d, py + math.sin(a) * d * .5 - (34 * iso.K - d) * .7
        s = r.uniform(9, 15) * iso.K
        dr.polygon([(ox, oy - s), (ox + s, oy - s * .2), (ox + s * .4, oy + s * .7), (ox - s * .7, oy + s * .5), (ox - s, oy - s * .3)], fill=rgb(col, r.uniform(.85, 1.15)), outline=rgb(col, .55))
        dr.line([(ox - s * .4, oy - s * .5), (ox + s * .2, oy - s * .7)], fill=rgb(col, 1.5), width=2)


def cart(c, x, y, ore):
    box(c, x - 26, y - 18, x + 26, y + 18, 14, 44, lambda w, h, s: planks(w, h, (130, 90, 56), seed=s, pw=11), top=(110, 76, 46))
    dr = ImageDraw.Draw(c)
    for wx in (-16, 16):
        px, py = P(x + wx, y + 18, 12); dr.ellipse([px - 12, py - 12, px + 12, py + 12], fill=(60, 56, 54, 255), outline=(30, 28, 26, 255), width=3)
    ore_pile(c, x, y, ore, n=8)


def mound(c, x, y, col, big=1.0):
    dr = ImageDraw.Draw(c); px, py = P(x, y, 0)
    for (dx, dy, r) in [(-70, 10, 70), (60, 6, 76), (0, -26, 92), (-20, 20, 60), (40, 26, 56)]:
        k = iso.K; blob(dr, px + dx * big * k, py + (dy - 40) * big * k, r * big, r * .8 * big, col)
    return px, py


def tunnel(c, px, py, t):
    k = iso.K
    big = Image.new("RGBA", (iso.W, iso.H), (0, 0, 0, 0)); dr = ImageDraw.Draw(big); ox, oy = px, py; px, py = iso.W / 2, iso.H / 2
    dr.rounded_rectangle([px - 40, py - 96, px + 40, py], radius=38, fill=(28, 22, 20, 255))
    wood = (120, 82, 48)
    dr.rectangle([px - 50, py - 100, px - 38, py], fill=rgb(wood)); dr.rectangle([px + 38, py - 100, px + 50, py], fill=rgb(wood, .8))
    dr.rectangle([px - 56, py - 112, px + 56, py - 96], fill=rgb(wood, 1.1))
    if t >= 3:
        dr.ellipse([px - 66, py - 120, px - 50, py - 104], fill=(255, 200, 90, 255))  # fener
        dr.ellipse([px + 50, py - 120, px + 66, py - 104], fill=(255, 200, 90, 255))
    dr.line([(px - 18, py - 2), (px - 40, py + 70)], fill=(80, 72, 66, 255), width=4)
    dr.line([(px + 18, py - 2), (px + 40, py + 70)], fill=(80, 72, 66, 255), width=4)
    for j in range(5):
        yy = py + j * 15; ww = 22 + j * 5
        dr.line([(px - ww, yy), (px + ww, yy)], fill=(110, 80, 52, 255), width=4)
    bw, bh = int(iso.W * k), int(iso.H * k)
    big = big.resize((bw, bh), Image.BICUBIC)
    c.alpha_composite(big, (int(ox - bw / 2), int(oy - bh / 2)))


def cross_sign(c, x, y, z, s=40):
    dr = ImageDraw.Draw(c); px, py = P(x, y, z)
    dr.rounded_rectangle([px - s / 2, py - s / 2, px + s / 2, py + s / 2], radius=8, fill=(250, 250, 250, 255), outline=(180, 180, 180, 255), width=3)
    k = s * .18
    dr.rectangle([px - k, py - s * .34, px + k, py + s * .34], fill=(220, 50, 50, 255)); dr.rectangle([px - s * .34, py - k, px + s * .34, py + k], fill=(220, 50, 50, 255))


def stall(c, x, y, col):
    dr = ImageDraw.Draw(c)
    box(c, x - 28, y - 20, x + 28, y + 20, 0, 36, lambda w, h, s: planks(w, h, (150, 106, 64), seed=s, pw=12), top=(130, 92, 56))
    for (px, py) in [P(x - 28, y + 20), P(x + 28, y + 20), P(x + 28, y - 20)]:
        dr.line([(px, py), (px, py - 86)], fill=(110, 76, 44, 255), width=5)
    a, b, cc = P(x - 34, y + 26, 86), P(x + 34, y + 26, 86), P(x + 34, y - 26, 86)
    top = P(x, y, 112)
    for i in range(6):  # çizgili tente
        t0, t1 = i / 6, (i + 1) / 6
        l0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0); l1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
        dr.polygon([l0, l1, top], fill=rgb(col if i % 2 == 0 else (245, 240, 230)))
        r0 = (b[0] + (cc[0] - b[0]) * t0, b[1] + (cc[1] - b[1]) * t0); r1 = (b[0] + (cc[0] - b[0]) * t1, b[1] + (cc[1] - b[1]) * t1)
        dr.polygon([r0, r1, top], fill=rgb(col if i % 2 == 0 else (245, 240, 230), .78))
    for i, fc in enumerate([(230, 70, 60), (240, 180, 60), (120, 200, 80)]):  # meyveler
        px, py = P(x - 14 + i * 14, y + 16, 38); dr.ellipse([px - 7, py - 7, px + 7, py + 7], fill=fc + (255,))


def watch_tower(c, t):
    if t == 1:
        dr = ImageDraw.Draw(c)
        for (x, y) in [(-40, -40), (40, -40), (-40, 40), (40, 40)]:
            a, b = P(x, y, 0), P(x * .7, y * .7, 220)
            dr.line([a, b], fill=(120, 82, 48, 255), width=10)
        dr.line([P(-40, 40, 20), P(28, 28, 180)], fill=(100, 70, 40, 255), width=6)
        dr.line([P(40, 40, 20), P(-28, 28, 180)], fill=(100, 70, 40, 255), width=6)
        box(c, -42, -42, 42, 42, 210, 250, lambda w, h, s: planks(w, h, (150, 104, 62), seed=s, pw=14), top=(140, 98, 58))
        ap = hip_roof(c, -42, -42, 42, 42, 290, 70, (150, 96, 50), over=8, seed=71)
        dr = ImageDraw.Draw(c)
        for (x, y) in [(-42, 42), (42, 42), (42, -42)]:
            dr.line([P(x, y, 250), P(x, y, 290)], fill=(110, 76, 44, 255), width=6)
        flag(c, ap[0], ap[1] + 4, 60, (60, 110, 200), size=46)
        return
    _, col, roof = TIER[t]
    h = 200 + t * 30
    if t >= 4:
        box(c, -70, -70, 70, 70, 0, 60, walls(t), top=col, seed=80)
        crenels(c, -70, -70, 70, 70, 60, col, step=24, h=14, d=10)
    ap = cyl_tower(c, 0, 0, 44 + t * 4, 0 if t < 4 else 30, h, col, roof, roof_h=110, seed=81 + t)
    if t >= 3:  # ön tarafta küçük nöbet kulübesi
        box(c, 40, 50, 100, 110, 0, 70, walls(t), win=(1, WIN), door=True, seed=82)
        hip_roof(c, 40, 50, 100, 110, 70, 50, roof, over=8, seed=83)
    flag(c, ap[0], ap[1] + 4, 66, (220, 60, 50), size=52)


def make(name, t):
    random.seed(t * 13 + len(name))
    iso.K = 1.45
    c = new(name); _, col, roof = TIER[t]
    if name == "farm":
        if t >= 3: windmill(c, -120, -110, t)
        ap = house(c, t, -40 - 4 * t, -90 - 4 * t, 50 + 4 * t, 0, 90 + 12 * t, wins=2, roof_k=1.3, seed=10 + t)
        field(c, -150, 30, 60 + 10 * t, 150, ripe=t % 2 == 1)
        if t >= 2: hay(c, 120, 40)
        if t >= 4: hay(c, 140, 0); crate(c, 110, -60)
        flag(c, ap[0], ap[1] + 4, 56, (90, 170, 70), size=44)
    elif name == "mine" or name == "quarry":
        gold = name == "mine"
        rock = (150, 138, 120) if gold else (132, 134, 140)
        px, py = mound(c, -50, -70, rock, big=.85 + .07 * t)
        tunnel(c, px + 10, py - 4, t)
        if t >= 2:
            ap = house(c, t, 90, -130, 170, -50, 70 + 10 * t, wins=1, door=True, seed=20 + t)
        if gold:
            cart(c, -10, 100, (250, 200, 50))
            ore_pile(c, -110, 120, (250, 196, 50), n=10 + 3 * t, glow=t >= 3)
        else:
            for i in range(min(5, 1 + t)): crate(c, -120 + (i % 3) * 30, 90 + (i // 3) * 30, s=28, col=(150, 150, 156))
            ore_pile(c, 0, 130, (120, 124, 132), n=8 + 3 * t)
            if t >= 3:
                dr = ImageDraw.Draw(c); base = P(-130, -20, 0)
                dr.line([base, P(-130, -20, 260)], fill=(110, 76, 44, 255), width=10)
                dr.line([P(-130, -20, 250), P(-20, 60, 230)], fill=(110, 76, 44, 255), width=8)
                tip = P(-20, 60, 230); dr.line([tip, (tip[0], tip[1] + 110)], fill=(60, 60, 60, 255), width=3)
                dr.rectangle([tip[0] - 14, tip[1] + 110, tip[0] + 14, tip[1] + 132], fill=(150, 150, 156, 255), outline=(90, 90, 96, 255), width=2)
    elif name == "armory":
        ap = house(c, t, -70, -70, 60, 60, 110 + 14 * t, wins=2, roof_k=1.2, seed=30 + t)
        cx, cy = P(40, -50, 110 + 14 * t + 60)
        box(c, 20, -66, 50, -36, 0, 110 + 14 * t + 80, walls(min(5, max(2, t))), top=(80, 76, 72), seed=33)
        smoke(c, *P(35, -51, 110 + 14 * t + 100))
        dr = ImageDraw.Draw(c)
        for i in range(3 + (t >= 3)):  # silah askısı
            x0, y0 = P(80 + i * 4, 70 + i * 16, 0)
            dr.line([(x0, y0), (x0, y0 - 90)], fill=(110, 76, 44, 255), width=5)
            dr.polygon([(x0 - 6, y0 - 90), (x0 + 6, y0 - 90), (x0, y0 - 112)], fill=(200, 204, 210, 255))
        ax, ay = P(110, 20, 0)
        dr.polygon([(ax - 26, ay - 30), (ax + 26, ay - 30), (ax + 18, ay - 18), (ax + 10, ay - 18), (ax + 10, ay), (ax - 10, ay), (ax - 10, ay - 18), (ax - 18, ay - 18)], fill=(60, 60, 66, 255))
        if t >= 4: cyl_tower(c, -120, 110, 30, 0, 200 + 20 * t, col, roof, seed=36)
        flag(c, ap[0], ap[1] + 4, 56, (200, 60, 50), size=44)
    elif name == "hospital":
        ap = house(c, t, -80, -60, 70, 50, 100 + 12 * t, wins=3, roof_k=1.1, seed=40 + t, roof=roof if t != 1 else (190, 70, 60))
        cross_sign(c, -5, 50, 80 + 10 * t, s=46 * iso.K)
        if t >= 3:
            box(c, -70, 60, 0, 130, 0, 70, walls(t), win=(1, WIN), seed=44)
            hip_roof(c, -70, 60, 0, 130, 70, 46, roof, over=8, seed=45)
        dr = ImageDraw.Draw(c)
        for i in range(1 + (t >= 2) + (t >= 4)):  # sedye / yatak
            px, py = P(90 + i * 6, 40 + i * 34, 16)
            dr.rounded_rectangle([px - 26, py - 10, px + 26, py + 4], radius=4, fill=(240, 240, 240, 255), outline=(150, 150, 150, 255), width=2)
            dr.rectangle([px - 26, py - 14, px - 14, py - 6], fill=(220, 220, 255, 255))
        px, py = ap; dr.line([(px, py + 4), (px, py - 60)], fill=(70, 50, 34, 255), width=5)
        dr.rectangle([px + 3, py - 58, px + 50, py - 28], fill=(250, 250, 250, 255)); dr.rectangle([px + 22, py - 54, px + 30, py - 32], fill=(220, 50, 50, 255)); dr.rectangle([px + 12, py - 47, px + 40, py - 39], fill=(220, 50, 50, 255))
    elif name == "tower":
        watch_tower(c, t)
    elif name == "barracks":
        ap = house(c, t, -120, -60, 40, 40, 100 + 10 * t, wins=3, roof_k=1.0, seed=90 + t)
        for i, (x, y) in enumerate([(90, -90), (120, 10)][: 1 + (t >= 4)]):  # çadırlar
            box(c, x - 26, y - 26, x + 26, y + 26, 0, 16, lambda w, h, s: planks(w, h, (220, 206, 170), seed=s, pw=20), top=(220, 206, 170))
            hip_roof(c, x - 26, y - 26, x + 26, y + 26, 16, 60, (230, 216, 180) if i == 0 else (196, 60, 50), over=6, seed=95 + i)
        dr = ImageDraw.Draw(c)
        for i in range(2 + (t >= 4)):  # talim kuklaları
            px, py = P(-40 + i * 40, 110 - i * 6, 0); k = iso.K
            dr.line([(px, py), (px, py - 70 * k)], fill=(110, 76, 44, 255), width=int(5 * k))
            dr.line([(px - 22 * k, py - 50 * k), (px + 22 * k, py - 50 * k)], fill=(110, 76, 44, 255), width=int(5 * k))
            dr.ellipse([px - 14 * k, py - 64 * k, px + 14 * k, py - 30 * k], fill=(214, 180, 100, 255), outline=(150, 116, 60, 255), width=2)
            dr.ellipse([px - 10 * k, py - 88 * k, px + 10 * k, py - 66 * k], fill=(214, 180, 100, 255), outline=(150, 116, 60, 255), width=2)
        if t >= 4: cyl_tower(c, -130, 110, 30, 0, 160 + 20 * t, col, roof, seed=97)
        flag(c, ap[0], ap[1] + 4, 60, (60, 110, 200), size=48)
    elif name == "market":
        ap = house(c, t, -110, -110, -10 + 6 * t, -20, 100 + 12 * t, wins=2, roof_k=1.2, seed=50 + t)
        cols = [(220, 60, 50), (60, 110, 200), (60, 170, 80), (230, 170, 40)]
        spots = [(60, 60), (-60, 100), (120, -40), (100, 130)]
        for i in range(min(4, 1 + (t + 1) // 2 + (t >= 5))): stall(c, spots[i][0], spots[i][1], cols[i])
        for i in range(1 + t // 2): crate(c, -130 + i * 30, 40, s=26)
        flag(c, ap[0], ap[1] + 4, 56, (230, 170, 40), size=44)
    return finish(c, glow=(255, 220, 120) if t == 5 else None)


NAMES = ["farm", "mine", "quarry", "armory", "hospital", "tower", "market", "barracks"]

if __name__ == "__main__":
    names = [a for a in sys.argv[1:] if not a.endswith(".jpg")] or NAMES
    prev = next((a for a in sys.argv[1:] if a.endswith(".jpg")), None)
    if prev:
        sheet = Image.new("RGBA", (512 * 5, 768 * len(names)), (80, 120, 70, 255))
        for j, n in enumerate(names):
            for t in range(1, 6): sheet.alpha_composite(make(n, t), ((t - 1) * 512, j * 768))
        sheet.convert("RGB").resize((1280, 384 * len(names))).save(prev); print("önizleme")
    else:
        for n in names:
            for t in range(3 if n == "barracks" else 1, 6): make(n, t).save(os.path.join(OUT, f"{n}_t{t}.png"))   # kışla t1-t2 elde çizim
            print("ok", n)
