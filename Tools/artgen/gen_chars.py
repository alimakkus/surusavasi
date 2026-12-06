# Karakter çizimleri: 12 zombi türü x 20 bölge (Art/enemies_mXX.png, 8x3 hücre 256), 8 elit (Art/elites.png, 8x2 hücre 256),
# 10 patron (Art/bosses.png, 5x4 hücre 400) ve askerler (Art/units.png hücre 6-9, 192).
# Ön görünüm, iri kafa, gölgeli parçalar, koyu dış çizgi, parlayan gözler. Her karakter 2 kare yürüme.
# Çalıştırma: python Tools/artgen/gen_chars.py [önizleme.jpg]
import os, sys, re, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from multiprocessing import Pool

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(ROOT, "Assets", "Resources", "Art")
SS = 3  # süper örnekleme

ORDER = ["walker", "runner", "spitter", "armored", "splitter", "brute", "wraith", "giant", "mummy", "frost", "ember", "toxic"]


def hx(h):
    h = h.lstrip("#"); return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
def mix(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))
def k(c, f): return tuple(max(0, min(255, int(v * f))) for v in c[:3])
def odd(v): v = int(round(v)); return v + 1 if v % 2 == 0 else max(1, v)


def load_maps():
    src = open(os.path.join(ROOT, "Assets", "Scripts", "Core", "Battle", "BattleData.cs"), encoding="utf-8").read()
    out = []
    for m in re.finditer(r'new MapInfo\("([^"]*)"((?:\s*,\s*"#[0-9a-fA-F]{6}")+)', src):
        cs = re.findall(r"#[0-9a-fA-F]{6}", m.group(2))
        out.append(dict(name=m.group(1), skin=cs[4], shirt=cs[5], eye=cs[6]))
    return out


# ---------------- Çizim altyapısı ----------------
def draw_prims(d, prims, fill):
    for p in prims:
        t = p[0]
        if t == "e":
            x0, y0, x1, y1 = p[1]; d.ellipse([x0 * SS, y0 * SS, x1 * SS, y1 * SS], fill=fill)
        elif t == "p":
            d.polygon([(x * SS, y * SS) for x, y in p[1]], fill=fill)
        elif t == "r":
            x0, y0, x1, y1 = p[1]; d.rounded_rectangle([x0 * SS, y0 * SS, x1 * SS, y1 * SS], radius=max(1, p[2] * SS), fill=fill)
        elif t == "c":
            (x0, y0), (x1, y1), w = p[1], p[2], p[3]
            d.line([x0 * SS, y0 * SS, x1 * SS, y1 * SS], fill=fill, width=max(1, int(w * SS)))
            r = w * SS / 2
            for (x, y) in ((x0, y0), (x1, y1)): d.ellipse([x * SS - r, y * SS - r, x * SS + r, y * SS + r], fill=fill)
        elif t == "l":
            d.line([(x * SS, y * SS) for x, y in p[1]], fill=fill, width=max(1, int(p[2] * SS)), joint="curve")
        elif t == "pie":
            x0, y0, x1, y1 = p[1]; d.pieslice([x0 * SS, y0 * SS, x1 * SS, y1 * SS], p[2], p[3], fill=fill)
        elif t == "ch":
            x0, y0, x1, y1 = p[1]; d.chord([x0 * SS, y0 * SS, x1 * SS, y1 * SS], p[2], p[3], fill=fill)


def shade(L, amt, edge_col, edge_w):
    bb = L.getbbox()
    if not bb: return L
    pad = 2
    bb = (max(0, bb[0] - pad), max(0, bb[1] - pad), min(L.size[0], bb[2] + pad), min(L.size[1], bb[3] + pad))
    C = L.crop(bb); a = np.asarray(C).astype(np.float32)
    h, w = a.shape[:2]
    gx = np.linspace(-1, 1, w)[None, :]; gy = np.linspace(-1, 1, h)[:, None]
    g = 1 + amt * (-.5 * gx - .85 * gy) / 1.35
    a[..., :3] *= g[..., None]
    if edge_col is not None:
        A = C.getchannel("A")
        er = np.asarray(A.filter(ImageFilter.MinFilter(odd(edge_w * SS)))).astype(np.float32)
        e = np.clip((a[..., 3] - er) / 255.0, 0, 1)[..., None] * .8
        a[..., :3] = a[..., :3] * (1 - e) + np.array(edge_col, np.float32) * e
    np.clip(a, 0, 255, out=a)
    L.paste(Image.fromarray(a.astype(np.uint8), "RGBA"), bb[:2])
    return L


class Cv:
    def __init__(s, cell):
        s.cell = cell; s.N = cell * SS
        s.back = Image.new("RGBA", (s.N, s.N)); s.base = Image.new("RGBA", (s.N, s.N))
        s.top = Image.new("RGBA", (s.N, s.N)); s.glow = Image.new("RGBA", (s.N, s.N))

    def part(s, prims, col, sh=.34, edge=.9, a=255):
        L = Image.new("RGBA", (s.N, s.N)); draw_prims(ImageDraw.Draw(L), prims, tuple(col[:3]) + (a,))
        shade(L, sh, k(col, .5) if edge else None, edge or 1)
        s.base.alpha_composite(L)

    def flat(s, prims, col, a=255, layer="base"):
        L = Image.new("RGBA", (s.N, s.N)); draw_prims(ImageDraw.Draw(L), prims, tuple(col[:3]) + (a,))
        getattr(s, layer).alpha_composite(L)

    def glowp(s, prims, col, a=255): s.flat(prims, col, a, "glow")
    def backp(s, prims, col, a=255): s.flat(prims, col, a, "back")

    def finish(s, ow=2.3, oc=(22, 16, 18)):
        N = s.N
        A = s.base.getchannel("A")
        dil = A.filter(ImageFilter.MaxFilter(odd(ow * SS * 2)))
        out = Image.new("RGBA", (N, N))
        if s.back.getbbox():
            out.alpha_composite(s.back.filter(ImageFilter.GaussianBlur(s.cell * SS * .035)))
        ol = Image.new("RGBA", (N, N), oc + (255,)); ol.putalpha(dil)
        out.alpha_composite(ol); out.alpha_composite(s.base); out.alpha_composite(s.top)
        if s.glow.getbbox():
            g = s.glow.filter(ImageFilter.GaussianBlur(3.5 * SS))
            out.alpha_composite(g); out.alpha_composite(g)
            sg = s.glow.copy(); sg.putalpha(sg.getchannel("A").point(lambda v: int(v * .55)))
            out.alpha_composite(sg)
        return out.resize((s.cell, s.cell), Image.LANCZOS)


# ---------------- İnsansı iskelet ----------------
def rig(o, f):
    u = o["H"] / 100.0; cx = o.get("cx", 128); F = o["F"]
    bob = (-1.6 * u if f == 1 else 0) * o.get("bobk", 1)
    Lg = o.get("leg", 27) * u; Th = o.get("torso", 29) * u; R = o.get("head", 17) * u; Tw = o.get("tw", 30) * u
    hip = F - Lg + bob; sh = hip - Th
    hxx = cx + o.get("hoff", 0) * u + (o.get("tilt", 0) * u * (1 if f == 0 else -1))
    hy = sh - R * o.get("neck", .72) + o.get("hdrop", 0) * u
    return dict(cx=cx, F=F, u=u, hip=hip, sh=sh, hx=hxx, hy=hy, R=R, Tw=Tw, f=f, bob=bob)


def legs(cv, A, up, low, shoe, w=10, spread=.22, stride=4, shoe_k=.75):
    u, f = A["u"], A["f"]
    for side in (-1, 1):
        lift = stride * u if (side == -1) == (f == 0) else 0
        x = A["cx"] + side * A["Tw"] * spread; top = A["hip"] - 3 * u; foot = A["F"] - lift
        knee = (top + foot) / 2 - 1 * u
        cv.part([("c", (x, top), (x + side * 1.2 * u, knee), w * u)], up)
        cv.part([("c", (x + side * 1.2 * u, knee), (x + side * .6 * u, foot - 3 * u), w * .86 * u)], low)
        sw = w * shoe_k
        cv.part([("e", (x + side * .6 * u - sw * u, foot - 5.5 * u, x + side * .6 * u + sw * u, foot + .8 * u))], shoe, sh=.4)


def torso(cv, A, col, torn=True, belly=0, wb=.82, top_y=0):
    u, cx, Tw, sh, hip = A["u"], A["cx"], A["Tw"], A["sh"] + top_y * A["u"], A["hip"]
    pts = [(cx - Tw / 2, sh + 4 * u), (cx - Tw / 2 + 5 * u, sh - 1.5 * u), (cx + Tw / 2 - 5 * u, sh - 1.5 * u), (cx + Tw / 2, sh + 4 * u),
           (cx + Tw * wb / 2 + belly * u, hip - 7 * u), (cx + Tw * wb / 2, hip + 2 * u)]
    if torn:
        n = 7; x0, x1 = cx + Tw * wb / 2, cx - Tw * wb / 2
        for i in range(1, n):
            pts.append((x0 + (x1 - x0) * i / n, hip + 2 * u + (4.5 * u if i % 2 else 0)))
    pts += [(cx - Tw * wb / 2, hip + 2 * u), (cx - Tw * wb / 2 - belly * u, hip - 7 * u)]
    cv.part([("p", pts)], col)
    return pts


def hand(cv, x, y, skin, s, claw=True, fist=False):
    cv.part([("e", (x - s, y - s, x + s, y + s))], skin, sh=.3)
    if claw and not fist:
        for dx in (-.7, 0, .7):
            cv.flat([("l", [(x + dx * s, y - s * .6), (x + dx * s * 1.5, y - s * 1.7)], s * .42)], k(skin, .9))
            cv.flat([("e", (x + dx * s * 1.5 - s * .22, y - s * 1.95, x + dx * s * 1.5 + s * .22, y - s * 1.5))], (235, 228, 205))


def arms(cv, A, skin, sleeve=None, style=("reach", "reach"), w=8, claw=True, hs=5, fist=False):
    u, cx, Tw, sh, f = A["u"], A["cx"], A["Tw"], A["sh"], A["f"]
    hands = []
    for i, side in enumerate((-1, 1)):
        st = style[i]; alt = (side == 1) == (f == 0)
        sx, sy = cx + side * (Tw / 2 - 2.5 * u), sh + 4 * u
        if st == "reach":
            ex, ey = cx + side * (Tw / 2 + 7 * u), sh + 9 * u
            hx_, hy_ = cx + side * (Tw / 2 + 9 * u), sh - 3 * u - (3.5 * u if alt else 0)
        elif st == "hang":
            ex, ey = cx + side * (Tw / 2 + 4 * u), sh + 14 * u
            hx_, hy_ = cx + side * (Tw / 2 + 5 * u), sh + 27 * u + (2 * u if alt else 0)
        elif st == "pump":
            ex, ey = cx + side * (Tw / 2 + 6 * u), sh + 11 * u
            hx_, hy_ = (cx + side * (Tw / 2 + 2 * u), sh + 2 * u) if alt else (cx + side * (Tw / 2 + 4 * u), sh + 22 * u)
        elif st == "up":
            ex, ey = cx + side * (Tw / 2 + 8 * u), sh - 2 * u
            hx_, hy_ = cx + side * (Tw / 2 + 9 * u), sh - 16 * u - (2 * u if alt else 0)
        elif st == "hold":   # silah tutan el: göğüs önünde
            ex, ey = cx + side * (Tw / 2 + 5 * u), sh + 13 * u
            hx_, hy_ = cx + side * (Tw / 2 - 1 * u), sh + 17 * u + (1 * u if alt else 0)
        else:  # "side": dirsek dışarı, el bel hizasında
            ex, ey = cx + side * (Tw / 2 + 8 * u), sh + 10 * u
            hx_, hy_ = cx + side * (Tw / 2 + 10 * u), sh + 20 * u + (2 * u if alt else 0)
        cv.part([("c", (sx, sy), (ex, ey), w * u)], sleeve or skin)
        cv.part([("c", (ex, ey), (hx_, hy_), w * .86 * u)], skin)
        hand(cv, hx_, hy_, skin, hs * u, claw, fist)
        hands.append((hx_, hy_))
    return hands


def head(cv, A, skin, eye, hair=None, mouth="teeth", brow=True, ears=True, wound=False, big_eye=1.0, sock=.27, eyes=True, wide=1.05):
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    if ears:
        for s in (-1, 1): cv.part([("e", (hx_ + s * R * .95 - R * .2, hy - R * .15, hx_ + s * R * .95 + R * .2, hy + R * .25))], skin, sh=.2)
    cv.part([("e", (hx_ - R * wide, hy - R, hx_ + R * wide, hy + R * .95))], skin, sh=.4)
    if wound:
        cv.flat([("e", (hx_ + R * .3, hy - R * .75, hx_ + R * .7, hy - R * .4))], (150, 40, 40))
        for i in range(3):
            x = hx_ - R * .7 + i * R * .16
            cv.flat([("l", [(x, hy + R * .1), (x + R * .08, hy + R * .32)], R * .05)], k(skin, .45))
    if hair:
        pts = [(hx_ - R * .95, hy - R * .25)]
        for i in range(8):
            a = math.pi * (1 - i / 7.0)
            rr = R * (1.12 if i % 2 else .9)
            pts.append((hx_ + math.cos(a) * rr * .98, hy - R * .1 - math.sin(a) * rr))
        pts.append((hx_ + R * .95, hy - R * .25)); pts.append((hx_ + R * .5, hy - R * .55)); pts.append((hx_ - R * .4, hy - R * .6))
        cv.part([("p", pts)], hair, sh=.3)
    if eyes:
        for s, sz in ((-1, 1.0), (1, .82 * big_eye)):
            ex, ey = hx_ + s * R * .4, hy - R * .02
            r = R * sock * sz
            cv.flat([("e", (ex - r * 1.15, ey - r, ex + r * 1.15, ey + r))], k(skin, .35))
            r2 = r * .72
            cv.glowp([("e", (ex - r2, ey - r2, ex + r2, ey + r2))], eye, 230)
            cv.flat([("e", (ex - r2 * .8, ey - r2 * .8, ex + r2 * .8, ey + r2 * .8))], mix(eye, (255, 255, 255), .35), layer="top")
            cv.flat([("e", (ex - r2 * .55, ey - r2 * .65, ex - r2 * .05, ey - r2 * .15))], (255, 255, 255), layer="top")
    if brow:
        for s in (-1, 1):
            cv.flat([("l", [(hx_ + s * R * .72, hy - R * .42), (hx_ + s * R * .14, hy - R * .26)], R * .11)], k(skin, .3))
    my = hy + R * .5
    if mouth == "teeth":
        pts = [(hx_ - R * .42, my - R * .08), (hx_ + R * .42, my - R * .12), (hx_ + R * .3, my + R * .2), (hx_ - R * .32, my + R * .18)]
        cv.flat([("p", pts)], (40, 14, 16))
        for i in range(4):
            x = hx_ - R * .3 + i * R * .2
            cv.flat([("p", [(x - R * .06, my - R * .09), (x + R * .06, my - R * .1), (x, my + R * .05)])], (238, 230, 200))
    elif mouth == "open":
        cv.flat([("e", (hx_ - R * .3, my - R * .16, hx_ + R * .3, my + R * .3))], (40, 14, 16))
    elif mouth == "line":
        cv.flat([("l", [(hx_ - R * .3, my), (hx_ - R * .1, my + R * .05), (hx_ + R * .12, my - R * .02), (hx_ + R * .3, my + R * .04)], R * .08)], k(skin, .3))
    return (hx_, hy, R)


# ---------------- Zombi türleri ----------------
def t_walker(cv, mp, f, H, F):
    skin, shirt, eye = hx(mp["skin"]), hx(mp["shirt"]), hx(mp["eye"])
    pants = k(mix(shirt, (70, 72, 86), .65), .75)
    A = rig(dict(F=F, H=H, tw=30, head=17, hoff=-1, tilt=.8), f)
    legs(cv, A, pants, k(pants, .9), (64, 52, 46))
    torso(cv, A, shirt)
    u = A["u"]; cx = A["cx"]
    cv.part([("e", (cx + 2 * u, A["sh"] + 8 * u, cx + 10 * u, A["sh"] + 17 * u))], skin, sh=.2, edge=.6)
    for i in range(3): cv.flat([("l", [(cx + 3.5 * u, A["sh"] + (10 + i * 2.4) * u), (cx + 8.5 * u, A["sh"] + (10.5 + i * 2.4) * u)], .9 * u)], k(skin, .55))
    arms(cv, A, skin, shirt)
    head(cv, A, skin, eye, hair=(58, 44, 38), wound=True)
    return A


def t_runner(cv, mp, f, H, F):
    skin, shirt, eye = hx("#d1a56a"), hx(mp["shirt"]), hx(mp["eye"])
    A = rig(dict(F=F, H=H, tw=25, head=16, leg=30, torso=26, hoff=1.5, tilt=1.2, bobk=1.8), f)
    u = A["u"]; cx = A["cx"]
    legs(cv, A, k(shirt, .55), skin, (235, 235, 240), w=8.5, spread=.3, stride=8)
    for side in (-1, 1):  # ayakkabı şeridi
        lift = 8 * u if (side == -1) == (f == 0) else 0
        x = cx + side * A["Tw"] * .3 + side * .6 * u
        cv.flat([("l", [(x - 4 * u, A["F"] - lift - 2.5 * u), (x + 4 * u, A["F"] - lift - 3.5 * u)], 1.3 * u)], (220, 60, 50))
    cv.part([("r", (cx - A["Tw"] * .42, A["hip"] - 5 * u, cx + A["Tw"] * .42, A["hip"] + 5 * u), 3 * u)], k(shirt, .55))
    torso(cv, A, shirt, wb=.78)
    cv.flat([("p", [(cx - 6 * u, A["sh"] - 1 * u), (cx + 6 * u, A["sh"] - 1 * u), (cx, A["sh"] + 7 * u)])], skin)
    arms(cv, A, skin, None, style=("pump", "pump"), w=6.5, hs=4)
    hd = head(cv, A, skin, eye, hair=(140, 60, 40), mouth="open")
    hx_, hy, R = hd
    cv.part([("r", (hx_ - R * 1.05, hy - R * .62, hx_ + R * 1.05, hy - R * .38), R * .1)], (210, 50, 45), sh=.2)
    cv.flat([("p", [(hx_ + R * 1.0, hy - R * .55), (hx_ + R * 1.55, hy - R * .3 + (R * .15 if f else 0)), (hx_ + R * 1.4, hy - R * .1), (hx_ + R * .95, hy - R * .4)])], (190, 40, 38))
    return A


def t_spitter(cv, mp, f, H, F):
    skin, shirt, eye = hx("#9bd05a"), hx(mp["shirt"]), hx(mp["eye"])
    A = rig(dict(F=F, H=H, tw=37, head=17, leg=22, torso=30, hdrop=3), f)
    u = A["u"]; cx = A["cx"]
    # sırttaki zehir kesesi
    sac = (200, 230, 80)
    cv.part([("e", (cx - 20 * u, A["sh"] - 22 * u, cx + 22 * u, A["sh"] + 8 * u))], sac, sh=.45)
    for i in range(4):
        a = i * 1.4
        cv.flat([("l", [(cx + math.cos(a) * 6 * u, A["sh"] - 8 * u + math.sin(a) * 5 * u), (cx + math.cos(a) * 16 * u, A["sh"] - 10 * u + math.sin(a) * 9 * u)], 1.1 * u)], (130, 160, 40))
    cv.glowp([("e", (cx - 8 * u, A["sh"] - 16 * u, cx + 4 * u, A["sh"] - 8 * u))], (210, 255, 90), 140)
    legs(cv, A, k(shirt, .6), skin, (70, 60, 40), w=11)
    torso(cv, A, shirt, belly=4, wb=.95)
    for (px, py, r) in ((-8, 12, 3), (9, 18, 2.4), (-2, 22, 2)):
        cv.part([("e", (cx + px * u - r * u, A["sh"] + py * u - r * u, cx + px * u + r * u, A["sh"] + py * u + r * u))], (190, 235, 90), sh=.3, edge=.5)
    arms(cv, A, skin, shirt, style=("hang", "side"), w=8, hs=4.5)
    # boğaz kesesi
    cv.part([("e", (A["hx"] - 12 * u, A["hy"] + 9 * u, A["hx"] + 12 * u, A["hy"] + 24 * u))], (180, 225, 80), sh=.4)
    hd = head(cv, A, skin, eye, mouth="open", brow=True)
    hx_, hy, R = hd
    for s in (-1, 1): cv.part([("e", (hx_ + s * R * .7 - R * .3, hy + R * .15, hx_ + s * R * .7 + R * .3, hy + R * .6))], k(skin, 1.08), sh=.2, edge=.4)
    dl = 6 * u if f else 3 * u
    cv.glowp([("c", (hx_, hy + R * .6), (hx_ + 1 * u, hy + R * .6 + dl + 6 * u), 3 * u)], (190, 255, 80), 255)
    cv.flat([("c", (hx_, hy + R * .6), (hx_ + 1 * u, hy + R * .6 + dl + 6 * u), 2 * u)], (200, 255, 110), layer="top")
    return A


def t_armored(cv, mp, f, H, F):
    skin, shirt, eye = hx("#93a58a"), hx(mp["shirt"]), hx(mp["eye"])
    steel, dark = (150, 162, 176), (86, 94, 108)
    A = rig(dict(F=F, H=H, tw=34, head=17, leg=26, torso=30), f)
    u = A["u"]; cx = A["cx"]
    legs(cv, A, k(shirt, .55), steel, (70, 74, 84), w=11)
    torso(cv, A, shirt, torn=True)
    # göğüs zırhı
    sh = A["sh"]
    cv.part([("p", [(cx - 13 * u, sh + 1 * u), (cx + 13 * u, sh + 1 * u), (cx + 11 * u, sh + 20 * u), (cx, sh + 25 * u), (cx - 11 * u, sh + 20 * u)])], steel, sh=.45)
    cv.flat([("l", [(cx, sh + 3 * u), (cx, sh + 22 * u)], 1.2 * u)], k(steel, 1.2))
    for (px, py) in ((-9, 4), (9, 4), (-8, 17), (8, 17)):
        cv.flat([("e", (cx + px * u - 1.2 * u, sh + py * u - 1.2 * u, cx + px * u + 1.2 * u, sh + py * u + 1.2 * u))], (220, 225, 230))
    cv.part([("r", (cx - A["Tw"] * .42, A["hip"] - 4 * u, cx + A["Tw"] * .42, A["hip"] + 1 * u), 1.5 * u)], (90, 60, 40), sh=.2)
    hands = arms(cv, A, skin, dark, style=("reach", "reach"), w=9, hs=5.5, fist=True)
    for (hx_, hy_) in hands:
        cv.part([("r", (hx_ - 5.5 * u, hy_ - 3 * u, hx_ + 5.5 * u, hy_ + 6 * u), 2 * u)], steel, sh=.4)
    for side in (-1, 1):  # omuzluk
        x = cx + side * (A["Tw"] / 2 - 1 * u)
        cv.part([("ch", (x - 9 * u, sh - 6 * u, x + 9 * u, sh + 10 * u), 180, 360)], steel, sh=.45)
        cv.part([("ch", (x - 7 * u, sh - 1 * u, x + 7 * u, sh + 9 * u), 180, 360)], k(steel, .85), sh=.3, edge=.5)
    hd = head(cv, A, skin, eye, mouth="teeth", brow=False, ears=False)
    hx_, hy, R = hd
    # miğfer: kubbe + göz yarığı
    cv.part([("pie", (hx_ - R * 1.15, hy - R * 1.2, hx_ + R * 1.15, hy + R * .9), 180, 360), ("r", (hx_ - R * 1.15, hy - R * .3, hx_ + R * 1.15, hy + R * .2), R * .1)], steel, sh=.5)
    cv.flat([("r", (hx_ - R * .85, hy - R * .18, hx_ + R * .85, hy + R * .08), R * .08)], (25, 22, 28))
    for s in (-1, 1):
        cv.glowp([("e", (hx_ + s * R * .4 - R * .22, hy - R * .17, hx_ + s * R * .4 + R * .22, hy + R * .07))], eye, 255)
        cv.flat([("e", (hx_ + s * R * .4 - R * .12, hy - R * .12, hx_ + s * R * .4 + R * .12, hy + R * .03))], mix(eye, (255, 255, 255), .5), layer="top")
    cv.part([("p", [(hx_ - R * .12, hy - R * 1.2), (hx_ + R * .12, hy - R * 1.2), (hx_ + R * .1, hy + R * .3), (hx_ - R * .1, hy + R * .3)])], k(steel, 1.1), sh=.2, edge=.5)
    cv.part([("p", [(hx_ - R * .1, hy - R * 1.15), (hx_, hy - R * 1.7 - (R * .1 if f else 0)), (hx_ + R * .1, hy - R * 1.15)])], (200, 60, 50), sh=.2)
    return A


def t_splitter(cv, mp, f, H, F):
    skin, shirt = hx("#b57fcf"), hx(mp["shirt"])
    eye = (255, 140, 240)
    A = rig(dict(F=F, H=H, tw=33, head=18, tilt=1), f)
    u = A["u"]; cx = A["cx"]
    legs(cv, A, k(mix(shirt, skin, .4), .6), skin, (70, 50, 70))
    pts = torso(cv, A, mix(shirt, skin, .35))
    arms(cv, A, skin, mix(shirt, skin, .35))
    hd = head(cv, A, skin, eye, hair=None, mouth="teeth")
    hx_, hy, R = hd
    # gövdeden kafaya uzanan parlayan çatlak
    crack = [(hx_ + R * .05, hy - R * 1.0), (hx_ - R * .12, hy - R * .55), (hx_ + R * .1, hy - R * .1), (hx_ - R * .1, hy + R * .4), (hx_ + R * .05, hy + R * .95),
             (cx - 2 * u, A["sh"] + 6 * u), (cx + 2 * u, A["sh"] + 13 * u), (cx - 2 * u, A["sh"] + 20 * u), (cx + 1 * u, A["hip"])]
    cv.glowp([("l", crack, 3.5 * u)], (255, 110, 230), 255)
    cv.flat([("l", crack, 1.4 * u)], (255, 230, 250), layer="top")
    for (px, py, r) in ((-11, 10, 3.2), (12, 16, 2.6), (-6, 24, 2.2), (8, 4, 2)):
        cv.part([("e", (cx + px * u - r * u, A["sh"] + py * u - r * u, cx + px * u + r * u, A["sh"] + py * u + r * u))], (220, 150, 240), sh=.3, edge=.5)
    return A


def t_brute(cv, mp, f, H, F):
    skin, shirt, eye = hx("#7a9a5a"), hx(mp["shirt"]), hx(mp["eye"])
    A = rig(dict(F=F, H=H, tw=48, head=12, leg=21, torso=34, hdrop=7, neck=.3), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    legs(cv, A, k(shirt, .5), skin, (60, 48, 40), w=13, spread=.26, stride=3)
    cv.part([("r", (cx - A["Tw"] * .36, A["hip"] - 6 * u, cx + A["Tw"] * .36, A["hip"] + 6 * u), 3 * u)], k(shirt, .5))
    torso(cv, A, skin, torn=False, wb=.7)
    # göğüs ve karın kasları, yaralar
    for s in (-1, 1):
        cv.part([("e", (cx + s * 2 * u - (13 * u if s < 0 else 0), sh + 3 * u, cx + s * 2 * u + (13 * u if s > 0 else 0), sh + 15 * u))], k(skin, 1.05), sh=.3, edge=.6)
    cv.flat([("l", [(cx - 10 * u, sh + 18 * u), (cx + 6 * u, sh + 27 * u)], 1.3 * u)], (140, 50, 45))
    for i in range(4):
        x = cx - 8 * u + i * 4.5 * u; y = sh + 19 * u + i * 2.4 * u
        cv.flat([("l", [(x - 1.5 * u, y - 2 * u), (x + 1.5 * u, y + 2 * u)], .9 * u)], (200, 190, 170))
    cv.part([("r", (cx - A["Tw"] * .37, A["hip"] - 7 * u, cx + A["Tw"] * .37, A["hip"] - 3 * u), 1.5 * u)], (100, 70, 45), sh=.2)
    hands = arms(cv, A, skin, None, style=("hang", "hang"), w=15, hs=9, fist=True)
    for side in (-1, 1):  # kemik dikenli omuzluk
        x = cx + side * (A["Tw"] / 2 - 2 * u)
        cv.part([("ch", (x - 11 * u, sh - 7 * u, x + 11 * u, sh + 11 * u), 180, 360)], (110, 80, 60), sh=.4)
        for j in (-1, 0, 1):
            bx = x + j * 6 * u
            cv.part([("p", [(bx - 2.2 * u, sh - 2 * u), (bx + side * 1.5 * u, sh - 11 * u - (2 * u if j == 0 else 0)), (bx + 2.2 * u, sh - 2 * u)])], (232, 222, 196), sh=.3, edge=.5)
    hd = head(cv, A, skin, eye, mouth="teeth", ears=False, sock=.3)
    hx_, hy, R = hd
    cv.part([("r", (hx_ - R * .75, hy + R * .3, hx_ + R * .75, hy + R * .95), R * .2)], (130, 135, 140), sh=.4)
    for i in range(4):
        x = hx_ - R * .5 + i * R * .33
        cv.flat([("l", [(x, hy + R * .35), (x, hy + R * .9)], R * .07)], (80, 84, 90))
    return A


def t_wraith(cv, mp, f, H, F):
    skin, eye = hx("#9fd6e6"), (140, 235, 255)
    robe = k(mix(hx(mp["shirt"]), (40, 52, 90), .7), .8)
    float_y = F - (10 + (3 if f else 0)) * H / 100.0
    A = rig(dict(F=float_y, H=H, tw=32, head=17, leg=6, torso=36, bobk=0), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    cv.backp([("e", (cx - 30 * u, sh - 26 * u, cx + 30 * u, F))], (110, 220, 255), 120)
    # cüppe: yukarıda dar, aşağıda yırtık saçaklar
    pts = [(cx - 15 * u, sh), (cx + 15 * u, sh), (cx + 24 * u, float_y - 4 * u)]
    n = 9
    for i in range(n + 1):
        x = cx + 24 * u - 48 * u * i / n
        y = float_y + (8 * u if i % 2 == 0 else -2 * u) + (2 * u * math.sin(i + f * 2))
        pts.append((x, y))
    pts.append((cx - 24 * u, float_y - 4 * u))
    cv.part([("p", pts)], robe, sh=.45, a=235)
    cv.flat([("p", [(cx - 4 * u, sh + 4 * u), (cx + 4 * u, sh + 4 * u), (cx + 2 * u, float_y), (cx - 2 * u, float_y)])], k(robe, .7), a=200)
    hands = []
    for side in (-1, 1):  # uzun kollu, kemikli eller öne
        alt = (side == 1) == (f == 0)
        sx, sy = cx + side * 13 * u, sh + 5 * u
        hx_, hy_ = cx + side * 25 * u, sh + 2 * u - (4 * u if alt else 0)
        cv.part([("p", [(sx - 5 * u, sy - 3 * u), (sx + 5 * u, sy - 3 * u), (hx_ + side * 4 * u, hy_ + 5 * u), (hx_ - side * 2 * u, hy_ + 8 * u)])], k(robe, .9), sh=.3)
        for dx in (-1.6, 0, 1.6):
            cv.flat([("l", [(hx_, hy_ + 2 * u), (hx_ + dx * u, hy_ - 5 * u), (hx_ + dx * 1.4 * u, hy_ - 8 * u)], 1.2 * u)], (225, 240, 245))
        hands.append((hx_, hy_))
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    # başlık ve karanlık yüz
    cv.part([("p", [(hx_ - R * 1.3, hy + R * 1.1), (hx_ - R * 1.2, hy - R * .3), (hx_ - R * .4, hy - R * 1.25), (hx_ + R * .2, hy - R * 1.55 - (R * .1 if f else 0)), (hx_ + R * .9, hy - R * .9),
                      (hx_ + R * 1.25, hy - R * .1), (hx_ + R * 1.3, hy + R * 1.1)])], robe, sh=.45)
    cv.flat([("e", (hx_ - R * .82, hy - R * .7, hx_ + R * .82, hy + R * .85))], (14, 16, 30))
    for s in (-1, 1):
        ex, ey = hx_ + s * R * .36, hy - R * .02
        cv.glowp([("e", (ex - R * .26, ey - R * .17, ex + R * .26, ey + R * .17))], eye, 255)
        cv.flat([("e", (ex - R * .15, ey - R * .09, ex + R * .15, ey + R * .09))], (235, 252, 255), layer="top")
    cv.glowp([("e", (hx_ - R * .2, hy + R * .3, hx_ + R * .2, hy + R * .52))], eye, 120)
    return A


def t_giant(cv, mp, f, H, F):
    skin, eye = hx("#8a8f6a"), hx(mp["eye"])
    cloth = (110, 78, 50)
    A = rig(dict(F=F, H=H, tw=44, head=12, leg=23, torso=34, hdrop=5, neck=.4, bobk=.8), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    # kalkık sopa (arkada)
    up = f == 0
    ch_x, ch_y = cx + (A["Tw"] / 2 + 8 * u), sh + (2 * u if up else 10 * u)
    tip = (ch_x + 6 * u, sh - 34 * u) if up else (ch_x + 22 * u, sh - 20 * u)
    cv.part([("c", (ch_x, ch_y), tip, 5 * u)], (120, 84, 50), sh=.3)
    cv.part([("e", (tip[0] - 8 * u, tip[1] - 8 * u, tip[0] + 8 * u, tip[1] + 8 * u))], (130, 92, 56), sh=.45)
    for a in range(5):
        aa = a * 1.25
        bx, by = tip[0] + math.cos(aa) * 8 * u, tip[1] + math.sin(aa) * 8 * u
        cv.part([("p", [(bx - 1.6 * u, by), (bx + math.cos(aa) * 4 * u, by + math.sin(aa) * 4 * u), (bx + 1.6 * u, by)])], (220, 214, 190), sh=.2, edge=.4)
    legs(cv, A, skin, skin, (90, 70, 50), w=14, spread=.24, stride=3)
    torso(cv, A, skin, torn=False, belly=6, wb=.8)
    cv.part([("e", (cx - 15 * u, sh + 12 * u, cx + 15 * u, A["hip"] + 2 * u))], k(skin, 1.07), sh=.35, edge=.6)
    cv.flat([("e", (cx - 1 * u, sh + 22 * u, cx + 1 * u, sh + 24 * u))], k(skin, .45))
    # peştamal ve kemik kolye
    cv.part([("p", [(cx - A["Tw"] * .4, A["hip"] - 5 * u), (cx + A["Tw"] * .4, A["hip"] - 5 * u), (cx + 8 * u, A["hip"] + 12 * u), (cx - 8 * u, A["hip"] + 12 * u)])], cloth, sh=.3)
    for i in range(7):
        a = math.pi * (.15 + .7 * i / 6)
        bx, by = cx + math.cos(a) * 12 * u, sh + 1 * u + math.sin(a) * 6 * u
        cv.part([("e", (bx - 1.6 * u, by - 2.6 * u, bx + 1.6 * u, by + 2.6 * u))], (230, 224, 200), sh=.2, edge=.4)
    arms(cv, A, skin, None, style=("hang", "up" if up else "side"), w=15, hs=8, fist=True)
    hd = head(cv, A, skin, eye, mouth="line", ears=False, sock=.3)
    hx_, hy, R = hd
    for s in (-1, 1):  # boynuzlar ve dişler
        cv.part([("p", [(hx_ + s * R * .55, hy - R * .7), (hx_ + s * R * 1.6, hy - R * 1.3), (hx_ + s * R * 1.5, hy - R * 2.1), (hx_ + s * R * 1.25, hy - R * 1.4), (hx_ + s * R * .8, hy - R * .3)])], (225, 215, 185), sh=.4)
        cv.part([("p", [(hx_ + s * R * .35, hy + R * .55), (hx_ + s * R * .45, hy + R * .05), (hx_ + s * R * .6, hy + R * .55)])], (240, 235, 215), sh=.2, edge=.4)
    return A


def bandages(cv, x0, y0, x1, y1, col, n, u, ang=.35):
    for i in range(n):
        y = y0 + (y1 - y0) * (i + .5) / n
        cv.flat([("l", [(x0, y - (x1 - x0) * ang * .1), (x1, y + (x1 - x0) * ang * .1)], .8 * u)], k(col, .62), 255)


def t_mummy(cv, mp, f, H, F):
    band = hx("#d8c9a0"); eye = (255, 210, 90)
    A = rig(dict(F=F, H=H, tw=30, head=17, tilt=.6), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    legs(cv, A, band, band, k(band, .8), w=10)
    for side in (-1, 1):
        x = cx + side * A["Tw"] * .22
        bandages(cv, x - 5 * u, A["hip"], x + 5 * u, A["F"] - 4 * u, band, 5, u)
    torso(cv, A, band, torn=False)
    bandages(cv, cx - A["Tw"] / 2, sh + 1 * u, cx + A["Tw"] / 2, A["hip"], band, 8, u)
    cv.part([("p", [(cx, sh + 9 * u), (cx + 4 * u, sh + 13 * u), (cx, sh + 17 * u), (cx - 4 * u, sh + 13 * u)])], (230, 180, 60), sh=.4, edge=.6)
    cv.glowp([("e", (cx - 1.5 * u, sh + 11.5 * u, cx + 1.5 * u, sh + 14.5 * u))], (60, 220, 200), 255)
    hands = arms(cv, A, band, None, w=8, claw=False, hs=4.5)
    hx2, hy2 = hands[1]
    cv.part([("l", [(hx2, hy2 + 2 * u), (hx2 + 5 * u, hy2 + 12 * u), (hx2 + 2 * u, hy2 + 22 * u + (2 * u if f else 0))], 2.4 * u)], k(band, .95), sh=.2, edge=.5)
    hd = head(cv, A, band, eye, mouth=None, brow=False, ears=False, eyes=False)
    hx_, hy, R = hd
    bandages(cv, hx_ - R, hy - R * .8, hx_ + R, hy + R * .8, band, 6, u, ang=.5)
    cv.flat([("p", [(hx_ - R * .9, hy - R * .25), (hx_ + R * .9, hy - R * .35), (hx_ + R * .85, hy + R * .1), (hx_ - R * .85, hy + R * .15)])], (30, 22, 18))
    ex, ey = hx_ + R * .32, hy - R * .1
    cv.glowp([("e", (ex - R * .28, ey - R * .18, ex + R * .28, ey + R * .18))], eye, 255)
    cv.flat([("e", (ex - R * .14, ey - R * .09, ex + R * .14, ey + R * .09))], (255, 245, 210), layer="top")
    cv.glowp([("e", (hx_ - R * .5, ey - R * .08, hx_ - R * .25, ey + R * .08))], eye, 150)
    return A


def t_frost(cv, mp, f, H, F):
    skin, eye = hx("#a9dcf0"), (230, 250, 255)
    shirt = mix(hx(mp["shirt"]), (220, 240, 255), .45)
    ice = (200, 240, 255)
    A = rig(dict(F=F, H=H, tw=31, head=17, tilt=.7), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    legs(cv, A, k(shirt, .7), skin, (90, 110, 130))
    torso(cv, A, shirt)
    for side in (-1, 1):  # omuzda buz kristalleri
        x = cx + side * (A["Tw"] / 2 - 3 * u)
        for j, (dx, hh) in enumerate(((-3, 12), (2, 17), (6, 10))):
            bx = x + side * dx * u
            cv.part([("p", [(bx - 2.4 * u, sh + 1 * u), (bx + side * 1.5 * u, sh - hh * u), (bx + 2.4 * u, sh + 1 * u)])], ice, sh=.45, edge=.6)
        cv.glowp([("e", (x - 6 * u, sh - 12 * u, x + 6 * u, sh))], (160, 230, 255), 110)
    hands = arms(cv, A, skin, shirt)
    for (hx_, hy_) in hands:
        for j in range(3):
            cv.part([("p", [(hx_ - 4 * u + j * 3 * u, hy_ + 3 * u), (hx_ - 3 * u + j * 3 * u, hy_ + 10 * u + j % 2 * 3 * u), (hx_ - 2 * u + j * 3 * u, hy_ + 3 * u)])], ice, sh=.2, edge=.4)
    hd = head(cv, A, skin, eye, hair=None, mouth="teeth")
    hx_, hy, R = hd
    for j, (dx, hh) in enumerate(((-.6, .7), (-.2, 1.1), (.25, .9), (.65, .6))):
        bx = hx_ + dx * R
        cv.part([("p", [(bx - R * .16, hy - R * .8), (bx + dx * R * .2, hy - R * (1 + hh)), (bx + R * .16, hy - R * .8)])], ice, sh=.4, edge=.5)
    cv.glowp([("e", (hx_ - R * .5, hy + R * .75 + (R * .1 if f else 0), hx_ + R * .5, hy + R * 1.1 + (R * .25 if f else 0)))], (230, 250, 255), 130)
    return A


def t_ember(cv, mp, f, H, F):
    skin, eye = hx("#5a3a30"), (255, 214, 90)
    shirt = k(hx(mp["shirt"]), .45)
    lava = (255, 130, 40)
    A = rig(dict(F=F, H=H, tw=31, head=17, tilt=.8), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    legs(cv, A, k(skin, .9), skin, (40, 28, 24))
    torso(cv, A, shirt, wb=.8)
    cv.part([("e", (cx - 9 * u, sh + 4 * u, cx + 9 * u, sh + 20 * u))], skin, sh=.3, edge=.6)
    cracks = [[(cx - 6 * u, sh + 6 * u), (cx - 1 * u, sh + 11 * u), (cx - 4 * u, sh + 17 * u)], [(cx + 5 * u, sh + 5 * u), (cx + 2 * u, sh + 12 * u), (cx + 6 * u, sh + 18 * u)],
              [(cx - 1 * u, sh + 11 * u), (cx + 2 * u, sh + 12 * u)]]
    for c in cracks:
        cv.glowp([("l", c, 2.6 * u)], lava, 255); cv.flat([("l", c, 1 * u)], (255, 230, 150), layer="top")
    hands = arms(cv, A, skin, shirt)
    for (hx_, hy_) in hands:
        cv.glowp([("e", (hx_ - 4 * u, hy_ - 4 * u, hx_ + 4 * u, hy_ + 4 * u))], lava, 170)
    hd = head(cv, A, skin, eye, hair=None, mouth="teeth")
    hx_, hy, R = hd
    for c in ([(hx_ - R * .6, hy - R * .7), (hx_ - R * .3, hy - R * .4), (hx_ - R * .5, hy - R * .1)], [(hx_ + R * .5, hy + R * .2), (hx_ + R * .75, hy + R * .55)]):
        cv.glowp([("l", c, R * .14)], lava, 255); cv.flat([("l", c, R * .05)], (255, 230, 150), layer="top")
    # alev saç
    fl = [(hx_ - R * .9, hy - R * .5)]
    for i in range(7):
        a = math.pi * (1 - i / 6.0)
        rr = R * (1.9 if i % 2 else 1.15) + (R * .25 if (i + f) % 3 == 0 else 0)
        fl.append((hx_ + math.cos(a) * R * .95, hy - R * .55 - math.sin(a) * (rr - R * .45)))
    fl.append((hx_ + R * .9, hy - R * .5))
    cv.backp([("p", fl)], (255, 120, 30), 230)
    cv.part([("p", fl)], (255, 125, 35), sh=.3, edge=None)
    inner = [(x * .6 + hx_ * .4, y * .7 + (hy - R * .5) * .3) for x, y in fl]
    cv.flat([("p", inner)], (255, 220, 110))
    return A


def t_toxic(cv, mp, f, H, F):
    skin = hx("#8fd04a"); suit = (214, 190, 58); goo = (160, 255, 70)
    A = rig(dict(F=F, H=H, tw=33, head=17, tilt=.6), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    # sırtta zehir tüpü
    cv.part([("r", (cx - 7 * u, sh - 16 * u, cx + 7 * u, sh + 8 * u), 4 * u)], (90, 96, 100), sh=.4)
    cv.glowp([("r", (cx - 4 * u, sh - 13 * u, cx + 4 * u, sh + 4 * u), 3 * u)], goo, 230)
    cv.flat([("r", (cx - 2.5 * u, sh - 11 * u, cx + 2.5 * u, sh + 2 * u), 2 * u)], (220, 255, 160), layer="top")
    legs(cv, A, suit, suit, (60, 60, 64), w=11)
    torso(cv, A, suit)
    cv.part([("e", (cx + 3 * u, sh + 8 * u, cx + 11 * u, sh + 16 * u))], skin, sh=.2, edge=.6)
    cv.part([("r", (cx - A["Tw"] * .42, A["hip"] - 5 * u, cx + A["Tw"] * .42, A["hip"] - 1 * u), 1.5 * u)], (60, 60, 64), sh=.2)
    cv.flat([("p", [(cx - 7 * u, sh + 6 * u), (cx - 1 * u, sh + 6 * u), (cx - 4 * u, sh + 11 * u)])], (30, 30, 30))
    cv.flat([("p", [(cx - 5.5 * u, sh + 7 * u), (cx - 2.5 * u, sh + 7 * u), (cx - 4 * u, sh + 9.5 * u)])], (230, 210, 60))
    arms(cv, A, skin, suit)
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    # başlık + gaz maskesi
    cv.part([("e", (hx_ - R * 1.12, hy - R * 1.05, hx_ + R * 1.12, hy + R))], suit, sh=.45)
    cv.part([("e", (hx_ - R * .85, hy - R * .7, hx_ + R * .85, hy + R * .8))], (64, 68, 72), sh=.4)
    for s in (-1, 1):
        ex, ey = hx_ + s * R * .4, hy - R * .1
        cv.part([("e", (ex - R * .33, ey - R * .33, ex + R * .33, ey + R * .33))], (40, 42, 46), sh=.2)
        cv.glowp([("e", (ex - R * .25, ey - R * .25, ex + R * .25, ey + R * .25))], goo, 255)
        cv.flat([("e", (ex - R * .18, ey - R * .18, ex + R * .18, ey + R * .18))], (200, 255, 150), layer="top")
        cv.flat([("e", (ex - R * .14, ey - R * .16, ex - R * .02, ey - R * .04))], (255, 255, 255), layer="top")
    cv.part([("e", (hx_ - R * .32, hy + R * .3, hx_ + R * .32, hy + R * .95))], (80, 84, 90), sh=.4)
    for i in range(3):
        cv.flat([("l", [(hx_ - R * .2, hy + R * (.45 + i * .16)), (hx_ + R * .2, hy + R * (.45 + i * .16))], R * .05)], (40, 42, 46))
    dl = 4 * u if f else 0
    cv.glowp([("c", (hx_ + R * .25, hy + R * .95), (hx_ + R * .3, hy + R * 1.1 + dl + 3 * u), 2.4 * u)], goo, 255)
    return A


TYPES = dict(walker=t_walker, runner=t_runner, spitter=t_spitter, armored=t_armored, splitter=t_splitter, brute=t_brute, wraith=t_wraith,
             giant=t_giant, mummy=t_mummy, frost=t_frost, ember=t_ember, toxic=t_toxic)
HEIGHT = dict(walker=104, runner=98, spitter=100, armored=110, splitter=106, brute=150, wraith=112, giant=184, mummy=106, frost=106, ember=104, toxic=104)
ELITE_H = dict(walker=150, runner=146, spitter=148, armored=158, splitter=152, brute=196, wraith=160, giant=206)


def elite_dress(cv, A, tid):
    hx_, hy, R, u = A["hx"], A["hy"], A["R"], A["u"]
    gold = (240, 196, 60)
    top = hy - R * (1.25 if tid in ("armored",) else 1.0)
    pts = [(hx_ - R * .85, top + R * .25)]
    for i in range(5):
        x = hx_ - R * .85 + R * 1.7 * i / 4
        pts += [(x, top - R * (.75 if i % 2 == 0 else .45))]
    pts += [(hx_ + R * .85, top + R * .25)]
    cv.part([("p", pts), ("r", (hx_ - R * .88, top, hx_ + R * .88, top + R * .3), R * .06)], gold, sh=.45)
    for i in (0, 2, 4):
        x = hx_ - R * .85 + R * 1.7 * i / 4
        cv.glowp([("e", (x - R * .12, top - R * .85, x + R * .12, top - R * .62))], (255, 80, 60), 255)
    cv.backp([("e", (A["cx"] - A["Tw"] * 1.1, A["sh"] - R * 2, A["cx"] + A["Tw"] * 1.1, A["F"] + 4 * u))], (255, 90, 50), 110)


def render_enemy(args):
    mapi, tid, f, elite = args
    maps = load_maps(); mp = maps[mapi]
    cv = Cv(256)
    if elite:
        A = TYPES[tid](cv, mp, f, ELITE_H[tid], 220)
        elite_dress(cv, A, tid)
        return (args, cv.finish(ow=2.6))
    TYPES[tid](cv, mp, f, HEIGHT[tid], 200)
    return (args, cv.finish())


# ---------------- Patronlar (hücre 400, ayak y=340) ----------------
def b_hat(cv, f):
    skin, eye = hx("#8dbd80"), (255, 230, 90)
    suit, shirt = (40, 38, 48), (230, 228, 220)
    A = rig(dict(F=340, H=250, tw=34, head=17, tilt=.6, cx=200), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    legs(cv, A, suit, suit, (20, 18, 22), w=9.5)
    # frak kuyrukları
    for s in (-1, 1): cv.part([("p", [(cx + s * 4 * u, A["hip"] - 4 * u), (cx + s * 16 * u, A["hip"] - 2 * u), (cx + s * 15 * u, A["hip"] + 16 * u), (cx + s * 8 * u, A["hip"] + 12 * u)])], suit, sh=.35)
    torso(cv, A, suit, torn=False)
    cv.part([("p", [(cx - 6 * u, sh - 1 * u), (cx + 6 * u, sh - 1 * u), (cx + 3 * u, A["hip"] - 2 * u), (cx - 3 * u, A["hip"] - 2 * u)])], shirt, sh=.2, edge=.5)
    cv.part([("p", [(cx - 2 * u, sh + 1 * u), (cx + 2 * u, sh + 1 * u), (cx + 3 * u, sh + 16 * u), (cx, sh + 19 * u), (cx - 3 * u, sh + 16 * u)])], (200, 40, 50), sh=.3)
    for s in (-1, 1): cv.part([("p", [(cx + s * 6 * u, sh - 1 * u), (cx + s * 12 * u, sh + 2 * u), (cx + s * 5 * u, sh + 12 * u)])], k(suit, 1.4), sh=.2, edge=.5)
    hands = arms(cv, A, skin, suit, style=("side", "hold"), w=8)
    hx2, hy2 = hands[0]
    cv.part([("c", (hx2, hy2), (hx2 - 3 * u, A["F"] - 2 * u), 3 * u)], (60, 40, 30), sh=.2)
    cv.part([("e", (hx2 - 4 * u, hy2 - 4 * u, hx2 + 4 * u, hy2 + 4 * u))], (230, 190, 70), sh=.4)
    hd = head(cv, A, skin, eye, mouth="teeth", wound=True)
    hx_, hy, R = hd
    # monokl
    cv.flat([("e", (hx_ + R * .4 - R * .36, hy - R * .38, hx_ + R * .4 + R * .36, hy + R * .34))], (230, 190, 70))
    cv.flat([("e", (hx_ + R * .4 - R * .28, hy - R * .3, hx_ + R * .4 + R * .28, hy + R * .26))], (200, 240, 255), a=90, layer="top")
    cv.flat([("l", [(hx_ + R * .75, hy + R * .1), (hx_ + R * .9, hy + R * .9)], R * .05)], (230, 190, 70))
    # silindir şapka
    tilt = R * .1 if f else 0
    cv.part([("e", (hx_ - R * 1.35, hy - R * .95, hx_ + R * 1.35, hy - R * .55))], (30, 28, 36), sh=.3)
    cv.part([("p", [(hx_ - R * .85, hy - R * .78), (hx_ - R * .9 + tilt, hy - R * 2.6), (hx_ + R * .9 + tilt, hy - R * 2.6), (hx_ + R * .85, hy - R * .78)])], (36, 34, 44), sh=.45)
    cv.part([("p", [(hx_ - R * .86, hy - R * 1.15), (hx_ + R * .86, hy - R * 1.15), (hx_ + R * .87, hy - R * 1.45), (hx_ - R * .87, hy - R * 1.45)])], (170, 40, 50), sh=.2)
    cv.part([("e", (hx_ + R * .4, hy - R * 1.6, hx_ + R * .8, hy - R * 1.2))], (90, 200, 120), sh=.3)


def b_knight_armor(cv, f):  # Zırhlı Dev
    steel, dark, skin = (150, 160, 172), (90, 98, 110), hx("#93a58a")
    A = rig(dict(F=340, H=290, tw=46, head=14, leg=25, torso=33, hdrop=4, neck=.45, cx=200, bobk=.8), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    legs(cv, A, dark, steel, (70, 74, 84), w=14, spread=.25, stride=3)
    torso(cv, A, steel, torn=False, wb=.85)
    cv.part([("p", [(cx - 16 * u, sh + 2 * u), (cx + 16 * u, sh + 2 * u), (cx + 12 * u, sh + 26 * u), (cx, sh + 31 * u), (cx - 12 * u, sh + 26 * u)])], k(steel, 1.05), sh=.5)
    for i in range(3): cv.flat([("l", [(cx - 12 * u, sh + (9 + i * 6) * u), (cx + 12 * u, sh + (9 + i * 6) * u)], 1 * u)], k(steel, .7))
    cv.part([("r", (cx - A["Tw"] * .44, A["hip"] - 5 * u, cx + A["Tw"] * .44, A["hip"] + 1 * u), 2 * u)], (110, 70, 45), sh=.2)
    cv.part([("e", (cx - 4 * u, A["hip"] - 5 * u, cx + 4 * u, A["hip"] + 1 * u))], (230, 190, 70), sh=.3)
    hands = arms(cv, A, steel, dark, style=("side", "side"), w=13, hs=7, fist=True)
    # kalkan (sol) ve gürz (sağ)
    lx, ly = hands[0]
    cv.part([("p", [(lx - 16 * u, ly - 22 * u), (lx + 12 * u, ly - 22 * u), (lx + 12 * u, ly + 6 * u), (lx - 2 * u, ly + 20 * u), (lx - 16 * u, ly + 6 * u)])], (120, 60, 50), sh=.45)
    cv.part([("p", [(lx - 12 * u, ly - 18 * u), (lx + 8 * u, ly - 18 * u), (lx + 8 * u, ly + 4 * u), (lx - 2 * u, ly + 15 * u), (lx - 12 * u, ly + 4 * u)])], (170, 80, 60), sh=.4, edge=.6)
    cv.part([("e", (lx - 6 * u, ly - 8 * u, lx + 2 * u, ly))], (230, 190, 70), sh=.4)
    rx, ry = hands[1]
    up = f == 0
    tip = (rx + 10 * u, ry - 30 * u) if up else (rx + 20 * u, ry - 22 * u)
    cv.part([("c", (rx, ry), tip, 3.5 * u)], (90, 66, 44), sh=.2)
    cv.part([("e", (tip[0] - 8 * u, tip[1] - 8 * u, tip[0] + 8 * u, tip[1] + 8 * u))], steel, sh=.5)
    for a in range(6):
        aa = a * math.pi / 3
        bx, by = tip[0] + math.cos(aa) * 8 * u, tip[1] + math.sin(aa) * 8 * u
        cv.part([("p", [(bx - 2 * u, by), (bx + math.cos(aa) * 5 * u, by + math.sin(aa) * 5 * u), (bx + 2 * u, by)])], k(steel, 1.15), sh=.2, edge=.4)
    for side in (-1, 1):
        x = cx + side * (A["Tw"] / 2 - 1 * u)
        cv.part([("ch", (x - 12 * u, sh - 8 * u, x + 12 * u, sh + 12 * u), 180, 360)], steel, sh=.5)
        cv.part([("ch", (x - 9 * u, sh - 2 * u, x + 9 * u, sh + 11 * u), 180, 360)], k(steel, .85), sh=.3, edge=.5)
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    cv.part([("r", (hx_ - R * 1.05, hy - R * 1.15, hx_ + R * 1.05, hy + R * 1.0), R * .5)], steel, sh=.5)
    cv.flat([("r", (hx_ - R * .8, hy - R * .2, hx_ + R * .8, hy + R * .05), R * .05), ("r", (hx_ - R * .1, hy - R * .2, hx_ + R * .1, hy + R * .7), R * .05)], (20, 20, 26))
    for s in (-1, 1):
        cv.glowp([("e", (hx_ + s * R * .45 - R * .2, hy - R * .17, hx_ + s * R * .45 + R * .2, hy + R * .03))], (255, 90, 60), 255)
    for i in range(4): cv.flat([("e", (hx_ + R * (.3 + (i % 2) * .2) - R * .05, hy + R * (.25 + i * .12), hx_ + R * (.3 + (i % 2) * .2) + R * .05, hy + R * (.35 + i * .12)))], (30, 30, 36))
    cv.part([("p", [(hx_ - R * .2, hy - R * 1.1), (hx_ + R * .2, hy - R * 1.1), (hx_ + R * .5, hy - R * 2.0 - (R * .1 if f else 0)), (hx_ - R * .5, hy - R * 1.95)])], (200, 50, 45), sh=.3)


def b_queen(cv, f):
    skin, eye = hx("#a46fd0"), (150, 255, 90)
    gown, gown2 = (90, 40, 120), (140, 70, 170)
    A = rig(dict(F=340, H=275, tw=28, head=17, leg=6, torso=30, cx=200), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    # arkaya dökülen saç
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    cv.part([("p", [(hx_ - R * 1.2, hy - R * .6), (hx_ + R * 1.2, hy - R * .6), (hx_ + R * 1.6, sh + 22 * u), (hx_ - R * 1.6, sh + 22 * u)])], (40, 20, 50), sh=.3)
    # kabarık etek
    pts = [(cx - 11 * u, A["hip"] - 8 * u), (cx + 11 * u, A["hip"] - 8 * u), (cx + 34 * u, 336)]
    for i in range(1, 8): pts.append((cx + 34 * u - 68 * u * i / 8, 338 + (4 if i % 2 else 0) * u * .5))
    pts.append((cx - 34 * u, 336))
    cv.part([("p", pts)], gown, sh=.45)
    for i in range(5):
        x = cx - 20 * u + i * 10 * u
        cv.flat([("l", [(cx + (x - cx) * .25, A["hip"] - 4 * u), (x, 334)], 1.2 * u)], gown2)
    torso(cv, A, gown2, torn=False, wb=.6)
    cv.part([("e", (cx - 5 * u, sh + 4 * u, cx + 5 * u, sh + 12 * u))], (60, 220, 120), sh=.4)
    cv.glowp([("e", (cx - 3 * u, sh + 6 * u, cx + 3 * u, sh + 10 * u))], (120, 255, 140), 200)
    hands = arms(cv, A, skin, gown, style=("side", "up"), w=6.5, hs=4)
    # asa ve küre
    rx, ry = hands[1]
    cv.part([("c", (rx, ry - 2 * u), (rx + 2 * u, 336), 2.8 * u)], (60, 40, 30), sh=.2)
    cv.part([("p", [(rx - 6 * u, ry - 6 * u), (rx, ry - 2 * u), (rx + 6 * u, ry - 6 * u), (rx + 4 * u, ry - 12 * u), (rx - 4 * u, ry - 12 * u)])], (200, 170, 60), sh=.3)
    orb_y = ry - 18 * u - (2 * u if f else 0)
    cv.glowp([("e", (rx - 9 * u, orb_y - 9 * u, rx + 9 * u, orb_y + 9 * u))], (140, 255, 90), 255)
    cv.flat([("e", (rx - 6 * u, orb_y - 6 * u, rx + 6 * u, orb_y + 6 * u))], (210, 255, 170), layer="top")
    cv.flat([("e", (rx - 4 * u, orb_y - 4 * u, rx - 1 * u, orb_y - 1 * u))], (255, 255, 255), layer="top")
    head(cv, A, skin, eye, mouth="line", ears=False)
    cv.part([("p", [(hx_ - R * 1.0, hy - R * .3), (hx_ - R * .6, hy - R * 1.1), (hx_, hy - R * 1.2), (hx_ + R * .6, hy - R * 1.1), (hx_ + R * 1.0, hy - R * .3), (hx_ + R * .5, hy - R * .7), (hx_ - R * .5, hy - R * .7)])], (40, 20, 50), sh=.3)
    pts = [(hx_ - R * .8, hy - R * .85)]
    for i in range(7):
        x = hx_ - R * .8 + R * 1.6 * i / 6
        pts.append((x, hy - R * (2.0 if i % 3 == 0 else 1.45) - (R * .2 if i == 3 else 0)))
    pts.append((hx_ + R * .8, hy - R * .85))
    cv.part([("p", pts)], (240, 196, 60), sh=.45)
    for i in (0, 3, 6):
        x = hx_ - R * .8 + R * 1.6 * i / 6
        cv.glowp([("e", (x - R * .13, hy - R * (2.1 if i != 3 else 2.3), x + R * .13, hy - R * (1.84 if i != 3 else 2.04)))], (120, 255, 120), 255)


def b_golem(cv, f):
    ice, ice2, core = (170, 220, 240), (120, 180, 215), (90, 200, 255)
    A = rig(dict(F=340, H=290, tw=50, head=13, leg=24, torso=34, hdrop=6, neck=.3, cx=200, bobk=.7), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    r = random.Random(7)
    for i in range(6):  # sırttaki kristaller
        bx = cx - 22 * u + i * 9 * u; hh = r.uniform(14, 26)
        cv.part([("p", [(bx - 4 * u, sh + 4 * u), (bx + r.uniform(-3, 3) * u, sh - hh * u), (bx + 4 * u, sh + 4 * u)])], (210, 245, 255), sh=.45, edge=.6)
    for side in (-1, 1):  # bacak blokları
        lift = 3 * u if (side == -1) == (f == 0) else 0
        x = cx + side * 11 * u
        cv.part([("p", [(x - 9 * u, A["hip"] - 2 * u), (x + 9 * u, A["hip"] - 2 * u), (x + 10 * u, A["F"] - 8 * u - lift), (x - 10 * u, A["F"] - 8 * u - lift)])], ice2, sh=.45)
        cv.part([("p", [(x - 12 * u, A["F"] - 10 * u - lift), (x + 12 * u, A["F"] - 10 * u - lift), (x + 13 * u, A["F"] - lift), (x - 13 * u, A["F"] - lift)])], ice, sh=.45)
    body = [(cx - 25 * u, sh + 2 * u), (cx - 12 * u, sh - 6 * u), (cx + 14 * u, sh - 5 * u), (cx + 26 * u, sh + 4 * u), (cx + 20 * u, A["hip"] + 2 * u), (cx - 20 * u, A["hip"] + 3 * u)]
    cv.part([("p", body)], ice, sh=.5)
    for c in ([(cx - 18 * u, sh + 6 * u), (cx - 8 * u, sh + 14 * u), (cx - 14 * u, sh + 26 * u)], [(cx + 10 * u, sh), (cx + 16 * u, sh + 18 * u)]):
        cv.flat([("l", c, 1.2 * u)], (240, 252, 255))
    pul = 1.1 if f else 1.0
    cv.glowp([("e", (cx - 8 * u * pul, sh + 8 * u, cx + 8 * u * pul, sh + 22 * u))], core, 255)
    cv.flat([("p", [(cx, sh + 9 * u), (cx + 5 * u, sh + 15 * u), (cx, sh + 21 * u), (cx - 5 * u, sh + 15 * u)])], (220, 250, 255), layer="top")
    for side in (-1, 1):  # kollar: blok + kocaman yumruk
        alt = (side == 1) == (f == 0)
        sx = cx + side * 25 * u
        cv.part([("e", (sx - 11 * u, sh - 9 * u, sx + 11 * u, sh + 11 * u))], ice2, sh=.45)
        ex, ey = sx + side * 6 * u, sh + 16 * u
        cv.part([("p", [(sx - 7 * u, sh + 6 * u), (sx + 7 * u, sh + 6 * u), (ex + 6 * u, ey), (ex - 6 * u, ey)])], ice, sh=.4)
        fy = sh + 30 * u + (2 * u if alt else 0)
        cv.part([("p", [(ex - 11 * u, ey - 2 * u), (ex + 11 * u, ey - 2 * u), (ex + 13 * u, fy), (ex + 7 * u, fy + 8 * u), (ex - 9 * u, fy + 8 * u), (ex - 13 * u, fy)])], ice2, sh=.5)
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    cv.part([("p", [(hx_ - R * 1.1, hy - R * .6), (hx_ - R * .5, hy - R * 1.1), (hx_ + R * .6, hy - R * 1.05), (hx_ + R * 1.15, hy - R * .4), (hx_ + R * .9, hy + R * .9), (hx_ - R * .9, hy + R * .95)])], ice, sh=.5)
    cv.flat([("p", [(hx_ - R * .8, hy - R * .3), (hx_ + R * .8, hy - R * .35), (hx_ + R * .7, hy + R * .05), (hx_ - R * .7, hy + R * .1)])], (40, 70, 100))
    for s in (-1, 1):
        cv.glowp([("e", (hx_ + s * R * .4 - R * .22, hy - R * .3, hx_ + s * R * .4 + R * .22, hy + R * .02))], (180, 240, 255), 255)
        cv.flat([("e", (hx_ + s * R * .4 - R * .1, hy - R * .22, hx_ + s * R * .4 + R * .1, hy - R * .05))], (255, 255, 255), layer="top")


def b_grave(cv, f):
    bone, cloak, eye = (225, 220, 200), (60, 62, 70), (170, 255, 120)
    A = rig(dict(F=340, H=275, tw=30, head=16, leg=26, torso=31, hoff=-1, tilt=.4, cx=200), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    # pelerin (arkada)
    pts = [(cx - 16 * u, sh - 2 * u), (cx + 16 * u, sh - 2 * u), (cx + 27 * u, A["F"] - 4 * u)]
    for i in range(1, 8): pts.append((cx + 27 * u - 54 * u * i / 8, A["F"] - (0 if i % 2 else 6) * u))
    pts.append((cx - 27 * u, A["F"] - 4 * u))
    cv.part([("p", pts)], cloak, sh=.45)
    legs(cv, A, bone, bone, (50, 50, 56), w=5.5)
    # kaburga
    cv.part([("r", (cx - 2 * u, sh, cx + 2 * u, A["hip"]), 1 * u)], bone, sh=.3)
    for i in range(5):
        y = sh + 4 * u + i * 4.6 * u; w = 13 - i * 1.2
        for s in (-1, 1):
            cv.part([("l", [(cx, y), (cx + s * w * .6 * u, y - 1.2 * u), (cx + s * w * u, y + 2.2 * u)], 2 * u)], bone, sh=.2, edge=.5)
    cv.part([("e", (cx - 9 * u, A["hip"] - 4 * u, cx + 9 * u, A["hip"] + 4 * u))], bone, sh=.3)
    hands = arms(cv, A, bone, cloak, style=("side", "hold"), w=5, hs=4)
    # kürek ve fener
    rx, ry = hands[1]
    cv.part([("c", (rx - 4 * u, ry - 38 * u), (rx + 4 * u, ry + 22 * u), 3 * u)], (110, 80, 50), sh=.2)
    cv.part([("p", [(rx - 9 * u, ry + 20 * u), (rx + 15 * u, ry + 22 * u), (rx + 12 * u, ry + 38 * u), (rx + 2 * u, ry + 43 * u), (rx - 8 * u, ry + 36 * u)])], (140, 146, 156), sh=.5)
    lx, ly = hands[0]
    sw = 2 * u if f else -2 * u
    cv.flat([("l", [(lx, ly), (lx + sw, ly + 10 * u)], 1 * u)], (60, 60, 60))
    cv.part([("r", (lx + sw - 6 * u, ly + 10 * u, lx + sw + 6 * u, ly + 24 * u), 2 * u)], (60, 50, 40), sh=.3)
    cv.glowp([("e", (lx + sw - 8 * u, ly + 9 * u, lx + sw + 8 * u, ly + 25 * u))], eye, 255)
    cv.flat([("e", (lx + sw - 3.5 * u, ly + 13 * u, lx + sw + 3.5 * u, ly + 21 * u))], (230, 255, 200), layer="top")
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    cv.part([("p", [(hx_ - R * 1.35, hy + R * 1.0), (hx_ - R * 1.3, hy - R * .3), (hx_ - R * .3, hy - R * 1.35), (hx_ + R * .5, hy - R * 1.3), (hx_ + R * 1.3, hy - R * .3), (hx_ + R * 1.35, hy + R * 1.0)])], cloak, sh=.45)
    cv.part([("e", (hx_ - R * .82, hy - R * .85, hx_ + R * .82, hy + R * .7)), ("r", (hx_ - R * .5, hy + R * .3, hx_ + R * .5, hy + R * 1.0), R * .2)], bone, sh=.4)
    for s in (-1, 1):
        ex, ey = hx_ + s * R * .33, hy - R * .1
        cv.flat([("e", (ex - R * .25, ey - R * .25, ex + R * .25, ey + R * .25))], (20, 20, 24))
        cv.glowp([("e", (ex - R * .13, ey - R * .13, ex + R * .13, ey + R * .13))], eye, 255)
    cv.flat([("p", [(hx_, hy + R * .15), (hx_ - R * .1, hy + R * .38), (hx_ + R * .1, hy + R * .38)])], (20, 20, 24))
    for i in range(5): cv.flat([("l", [(hx_ - R * .4 + i * R * .2, hy + R * .55), (hx_ - R * .4 + i * R * .2, hy + R * .9)], R * .05)], (60, 58, 50))


def b_fire(cv, f):
    skin, lava, eye = (150, 50, 30), (255, 140, 40), (255, 240, 120)
    A = rig(dict(F=340, H=295, tw=44, head=15, leg=24, torso=33, hdrop=3, cx=200, bobk=.8), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    wing = 4 * u if f else 0
    for s in (-1, 1):  # yarasa kanatları
        pts = [(cx + s * 10 * u, sh + 4 * u), (cx + s * 44 * u, sh - 30 * u - wing), (cx + s * 40 * u, sh - 8 * u), (cx + s * 46 * u, sh + 8 * u - wing), (cx + s * 34 * u, sh + 6 * u), (cx + s * 36 * u, sh + 20 * u), (cx + s * 18 * u, sh + 14 * u)]
        cv.part([("p", pts)], (90, 30, 26), sh=.35)
        cv.flat([("l", [(cx + s * 10 * u, sh + 4 * u), (cx + s * 44 * u, sh - 30 * u - wing)], 1.5 * u), ("l", [(cx + s * 22 * u, sh - 6 * u), (cx + s * 40 * u, sh - 8 * u)], 1.2 * u)], (60, 20, 18))
    legs(cv, A, skin, k(skin, .85), (40, 20, 18), w=13, spread=.25, stride=3)
    torso(cv, A, skin, torn=False, wb=.75)
    for c in ([(cx - 12 * u, sh + 6 * u), (cx - 4 * u, sh + 16 * u), (cx - 10 * u, sh + 28 * u)], [(cx + 10 * u, sh + 4 * u), (cx + 4 * u, sh + 14 * u), (cx + 12 * u, sh + 26 * u)], [(cx - 4 * u, sh + 16 * u), (cx + 4 * u, sh + 14 * u)]):
        cv.glowp([("l", c, 3 * u)], lava, 255); cv.flat([("l", c, 1.1 * u)], (255, 230, 150), layer="top")
    hands = arms(cv, A, skin, None, style=("side", "side"), w=13, hs=7)
    for (hx2, hy2) in hands:
        fz = [(hx2 - 6 * u, hy2 - 2 * u), (hx2 - 4 * u, hy2 - 10 * u), (hx2 - 1 * u, hy2 - 7 * u), (hx2 + 1 * u, hy2 - 15 * u - (2 * u if f else 0)), (hx2 + 3 * u, hy2 - 8 * u), (hx2 + 6 * u, hy2 - 11 * u), (hx2 + 6 * u, hy2 - 2 * u)]
        cv.backp([("p", fz)], lava, 200)
        cv.part([("p", fz)], (255, 130, 40), sh=.3, edge=None)
        cv.flat([("p", [(hx2 - 3 * u, hy2 - 3 * u), (hx2 + 1 * u, hy2 - 10 * u - (2 * u if f else 0)), (hx2 + 3 * u, hy2 - 3 * u)])], (255, 225, 110))
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    # alev yele
    fl = []
    for i in range(13):
        a = math.pi * (1.05 - 1.1 * i / 12)
        rr = R * (2.1 if i % 2 else 1.35) + (R * .3 if (i + f) % 3 == 0 else 0)
        fl.append((hx_ + math.cos(a) * rr, hy - math.sin(a) * rr + R * .3))
    cv.backp([("p", fl)], (255, 110, 30), 220)
    cv.part([("p", fl)], (255, 120, 35), sh=.35, edge=None)
    cv.flat([("p", [(hx_ + (x - hx_) * .68, hy + R * .3 + (y - hy - R * .3) * .68) for x, y in fl])], (255, 205, 90))
    head(cv, A, skin, eye, mouth="teeth", ears=False)
    for s in (-1, 1):
        cv.part([("p", [(hx_ + s * R * .5, hy - R * .6), (hx_ + s * R * 1.3, hy - R * 1.4), (hx_ + s * R * 1.1, hy - R * 2.3), (hx_ + s * R * .95, hy - R * 1.5), (hx_ + s * R * .3, hy - R * .9)])], (50, 30, 28), sh=.4)


def b_dark_knight(cv, f):
    arm, trim, eye = (52, 54, 66), (170, 40, 45), (255, 60, 50)
    A = rig(dict(F=340, H=295, tw=40, head=15, leg=27, torso=32, cx=200, bobk=.8), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    # pelerin (arkada, dalgalı)
    pts = [(cx - 18 * u, sh - 2 * u), (cx + 18 * u, sh - 2 * u), (cx + 30 * u, A["F"] - 2 * u)]
    for i in range(1, 8): pts.append((cx + 30 * u - 60 * u * i / 8, A["F"] - (0 if (i + f) % 2 else 7) * u))
    pts.append((cx - 30 * u, A["F"] - 2 * u))
    cv.part([("p", pts)], (120, 25, 30), sh=.45)
    legs(cv, A, arm, k(arm, 1.15), (30, 30, 36), w=12, stride=3)
    torso(cv, A, arm, torn=False, wb=.85)
    cv.part([("p", [(cx - 15 * u, sh + 2 * u), (cx + 15 * u, sh + 2 * u), (cx + 11 * u, sh + 24 * u), (cx, sh + 29 * u), (cx - 11 * u, sh + 24 * u)])], k(arm, 1.25), sh=.5)
    cv.flat([("l", [(cx - 15 * u, sh + 2 * u), (cx - 11 * u, sh + 24 * u), (cx, sh + 29 * u), (cx + 11 * u, sh + 24 * u), (cx + 15 * u, sh + 2 * u)], 1.3 * u)], trim)
    cv.glowp([("p", [(cx, sh + 8 * u), (cx + 4 * u, sh + 14 * u), (cx, sh + 20 * u), (cx - 4 * u, sh + 14 * u)])], eye, 230)
    hands = arms(cv, A, k(arm, 1.2), arm, style=("side", "hold"), w=11, hs=6, fist=True)
    # dev kılıç (sağ elde, yere dayalı)
    rx, ry = hands[1]
    cv.part([("p", [(rx - 3.5 * u, ry + 6 * u), (rx + 3.5 * u, ry + 6 * u), (rx + 2.5 * u, A["F"] - 4 * u), (rx, A["F"]), (rx - 2.5 * u, A["F"] - 4 * u)])], (190, 196, 210), sh=.5)
    cv.glowp([("l", [(rx, ry + 8 * u), (rx, A["F"] - 6 * u)], 1.6 * u)], (255, 80, 70), 160)
    cv.part([("r", (rx - 10 * u, ry + 2 * u, rx + 10 * u, ry + 6 * u), 1 * u)], trim, sh=.3)
    cv.part([("c", (rx, ry - 10 * u), (rx, ry + 2 * u), 3 * u)], (40, 30, 30), sh=.2)
    cv.part([("e", (rx - 3.5 * u, ry - 15 * u, rx + 3.5 * u, ry - 8 * u))], trim, sh=.3)
    for side in (-1, 1):
        x = cx + side * (A["Tw"] / 2 - 1 * u)
        cv.part([("ch", (x - 12 * u, sh - 8 * u, x + 12 * u, sh + 12 * u), 180, 360)], k(arm, 1.2), sh=.5)
        cv.part([("p", [(x - 3 * u, sh - 5 * u), (x + side * 4 * u, sh - 17 * u), (x + 3 * u, sh - 5 * u)])], k(arm, 1.4), sh=.3)
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    for s in (-1, 1):
        cv.part([("p", [(hx_ + s * R * .6, hy - R * .5), (hx_ + s * R * 1.6, hy - R * 1.0), (hx_ + s * R * 1.9, hy - R * 2.1), (hx_ + s * R * 1.3, hy - R * 1.3), (hx_ + s * R * .5, hy - R * 1.0)])], (30, 30, 36), sh=.4)
    cv.part([("p", [(hx_ - R * 1.0, hy - R * .9), (hx_, hy - R * 1.3), (hx_ + R * 1.0, hy - R * .9), (hx_ + R * 1.05, hy + R * .5), (hx_, hy + R * 1.2), (hx_ - R * 1.05, hy + R * .5)])], k(arm, 1.3), sh=.5)
    cv.flat([("p", [(hx_ - R * .85, hy - R * .25), (hx_ - R * .1, hy - R * .05), (hx_, hy + R * .1), (hx_ + R * .1, hy - R * .05), (hx_ + R * .85, hy - R * .25), (hx_ + R * .8, hy + R * .05), (hx_ - R * .8, hy + R * .05)])], (10, 8, 12))
    for s in (-1, 1):
        cv.glowp([("e", (hx_ + s * R * .45 - R * .22, hy - R * .2, hx_ + s * R * .45 + R * .22, hy + R * .03))], eye, 255)
        cv.flat([("e", (hx_ + s * R * .45 - R * .1, hy - R * .14, hx_ + s * R * .45 + R * .1, hy - R * .02))], (255, 200, 190), layer="top")


def b_rotten(cv, f):
    skin, eye = hx("#7a8a4a"), (230, 240, 90)
    A = rig(dict(F=340, H=285, tw=50, head=11, leg=20, torso=36, hdrop=5, neck=.3, cx=200, bobk=.8), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    legs(cv, A, k(skin, .85), skin, (50, 40, 34), w=14, spread=.26, stride=3)
    torso(cv, A, skin, torn=False, wb=.9, belly=8)
    # dev göbek, dikişler, önlük
    cv.part([("e", (cx - 26 * u, sh + 8 * u, cx + 26 * u, A["hip"] + 8 * u))], k(skin, 1.08), sh=.45)
    cv.part([("p", [(cx - 18 * u, sh + 4 * u), (cx + 18 * u, sh + 4 * u), (cx + 21 * u, A["hip"] + 10 * u), (cx - 21 * u, A["hip"] + 10 * u)])], (200, 190, 170), sh=.35, a=255)
    for (px, py, r) in ((-8, 16, 4), (6, 26, 5), (-4, 32, 3)):
        cv.flat([("e", (cx + px * u - r * u, sh + py * u - r * u, cx + px * u + r * u, sh + py * u + r * u))], (150, 50, 40), a=200)
    for s in (-1, 1):
        cv.flat([("l", [(cx + s * 18 * u, sh + 4 * u), (cx + s * 12 * u, sh - 2 * u)], 1.5 * u)], (120, 110, 100))
    cv.flat([("l", [(cx - 12 * u, sh + 22 * u), (cx + 12 * u, sh + 24 * u)], 1.2 * u)], (60, 40, 40))
    for i in range(7):
        x = cx - 11 * u + i * 3.6 * u
        cv.flat([("l", [(x, sh + 20.5 * u), (x + .6 * u, sh + 25.5 * u)], .8 * u)], (60, 40, 40))
    hands = arms(cv, A, skin, None, style=("hang", "side"), w=14, hs=8)
    rx, ry = hands[1]  # satır
    cv.part([("c", (rx, ry), (rx + 2 * u, ry - 10 * u), 3 * u)], (80, 50, 30), sh=.2)
    cv.part([("p", [(rx - 2 * u, ry - 9 * u), (rx + 20 * u, ry - 12 * u), (rx + 22 * u, ry - 30 * u), (rx + 2 * u, ry - 28 * u)])], (170, 176, 186), sh=.5)
    cv.flat([("e", (rx + 14 * u, ry - 26 * u, rx + 18 * u, ry - 22 * u))], (60, 60, 66))
    cv.flat([("l", [(rx + 4 * u, ry - 14 * u), (rx + 12 * u, ry - 18 * u)], 1.5 * u)], (130, 30, 30))
    head(cv, A, skin, eye, mouth="open", ears=False, big_eye=1.4)
    r = random.Random(3 + f)
    for i in range(7):  # sinekler
        fx_, fy_ = cx + r.uniform(-34, 34) * u, sh + r.uniform(-20, 20) * u
        cv.flat([("e", (fx_ - 1.2 * u, fy_ - 1.2 * u, fx_ + 1.2 * u, fy_ + 1.2 * u))], (20, 20, 20), layer="top")
        cv.flat([("e", (fx_ - 2.2 * u, fy_ - 2 * u, fx_ - .2 * u, fy_ - .6 * u)), ("e", (fx_ + .2 * u, fy_ - 2 * u, fx_ + 2.2 * u, fy_ - .6 * u))], (220, 230, 240), a=160, layer="top")


def b_shadow(cv, f):
    cloak, cloak2, eye = (48, 42, 78), (70, 62, 110), (200, 120, 255)
    A = rig(dict(F=340, H=262, tw=30, head=16, leg=24, torso=29, hdrop=2, cx=200, bobk=1.3), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    # uçuşan atkı
    wv = 3 * u if f else -3 * u
    cv.part([("p", [(cx + 6 * u, sh - 4 * u), (cx + 40 * u, sh - 14 * u + wv), (cx + 52 * u, sh - 4 * u - wv), (cx + 36 * u, sh + 2 * u), (cx + 8 * u, sh + 4 * u)])], (150, 40, 60), sh=.35)
    legs(cv, A, cloak, cloak2, (24, 22, 34), w=8.5, spread=.32, stride=6)
    pts = [(cx - 16 * u, sh), (cx + 16 * u, sh), (cx + 22 * u, A["hip"] + 10 * u), (cx + 10 * u, A["hip"] + 5 * u), (cx, A["hip"] + 14 * u), (cx - 10 * u, A["hip"] + 5 * u), (cx - 22 * u, A["hip"] + 10 * u)]
    cv.part([("p", pts)], cloak, sh=.45)
    cv.part([("r", (cx - 13 * u, A["hip"] - 6 * u, cx + 13 * u, A["hip"] - 2 * u), 1 * u)], (110, 70, 50), sh=.2)
    for i in range(3): cv.part([("r", (cx - 10 * u + i * 7 * u, A["hip"] - 8 * u, cx - 6 * u + i * 7 * u, A["hip"] - 1 * u), .8 * u)], (160, 160, 170), sh=.2, edge=.4)
    hands = arms(cv, A, cloak2, cloak, style=("side", "side"), w=7, hs=4, fist=True)
    for i, (hx2, hy2) in enumerate(hands):  # kavisli hançerler
        s = -1 if i == 0 else 1
        cv.part([("p", [(hx2, hy2 - 2 * u), (hx2 + s * 8 * u, hy2 - 14 * u), (hx2 + s * 16 * u, hy2 - 18 * u), (hx2 + s * 9 * u, hy2 - 9 * u), (hx2 + s * 2 * u, hy2 + 2 * u)])], (200, 205, 220), sh=.5)
        cv.glowp([("l", [(hx2 + s * 3 * u, hy2 - 4 * u), (hx2 + s * 14 * u, hy2 - 17 * u)], 1.3 * u)], eye, 200)
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    cv.part([("p", [(hx_ - R * 1.3, hy + R * 1.0), (hx_ - R * 1.2, hy - R * .4), (hx_ - R * .2, hy - R * 1.6), (hx_ + R * .9, hy - R * .9), (hx_ + R * 1.25, hy - R * .1), (hx_ + R * 1.3, hy + R * 1.0)])], cloak, sh=.45)
    cv.flat([("e", (hx_ - R * .8, hy - R * .75, hx_ + R * .8, hy + R * .85))], (14, 12, 22))
    cv.part([("p", [(hx_ - R * .75, hy + R * .1), (hx_ + R * .75, hy + R * .1), (hx_ + R * .6, hy + R * .8), (hx_ - R * .6, hy + R * .8)])], (30, 28, 44), sh=.3, edge=.5)
    for s in (-1, 1):
        cv.glowp([("p", [(hx_ + s * R * .15, hy - R * .1), (hx_ + s * R * .65, hy - R * .25), (hx_ + s * R * .55, hy + R * .02)])], eye, 255)
        cv.flat([("p", [(hx_ + s * R * .22, hy - R * .1), (hx_ + s * R * .55, hy - R * .2), (hx_ + s * R * .5, hy - R * .04)])], (245, 225, 255), layer="top")


def b_void(cv, f):
    robe, robe2, eye = (60, 30, 110), (100, 60, 170), (240, 120, 255)
    fy = 330 - (4 if f else 0)
    A = rig(dict(F=fy, H=300, tw=34, head=15, leg=4, torso=40, cx=200, bobk=0), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    cv.backp([("e", (cx - 44 * u, sh - 30 * u, cx + 44 * u, 336))], (150, 70, 255), 95)
    pts = [(cx - 15 * u, sh), (cx + 15 * u, sh), (cx + 30 * u, fy - 2 * u)]
    for i in range(1, 10): pts.append((cx + 30 * u - 60 * u * i / 10, fy + (5 if i % 2 else -2) * u))
    pts.append((cx - 30 * u, fy - 2 * u))
    cv.part([("p", pts)], robe, sh=.45)
    r = random.Random(11)
    for i in range(28):  # cüppede yıldızlar
        x, y = cx + r.uniform(-24, 24) * u, sh + r.uniform(6, 44) * u
        cv.flat([("e", (x - .6 * u, y - .6 * u, x + .6 * u, y + .6 * u))], (230, 210, 255), layer="top")
    cv.part([("p", [(cx - 4 * u, sh + 2 * u), (cx + 4 * u, sh + 2 * u), (cx + 6 * u, fy), (cx - 6 * u, fy)])], robe2, sh=.3, edge=.5)
    hands = arms(cv, A, (180, 160, 220), robe2, style=("up", "side"), w=8, hs=4.5)
    for (hx2, hy2) in hands:
        cv.glowp([("e", (hx2 - 9 * u, hy2 - 9 * u, hx2 + 9 * u, hy2 + 9 * u))], (170, 90, 255), 255)
        cv.flat([("e", (hx2 - 4 * u, hy2 - 4 * u, hx2 + 4 * u, hy2 + 4 * u))], (20, 0, 40), layer="top")
    for i in range(4):  # yörüngedeki rün küreleri
        a = i * math.pi / 2 + (math.pi / 4 if f else 0)
        ox, oy = cx + math.cos(a) * 46 * u, sh + 16 * u + math.sin(a) * 14 * u
        cv.glowp([("e", (ox - 5 * u, oy - 5 * u, ox + 5 * u, oy + 5 * u))], (190, 110, 255), 255)
        cv.flat([("e", (ox - 2.4 * u, oy - 2.4 * u, ox + 2.4 * u, oy + 2.4 * u))], (250, 230, 255), layer="top")
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    cv.part([("p", [(hx_ - R * 1.3, hy + R * 1.1), (hx_ - R * 1.2, hy - R * .4), (hx_, hy - R * 1.4), (hx_ + R * 1.2, hy - R * .4), (hx_ + R * 1.3, hy + R * 1.1)])], robe, sh=.45)
    cv.flat([("e", (hx_ - R * .8, hy - R * .8, hx_ + R * .8, hy + R * .9))], (10, 4, 20))
    for i in range(7):  # boynuz taç
        a = math.pi * (.15 + .7 * i / 6)
        bx, by = hx_ + math.cos(a) * R * 1.0, hy - R * .6 - math.sin(a) * R * .5
        tx_, ty_ = hx_ + math.cos(a) * R * 1.9, hy - R * .6 - math.sin(a) * R * (1.7 if i % 2 == 0 else 1.2)
        cv.part([("p", [(bx - R * .14, by), (tx_, ty_), (bx + R * .14, by)])], (30, 20, 40), sh=.3)
    for s in (-1, 1):
        cv.glowp([("e", (hx_ + s * R * .38 - R * .22, hy - R * .15, hx_ + s * R * .38 + R * .22, hy + R * .12))], eye, 255)
        cv.flat([("e", (hx_ + s * R * .38 - R * .1, hy - R * .08, hx_ + s * R * .38 + R * .1, hy + R * .05))], (255, 240, 255), layer="top")
    cv.glowp([("e", (hx_ - R * .1, hy - R * .55, hx_ + R * .1, hy - R * .35))], eye, 255)


BOSSES = [b_hat, b_knight_armor, b_queen, b_golem, b_grave, b_fire, b_dark_knight, b_rotten, b_shadow, b_void]


def render_boss(args):
    i, f = args
    cv = Cv(400)
    BOSSES[i](cv, f)
    return (args, cv.finish(ow=2.8))


# ---------------- Asker (units.png hücre 6-9) ----------------
def render_soldier(fr):
    cv = Cv(192)
    f = fr & 1
    skin, uni, uni2, helm = (232, 190, 150), (52, 110, 180), (40, 80, 140), (70, 120, 90)
    A = rig(dict(F=128, H=74, tw=30, head=17, cx=96, tilt=.4), f)
    u = A["u"]; cx = A["cx"]; sh = A["sh"]
    # 4 kare: adım yüksekliği değişir
    A["F"] = 128
    legs(cv, A, uni2, uni2, (50, 40, 34), w=10, stride=(5 if fr < 2 else 3))
    torso(cv, A, uni, torn=False)
    cv.part([("r", (cx - 11 * u, sh + 2 * u, cx + 11 * u, sh + 20 * u), 3 * u)], (110, 90, 60), sh=.35)
    for i in range(3): cv.flat([("r", (cx - 9 * u + i * 6.5 * u, sh + 11 * u, cx - 4 * u + i * 6.5 * u, sh + 17 * u), 1 * u)], (90, 72, 46))
    cv.part([("r", (cx - A["Tw"] * .42, A["hip"] - 4 * u, cx + A["Tw"] * .42, A["hip"]), 1 * u)], (60, 44, 30), sh=.2)
    hands = arms(cv, A, skin, uni, style=("hold", "hold"), w=8, claw=False, hs=4)
    # tüfek: göğüs önünde çapraz, namlu yukarı
    lx, ly = hands[0]; rx, ry = hands[1]
    cv.part([("c", (rx + 4 * u, ry + 6 * u), (lx - 8 * u, ly - 26 * u), 4.2 * u)], (60, 62, 68), sh=.4)
    cv.part([("c", (rx + 6 * u, ry + 8 * u), (rx - 2 * u, ry - 4 * u), 6 * u)], (120, 80, 50), sh=.3)
    cv.part([("e", (lx - 4 * u, ly - 4 * u, lx + 4 * u, ly + 4 * u)), ("e", (rx - 4 * u, ry - 4 * u, rx + 4 * u, ry + 4 * u))], skin, sh=.3)
    hx_, hy, R = A["hx"], A["hy"], A["R"]
    cv.part([("e", (hx_ - R, hy - R * .95, hx_ + R, hy + R * .95))], skin, sh=.35)
    for s in (-1, 1):
        cv.flat([("e", (hx_ + s * R * .38 - R * .13, hy + R * .05, hx_ + s * R * .38 + R * .13, hy + R * .35))], (40, 30, 30))
        cv.flat([("e", (hx_ + s * R * .38 - R * .05, hy + R * .08, hx_ + s * R * .38 + R * .02, hy + R * .18))], (255, 255, 255), layer="top")
    cv.flat([("l", [(hx_ - R * .2, hy + R * .62), (hx_ + R * .2, hy + R * .6)], R * .08)], (150, 90, 80))
    cv.part([("pie", (hx_ - R * 1.2, hy - R * 1.25, hx_ + R * 1.2, hy + R * .75), 180, 360), ("r", (hx_ - R * 1.25, hy - R * .3, hx_ + R * 1.25, hy - R * .1), R * .1)], helm, sh=.5)
    cv.flat([("l", [(hx_ - R * .9, hy - R * .9), (hx_ - R * .3, hy - R * 1.1)], R * .1)], k(helm, 1.35))
    return (fr, cv.finish(ow=2.2))


def main():
    prev = sys.argv[1] if len(sys.argv) > 1 else None
    only = os.environ.get("ONLY", "")
    maps = load_maps(); assert len(maps) == 20, len(maps)
    tasks = []
    if not only or "e" in only:
        tasks += [(m, t, f, False) for m in range(20) for t in ORDER for f in (0, 1)]
    if not only or "l" in only:
        tasks += [(0, t, f, True) for t in ORDER[:8] for f in (0, 1)]
    with Pool() as pool:
        res = dict(pool.map(render_enemy, tasks))
        bres = dict(pool.map(render_boss, [(i, f) for i in range(10) for f in (0, 1)])) if (not only or "b" in only) else {}
        sres = dict(pool.map(render_soldier, range(4))) if (not only or "s" in only) else {}
    if not only or "e" in only:
        for m in range(20):
            sheet = Image.new("RGBA", (2048, 768))
            for ti, t in enumerate(ORDER):
                for f in (0, 1):
                    i = ti * 2 + f
                    sheet.alpha_composite(res[(m, t, f, False)], ((i % 8) * 256, (i // 8) * 256))
            sheet.save(os.path.join(OUT, f"enemies_m{m:02d}.png"))
    if not only or "l" in only:
        sheet = Image.new("RGBA", (2048, 512))
        for ti, t in enumerate(ORDER[:8]):
            for f in (0, 1):
                i = ti * 2 + f
                sheet.alpha_composite(res[(0, t, f, True)], ((i % 8) * 256, (i // 8) * 256))
        sheet.save(os.path.join(OUT, "elites.png"))
    if bres:
        sheet = Image.new("RGBA", (2000, 1600))
        for (i, f), im in bres.items():
            j = i * 2 + f
            sheet.alpha_composite(im, ((j % 5) * 400, (j // 5) * 400))
        sheet.save(os.path.join(OUT, "bosses.png"))
    if sres:
        units = Image.open(os.path.join(OUT, "units.png")).convert("RGBA")
        for fr, im in sres.items():
            x = (6 + fr) * 192
            units.paste(Image.new("RGBA", (192, 192)), (x, 0))
            units.alpha_composite(im, (x, 0))
        units.save(os.path.join(OUT, "units.png"))
    if prev:
        bg = Image.new("RGBA", (1740, 1290), (64, 84, 66, 255))
        e = Image.open(os.path.join(OUT, os.environ.get("PMAP", "enemies_m00") + ".png"))
        for ti in range(12):
            c = e.crop(((ti * 2) % 8 * 256, (ti * 2) // 8 * 256, (ti * 2) % 8 * 256 + 256, (ti * 2) // 8 * 256 + 256))
            bg.alpha_composite(c, (ti % 6 * 260, ti // 6 * 230))
        el = Image.open(os.path.join(OUT, "elites.png"))
        for ti in range(8):
            c = el.crop(((ti * 2) % 8 * 256, (ti * 2) // 8 * 256, (ti * 2) % 8 * 256 + 256, (ti * 2) // 8 * 256 + 256)).resize((200, 200))
            bg.alpha_composite(c, (ti * 205, 455))
        b = Image.open(os.path.join(OUT, "bosses.png"))
        for i in range(10):
            j = i * 2
            c = b.crop((j % 5 * 400, j // 5 * 400, j % 5 * 400 + 400, j // 5 * 400 + 400)).resize((300, 300))
            bg.alpha_composite(c, (i % 5 * 310, 660 + i // 5 * 310))
        u_ = Image.open(os.path.join(OUT, "units.png"))
        for fr in range(4): bg.alpha_composite(u_.crop(((6 + fr) * 192, 0, (7 + fr) * 192, 192)), (1560, fr * 150))
        bg.convert("RGB").save(prev, quality=88)


if __name__ == "__main__":
    main()
