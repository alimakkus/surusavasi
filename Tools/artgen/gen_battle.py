# Savaş ekranı görselleri: 20 bölgenin dikey döşenebilir yol zemini (Art/bg_mXX.png, 360x480 oyun pikseli, 2x çizilir),
# yol kenarı süsleri (Art/trees.png, 8x3 hücre, her bölgeye bir tane) ve enerji kapısı parçaları (Art/gate.png).
# Çalıştırma: python Tools/artgen/gen_battle.py [önizleme.jpg]
import os, sys, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Art")
W, H = 720, 960          # 2x (oyunda 360x480)
VL, VR = 52, W - 52      # yol kenarları (2x): kenar şeritleri ~26 oyun pikseli

MAPS = [  # ad, zemin, zemin2, yol, yol2, yol türü, kenar türü
    ("Çayır", "#3f7a3a", "#4f9444", "#8a8f80", "#a3a896", "cobble", "grass"),
    ("Orman", "#2a4a2c", "#335533", "#6b5a44", "#7d6a52", "dirt", "forest"),
    ("Köy Yolu", "#5a7a3a", "#6e8f46", "#8a7458", "#a58d6a", "ruts", "grass"),
    ("Bataklık", "#2c4a34", "#34573b", "#5a5a46", "#6b6b55", "mud", "swamp"),
    ("Mezarlık", "#34383f", "#3f444c", "#65656c", "#7c7c84", "flag", "dead"),
    ("Çöl Kenarı", "#a8935a", "#b8a468", "#c9b67e", "#dccb94", "sand", "sand"),
    ("Çöl", "#c49a54", "#d6ae62", "#d9bd84", "#ecd29c", "sand", "sand"),
    ("Harabeler", "#a39560", "#b3a672", "#9a9484", "#b2ac9c", "flag", "sand"),
    ("Kayalık", "#6a6458", "#7a7466", "#6d6a64", "#85817a", "rocky", "rock"),
    ("Dağ Geçidi", "#5f6b78", "#6f7c8a", "#5a626c", "#727c88", "flag", "rock"),
    ("Kar Ovası", "#cfdce6", "#e3edf4", "#b4c6d4", "#cbd9e4", "snow", "snow"),
    ("Buzul", "#9cc8de", "#b4dcee", "#86b2cc", "#a4cce2", "ice", "snow"),
    ("Yanardağ Eteği", "#4a2f28", "#5a382e", "#45403c", "#5c5450", "basalt", "ash"),
    ("Lav Nehri", "#2a1c1a", "#33231f", "#3a302c", "#4e4440", "lava", "ash"),
    ("Terk Şehir", "#3a3f44", "#454b50", "#3c4146", "#50565c", "asphalt", "city"),
    ("Fabrika", "#4a4238", "#5a5044", "#5a5a5c", "#707072", "metal", "city"),
    ("Zehirli Çorak", "#3a4a2a", "#4a5e30", "#54446a", "#6c5888", "toxic", "toxic"),
    ("Ölüm Vadisi", "#5a5448", "#6e675a", "#8a8474", "#a29b8a", "bone", "dead"),
    ("Gölge Diyarı", "#1c1a2e", "#26233c", "#302e48", "#423f62", "rune", "shadow"),
    ("Boşluk", "#120a22", "#1a1030", "#2a1848", "#3e2470", "void", "void"),
]


def hx(h): return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], float)
def rgba(c, k=1.0, a=255): return tuple(int(max(0, min(255, v * k))) for v in c[:3]) + (a,)


def pnoise(w, h, cx, cy, seed):
    """Her iki yönde döşenebilir değer gürültüsü (0..1)."""
    g = np.random.default_rng(seed).random((cy, cx))
    xs = np.arange(w) / w * cx; ys = np.arange(h) / h * cy
    x0 = np.floor(xs).astype(int); y0 = np.floor(ys).astype(int)
    fx = xs - x0; fy = ys - y0; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    x1 = (x0 + 1) % cx; y1 = (y0 + 1) % cy
    a = g[y0][:, x0]; b = g[y0][:, x1]; c = g[y1][:, x0]; d = g[y1][:, x1]
    FX = fx[None, :]; FY = fy[:, None]
    return (a * (1 - FX) + b * FX) * (1 - FY) + (c * (1 - FX) + d * FX) * FY


def fbm(w, h, seed, base=4):
    s = np.zeros((h, w)); tot = 0
    for k, amp in enumerate([.5, .25, .15, .1]):
        c = base * 2 ** k; s += pnoise(w, h, c, int(c * h / w) or 1, seed + k) * amp; tot += amp
    return s / tot


def wrap_draw(fn, y):
    """Dikey döşeme için: öğeyi y, y-H, y+H konumlarında çiz."""
    for dy in (0, -H, H): fn(y + dy)


# ---------------- Yol dokuları ----------------
def road_layer(kind, c0, c1, r):
    n = fbm(W, H, r.randint(0, 9999), 6)
    base = c0 + (c1 - c0) * n[..., None]
    img = Image.fromarray(np.dstack([np.clip(base, 0, 255), np.full((H, W), 255)]).astype(np.uint8), "RGBA")
    dr = ImageDraw.Draw(img)
    def pebbles(n_, col_k=(.7, 1.25), size=(3, 7)):
        for _ in range(n_):
            x, y, s = r.uniform(VL, VR), r.uniform(0, H), r.uniform(*size); k = r.uniform(*col_k)
            wrap_draw(lambda yy: dr.ellipse([x - s, yy - s * .7, x + s, yy + s * .7], fill=rgba(c1, k)), y)
    if kind == "cobble":
        rows = 24; rh = H / rows
        for i in range(rows):
            y = i * rh; off = (i % 2) * 22; x = VL - 30 + off
            while x < VR + 20:
                w_ = r.uniform(34, 50); k = r.uniform(.9, 1.08)
                box = [x + 3, y + 3, x + w_ - 3, y + rh - 3]
                dr.rounded_rectangle(box, radius=10, fill=rgba(c1, k * .82))
                dr.rounded_rectangle([box[0] + 1, box[1], box[2] - 1, box[3] - 4], radius=10, fill=rgba(c1, k))
                dr.line([box[0] + 7, box[1] + 5, box[2] - 9, box[1] + 5], fill=rgba(c1, k * 1.1), width=2)
                x += w_
    elif kind in ("dirt", "ruts", "mud", "rocky", "bone"):
        pebbles(260 if kind != "rocky" else 420, size=(3, 8) if kind != "rocky" else (4, 13))
        if kind == "ruts":
            for cx_ in (W * .38, W * .62):
                for y in range(0, H, 4):
                    xx = cx_ + math.sin(y / H * 2 * math.pi * 2) * 10
                    dr.ellipse([xx - 13, y - 3, xx + 13, y + 3], fill=rgba(c0, .82, 120))
        if kind == "mud":
            for _ in range(10):
                x, y, s = r.uniform(VL + 40, VR - 40), r.uniform(0, H), r.uniform(26, 56)
                wrap_draw(lambda yy: (dr.ellipse([x - s, yy - s * .45, x + s, yy + s * .45], fill=(52, 70, 60, 230)),
                                      dr.ellipse([x - s * .6, yy - s * .32, x + s * .2, yy - s * .1], fill=(120, 150, 130, 160))), y)
        if kind == "bone":
            for _ in range(22):
                x, y, a = r.uniform(VL + 20, VR - 20), r.uniform(0, H), r.uniform(0, math.pi)
                dx, dy = math.cos(a) * 14, math.sin(a) * 7
                def bone(yy):
                    dr.line([x - dx, yy - dy, x + dx, yy + dy], fill=(232, 226, 206, 255), width=5)
                    for sx, sy in ((x - dx, yy - dy), (x + dx, yy + dy)): dr.ellipse([sx - 5, sy - 5, sx + 5, sy + 5], fill=(232, 226, 206, 255))
                wrap_draw(bone, y)
    elif kind == "flag":
        rows = 12; rh = H / rows
        for i in range(rows):
            y = i * rh; x = VL - r.uniform(0, 40)
            while x < VR + 20:
                w_ = r.uniform(60, 110); k = r.uniform(.82, 1.12)
                pts = [(x + 3 + r.uniform(-3, 3), y + 3), (x + w_ - 3, y + 3 + r.uniform(-3, 3)), (x + w_ - 3 + r.uniform(-3, 3), y + rh - 3), (x + 3, y + rh - 3 + r.uniform(-3, 3))]
                dr.polygon(pts, fill=rgba(c1, k), outline=rgba(c0, .6))
                if r.random() < .35:
                    cx_, cy_ = x + w_ * r.uniform(.3, .7), y + rh * .5
                    dr.line([cx_ - 12, cy_ - 10, cx_, cy_, cx_ + 8, cy_ + 12], fill=rgba(c0, .55), width=2)
                x += w_
    elif kind == "sand":
        for y in range(0, H, 22):
            pts = [(x, y + math.sin(x / 50 + y) * 5) for x in range(VL, VR + 1, 12)]
            dr.line(pts, fill=rgba(c1, 1.08, 160), width=3)
            dr.line([(p[0], p[1] + 4) for p in pts], fill=rgba(c0, .9, 130), width=2)
        pebbles(80, size=(2, 5))
    elif kind == "snow":
        for _ in range(40):  # ayak izleri
            x, y = r.uniform(VL + 30, VR - 30), r.uniform(0, H)
            wrap_draw(lambda yy: (dr.ellipse([x - 5, yy - 8, x + 5, yy + 8], fill=rgba(c0, .86)), dr.ellipse([x + 12, yy + 10, x + 22, yy + 26], fill=rgba(c0, .86))), y)
        for _ in range(300):
            x, y = r.uniform(VL, VR), r.uniform(0, H)
            dr.point((x, y), fill=(255, 255, 255, 255))
    elif kind == "ice":
        for _ in range(26):
            x, y = r.uniform(VL, VR), r.uniform(0, H); pts = [(x, y)]
            for k in range(5): pts.append((pts[-1][0] + r.uniform(-30, 30), pts[-1][1] + r.uniform(-30, 30)))
            wrap_draw(lambda yy: dr.line([(p[0], p[1] + yy - y) for p in pts], fill=(235, 250, 255, 200), width=2), y)
        for _ in range(12):
            x, y = r.uniform(VL + 40, VR - 40), r.uniform(0, H)
            wrap_draw(lambda yy: dr.line([x - 30, yy - 30, x + 30, yy + 30], fill=(255, 255, 255, 70), width=10), y)
    elif kind in ("basalt", "lava"):
        cells = 70
        pts = [(r.uniform(VL, VR), r.uniform(0, H)) for _ in range(cells)]
        for (x, y) in pts:
            s = r.uniform(26, 44); k = r.uniform(.8, 1.15)
            wrap_draw(lambda yy: dr.regular_polygon((x, yy, s), 6, rotation=r.uniform(0, 60), fill=rgba(c1, k), outline=rgba(c0, .55)), y)
        if kind == "lava":
            glow = Image.new("RGBA", (W, H), (0, 0, 0, 0)); gd = ImageDraw.Draw(glow)
            for _ in range(16):
                x, y = r.uniform(VL + 20, VR - 20), r.uniform(0, H); pp = [(x, y)]
                for k in range(6): pp.append((pp[-1][0] + r.uniform(-26, 26), pp[-1][1] + r.uniform(8, 30)))
                wrap_draw(lambda yy: (gd.line([(p[0], p[1] + yy - y) for p in pp], fill=(255, 120, 30, 255), width=7),
                                      gd.line([(p[0], p[1] + yy - y) for p in pp], fill=(255, 230, 120, 255), width=2)), y)
            img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(3))); img.alpha_composite(glow)
    elif kind == "asphalt":
        pebbles(500, col_k=(.85, 1.15), size=(1, 2.5))
        for y in range(0, H, 120):  # orta şerit çizgisi
            dr.rounded_rectangle([W / 2 - 6, y + 20, W / 2 + 6, y + 80], radius=4, fill=(220, 200, 90, 200))
        for _ in range(14):
            x, y = r.uniform(VL, VR), r.uniform(0, H); pts = [(x, y)]
            for k in range(4): pts.append((pts[-1][0] + r.uniform(-24, 24), pts[-1][1] + r.uniform(-24, 24)))
            wrap_draw(lambda yy: dr.line([(p[0], p[1] + yy - y) for p in pts], fill=rgba(c0, .55), width=2), y)
    elif kind == "metal":
        ph = H / 6
        for i in range(6):
            for j, (x0, x1) in enumerate([(VL, W / 2), (W / 2, VR)]):
                y = i * ph; k = .92 + .08 * ((i + j) % 2)
                dr.rectangle([x0 + 3, y + 3, x1 - 3, y + ph - 3], fill=rgba(c1, k), outline=rgba(c0, .6), width=3)
                for (bx, by) in [(x0 + 14, y + 14), (x1 - 14, y + 14), (x0 + 14, y + ph - 14), (x1 - 14, y + ph - 14)]:
                    dr.ellipse([bx - 5, by - 5, bx + 5, by + 5], fill=rgba(c1, 1.3), outline=rgba(c0, .5))
                for t in range(4):  # kaymaz desen
                    yy = y + 30 + t * (ph - 60) / 3
                    dr.line([x0 + 40, yy, x1 - 40, yy], fill=rgba(c1, 1.12, 160), width=2)
        for y in range(0, H, 60):
            dr.polygon([(VL, y), (VL + 30, y), (VL + 60, y + 30), (VL + 30, y + 30)], fill=(220, 180, 40, 200))
            dr.polygon([(VR - 60, y), (VR - 30, y), (VR, y + 30), (VR - 30, y + 30)], fill=(220, 180, 40, 200))
    elif kind == "toxic":
        for _ in range(60):
            x, y = r.uniform(VL, VR), r.uniform(0, H); pts = [(x, y)]
            for k in range(3): pts.append((pts[-1][0] + r.uniform(-30, 30), pts[-1][1] + r.uniform(-30, 30)))
            wrap_draw(lambda yy: dr.line([(p[0], p[1] + yy - y) for p in pts], fill=rgba(c0, .55), width=3), y)
        for _ in range(9):
            x, y, s = r.uniform(VL + 40, VR - 40), r.uniform(0, H), r.uniform(18, 40)
            wrap_draw(lambda yy: (dr.ellipse([x - s, yy - s * .5, x + s, yy + s * .5], fill=(120, 220, 60, 220)),
                                  dr.ellipse([x - s * .5, yy - s * .35, x, yy - s * .1], fill=(210, 255, 150, 200))), y)
    elif kind == "rune":
        rows = 10; rh = H / rows
        for i in range(rows):
            for j in range(4):
                x0 = VL + j * (VR - VL) / 4; y = i * rh
                dr.rectangle([x0 + 3, y + 3, x0 + (VR - VL) / 4 - 3, y + rh - 3], fill=rgba(c1, r.uniform(.8, 1.1)), outline=rgba(c0, .6), width=2)
        glow = Image.new("RGBA", (W, H), (0, 0, 0, 0)); gd = ImageDraw.Draw(glow)
        for _ in range(10):
            x, y = r.uniform(VL + 40, VR - 40), r.uniform(0, H)
            wrap_draw(lambda yy: (gd.ellipse([x - 16, yy - 16, x + 16, yy + 16], outline=(100, 230, 255, 255), width=3),
                                  gd.line([x, yy - 12, x, yy + 12], fill=(100, 230, 255, 255), width=3), gd.line([x - 10, yy, x + 10, yy], fill=(100, 230, 255, 255), width=3)), y)
        img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(4))); img.alpha_composite(glow)
    elif kind == "void":
        for _ in range(240):
            x, y, s = r.uniform(VL, VR), r.uniform(0, H), r.choice([1, 1, 1, 2, 3])
            wrap_draw(lambda yy: dr.ellipse([x - s, yy - s, x + s, yy + s], fill=(230, 210, 255, r.randint(120, 255))), y)
        glow = Image.new("RGBA", (W, H), (0, 0, 0, 0)); gd = ImageDraw.Draw(glow)
        for _ in range(6):
            x, y, s = r.uniform(VL + 60, VR - 60), r.uniform(0, H), r.uniform(40, 90)
            wrap_draw(lambda yy: gd.ellipse([x - s, yy - s * .6, x + s, yy + s * .6], fill=(150, 80, 255, 60)), y)
        img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(20)))
    return img


# ---------------- Kenar şeritleri ----------------
def verge_layer(kind, g0, g1, r):
    n = fbm(W, H, r.randint(0, 9999), 5)
    base = g0 + (g1 - g0) * n[..., None]
    img = Image.fromarray(np.dstack([np.clip(base, 0, 255), np.full((H, W), 255)]).astype(np.uint8), "RGBA")
    dr = ImageDraw.Draw(img)
    for side in (0, 1):
        for _ in range(70):
            x = r.uniform(0, VL + 6) if side == 0 else r.uniform(VR - 6, W); y = r.uniform(0, H)
            if kind in ("grass", "forest", "swamp"):
                c = rgba(g1, r.uniform(1.1, 1.4))
                wrap_draw(lambda yy: [dr.line([x + k * 3, yy, x + k * 3 + r.uniform(-3, 3), yy - r.uniform(8, 16)], fill=c, width=3) for k in range(3)], y)
                if r.random() < .15: wrap_draw(lambda yy: dr.ellipse([x - 4, yy - 4, x + 4, yy + 4], fill=r.choice([(255, 240, 120, 255), (255, 255, 255, 255), (240, 150, 200, 255)])), y)
            elif kind in ("sand",):
                wrap_draw(lambda yy: dr.ellipse([x - 3, yy - 2, x + 3, yy + 2], fill=rgba(g0, .75)), y)
            elif kind in ("snow",):
                wrap_draw(lambda yy: dr.ellipse([x - 6, yy - 3, x + 6, yy + 3], fill=(255, 255, 255, 200)), y)
            else:
                s = r.uniform(3, 7)
                wrap_draw(lambda yy: dr.ellipse([x - s, yy - s * .7, x + s, yy + s * .7], fill=rgba(g1, r.uniform(.7, 1.3))), y)
    return img


def compose(i):
    name, g0, g1, r0, r1, rk, vk = MAPS[i]
    r = random.Random(1000 + i)
    g0, g1, r0, r1 = hx(g0), hx(g1), hx(r0), hx(r1)
    img = verge_layer(vk, g0, g1, r)
    road = road_layer(rk, r0, r1, r)
    # dalgalı yol kenarı maskesi (dikey döşenir)
    ys = np.arange(H)
    wl = VL + 6 * np.sin(ys / H * 2 * math.pi * 3) + 4 * np.sin(ys / H * 2 * math.pi * 7 + 1)
    wr = VR + 6 * np.sin(ys / H * 2 * math.pi * 4 + 2) + 4 * np.sin(ys / H * 2 * math.pi * 6)
    xs = np.arange(W)[None, :]
    m = ((xs > wl[:, None]) & (xs < wr[:, None])).astype(np.uint8) * 255
    road.putalpha(Image.fromarray(m))
    # yolun kenarlarında gölge (iç kenar kararır)
    d = np.minimum(xs - wl[:, None], wr[:, None] - xs)
    ao = np.clip(1 - d / 34, 0, 1) ** 2 * .45
    rd = np.array(road).astype(float); rd[..., :3] *= (1 - ao[..., None]); road = Image.fromarray(rd.astype(np.uint8))
    # bordür taşları
    sh = Image.new("RGBA", (W, H), (0, 0, 0, 0)); sd = ImageDraw.Draw(sh)
    for y in range(0, H, 4):
        sd.ellipse([wl[y] - 10, y - 4, wl[y] + 6, y + 4], fill=(0, 0, 0, 60)); sd.ellipse([wr[y] - 6, y - 4, wr[y] + 10, y + 4], fill=(0, 0, 0, 60))
    img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(4)))
    img.alpha_composite(road)
    curb = Image.new("RGBA", (W, H), (0, 0, 0, 0)); cd = ImageDraw.Draw(curb)
    ck = rgba((r1 + g1) / 2, 1.05) if vk not in ("snow",) else (240, 248, 255, 255)
    step = H / 40
    for k in range(40):
        y = k * step + 2
        for xe, yy in ((wl, y), (wr, y)):
            xi = xe[int(yy) % H]
            cd.rounded_rectangle([xi - 6, yy, xi + 6, yy + step - 4], radius=5, fill=ck, outline=rgba(ck, .55), width=2)
    img.alpha_composite(curb)
    return img.convert("RGB")


# ---------------- Yol kenarı süsleri (trees.png: 8x3 hücre, 256 px, ayak alttan 56 px) ----------------
S = 4
def cv(): im = Image.new("RGBA", (256 * S, 256 * S), (0, 0, 0, 0)); return im, ImageDraw.Draw(im)
FOOT = 200


def blob(dr, x, y, rx, ry, col, steps=10):
    for i in range(steps):
        t = i / (steps - 1); s = 1 - t * .55
        c = rgba(col, .62 + .62 * t ** 1.2)
        dr.ellipse([(x - rx * s - rx * .18 * t) * S, (y - ry * s - ry * .3 * t) * S, (x + rx * s - rx * .18 * t) * S, (y + ry * s - ry * .3 * t) * S], fill=c)


def shadow(dr, w=60):
    dr.ellipse([(128 - w) * S, (FOOT - 12) * S, (128 + w) * S, (FOOT + 10) * S], fill=(0, 0, 0, 80))


def fin(im):
    a = im.split()[3].point(lambda v: 255 if v > 160 else 0).filter(ImageFilter.MaxFilter(2 * S + 1))
    out = Image.new("RGBA", im.size, (0, 0, 0, 0)); ol = Image.new("RGBA", im.size, (30, 26, 24, 255)); ol.putalpha(a.point(lambda v: int(v * .85)))
    out.alpha_composite(ol); out.alpha_composite(im)
    return out.resize((256, 256), Image.LANCZOS)


def round_tree(leaf, trunk=(110, 72, 44), big=1.0):
    im, dr = cv(); shadow(dr, 56)
    dr.polygon([(120 * S, FOOT * S), (136 * S, FOOT * S), (133 * S, (FOOT - 70) * S), (123 * S, (FOOT - 70) * S)], fill=rgba(trunk))
    cy = FOOT - 120
    for (x, y, rr) in [(92, cy + 30, 40), (164, cy + 30, 40), (128, cy + 44, 42), (104, cy - 6, 40), (152, cy - 6, 40), (128, cy - 32, 36)]:
        blob(dr, 128 + (x - 128) * big, cy + (y - cy) * big, rr * big, rr * .92 * big, leaf)
    return fin(im)


def pine(col, snow=False, dark=False):
    im, dr = cv(); shadow(dr, 46)
    dr.rectangle([122 * S, (FOOT - 40) * S, 134 * S, FOOT * S], fill=(96, 62, 38, 255))
    for i in range(4):
        top = FOOT - 190 + i * 34; bot = top + 82; half = 30 + i * 13
        dr.polygon([(128 * S, top * S), ((128 - half) * S, bot * S), (128 * S, (bot - 8) * S)], fill=rgba(col, 1.22))
        dr.polygon([(128 * S, top * S), ((128 + half) * S, bot * S), (128 * S, (bot - 8) * S)], fill=rgba(col, .72))
        if snow:
            dr.polygon([(128 * S, top * S), ((128 - half * .5) * S, (top + 34) * S), (128 * S, (top + 26) * S), ((128 + half * .5) * S, (top + 34) * S)], fill=(245, 250, 255, 255))
    return fin(im)


def dead_tree(col=(70, 58, 52)):
    im, dr = cv(); shadow(dr, 40)
    def br(x, y, a, L, w):
        if L < 10: return
        x2, y2 = x + math.cos(a) * L, y - math.sin(a) * L
        dr.line([x * S, y * S, x2 * S, y2 * S], fill=rgba(col), width=int(w * S))
        br(x2, y2, a + .5, L * .68, w * .65); br(x2, y2, a - .45, L * .62, w * .62)
    br(128, FOOT, math.pi / 2, 70, 12)
    return fin(im)


def gravestone():
    im, dr = cv(); shadow(dr, 40)
    dr.rounded_rectangle([96 * S, (FOOT - 90) * S, 160 * S, FOOT * S], radius=30 * S, fill=(130, 132, 138, 255))
    dr.rounded_rectangle([102 * S, (FOOT - 84) * S, 150 * S, (FOOT - 4) * S], radius=26 * S, fill=(158, 160, 166, 255))
    dr.rectangle([122 * S, (FOOT - 70) * S, 132 * S, (FOOT - 30) * S], fill=(110, 112, 118, 255)); dr.rectangle([110 * S, (FOOT - 60) * S, 144 * S, (FOOT - 50) * S], fill=(110, 112, 118, 255))
    for k in range(5): dr.line([(100 + k * 12) * S, FOOT * S, (98 + k * 12) * S, (FOOT - 14) * S], fill=(90, 120, 70, 255), width=3 * S)
    return fin(im)


def cactus():
    im, dr = cv(); shadow(dr, 36); g = (80, 150, 70)
    dr.rounded_rectangle([114 * S, (FOOT - 150) * S, 142 * S, FOOT * S], radius=14 * S, fill=rgba(g))
    dr.rounded_rectangle([118 * S, (FOOT - 146) * S, 128 * S, (FOOT - 6) * S], radius=6 * S, fill=rgba(g, 1.25))
    dr.rounded_rectangle([80 * S, (FOOT - 110) * S, 100 * S, (FOOT - 60) * S], radius=10 * S, fill=rgba(g)); dr.rectangle([90 * S, (FOOT - 70) * S, 118 * S, (FOOT - 56) * S], fill=rgba(g))
    dr.rounded_rectangle([156 * S, (FOOT - 128) * S, 176 * S, (FOOT - 80) * S], radius=10 * S, fill=rgba(g)); dr.rectangle([140 * S, (FOOT - 92) * S, 166 * S, (FOOT - 78) * S], fill=rgba(g))
    dr.ellipse([120 * S, (FOOT - 160) * S, 136 * S, (FOOT - 144) * S], fill=(240, 120, 160, 255))
    return fin(im)


def palm():
    im, dr = cv(); shadow(dr, 46)
    for k in range(10):
        y = FOOT - k * 16; x = 128 + k * 2.2
        dr.ellipse([(x - 9) * S, (y - 10) * S, (x + 9) * S, (y + 4) * S], fill=(150, 110, 70, 255), outline=(110, 80, 50, 255), width=S)
    top = (150, FOOT - 166)
    for a in range(0, 360, 50):
        rad = math.radians(a); ex, ey = top[0] + math.cos(rad) * 70, top[1] + math.sin(rad) * 40 + 20
        dr.line([top[0] * S, top[1] * S, ex * S, ey * S], fill=(70, 150, 70, 255), width=12 * S)
        dr.line([top[0] * S, top[1] * S, ex * S, ey * S], fill=(110, 190, 90, 255), width=5 * S)
    return fin(im)


def column():
    im, dr = cv(); shadow(dr, 44); c = (210, 196, 160)
    dr.rectangle([100 * S, (FOOT - 20) * S, 156 * S, FOOT * S], fill=rgba(c, .85))
    dr.rectangle([108 * S, (FOOT - 130) * S, 148 * S, (FOOT - 20) * S], fill=rgba(c))
    for k in range(4): dr.line([(114 + k * 10) * S, (FOOT - 128) * S, (114 + k * 10) * S, (FOOT - 22) * S], fill=rgba(c, .8), width=2 * S)
    dr.polygon([(104 * S, (FOOT - 130) * S), (152 * S, (FOOT - 130) * S), (150 * S, (FOOT - 150) * S), (130 * S, (FOOT - 140) * S), (118 * S, (FOOT - 158) * S), (106 * S, (FOOT - 142) * S)], fill=rgba(c, 1.05))
    return fin(im)


def rock_spire(col):
    im, dr = cv(); shadow(dr, 56)
    dr.polygon([(84 * S, FOOT * S), (110 * S, (FOOT - 150) * S), (132 * S, (FOOT - 170) * S), (150 * S, (FOOT - 120) * S), (176 * S, FOOT * S)], fill=rgba(col))
    dr.polygon([(84 * S, FOOT * S), (110 * S, (FOOT - 150) * S), (132 * S, (FOOT - 170) * S), (126 * S, FOOT * S)], fill=rgba(col, 1.2))
    dr.polygon([(150 * S, FOOT * S), (176 * S, FOOT * S), (190 * S, (FOOT - 40) * S), (166 * S, (FOOT - 60) * S)], fill=rgba(col, .9))
    return fin(im)


def crystal(col):
    im, dr = cv(); shadow(dr, 44)
    for (x, h, w, a) in [(110, 120, 22, -.2), (140, 160, 26, .1), (162, 90, 18, .35), (92, 70, 16, -.45)]:
        tx, ty = x + math.sin(a) * h, FOOT - h
        dr.polygon([((x - w) * S, FOOT * S), ((tx - w * .7) * S, (ty + 20) * S), (tx * S, ty * S), ((tx + w * .7) * S, (ty + 20) * S), ((x + w) * S, FOOT * S)], fill=rgba(col))
        dr.polygon([((x - w) * S, FOOT * S), ((tx - w * .7) * S, (ty + 20) * S), (tx * S, ty * S), (x * S, FOOT * S)], fill=rgba(col, 1.35))
    glow = Image.new("RGBA", im.size, (0, 0, 0, 0)); ImageDraw.Draw(glow).ellipse([60 * S, (FOOT - 140) * S, 200 * S, (FOOT + 10) * S], fill=rgba(col, 1.3, 70))
    im = Image.alpha_composite(glow.filter(ImageFilter.GaussianBlur(14 * S)), im)
    return fin(im)


def lamp():
    im, dr = cv(); shadow(dr, 30)
    dr.rectangle([124 * S, (FOOT - 170) * S, 132 * S, FOOT * S], fill=(70, 74, 80, 255))
    dr.line([128 * S, (FOOT - 168) * S, 160 * S, (FOOT - 150) * S], fill=(70, 74, 80, 255), width=7 * S)
    dr.polygon([(150 * S, (FOOT - 150) * S), (172 * S, (FOOT - 150) * S), (166 * S, (FOOT - 136) * S), (156 * S, (FOOT - 136) * S)], fill=(90, 94, 100, 255))
    dr.rectangle([96 * S, (FOOT - 40) * S, 150 * S, FOOT * S], fill=(120, 110, 100, 255), outline=(80, 74, 68, 255), width=2 * S)  # yıkık duvar
    for k in range(3): dr.line([96 * S, (FOOT - 30 + k * 10) * S, 150 * S, (FOOT - 30 + k * 10) * S], fill=(90, 82, 74, 255), width=S)
    return fin(im)


def pipes():
    im, dr = cv(); shadow(dr, 50); c = (120, 110, 90)
    dr.rectangle([96 * S, (FOOT - 180) * S, 124 * S, FOOT * S], fill=rgba(c)); dr.rectangle([96 * S, (FOOT - 180) * S, 106 * S, FOOT * S], fill=rgba(c, 1.25))
    for k in range(4): dr.rectangle([92 * S, (FOOT - 170 + k * 44) * S, 128 * S, (FOOT - 162 + k * 44) * S], fill=(170, 120, 40, 255))
    dr.rectangle([130 * S, (FOOT - 60) * S, 176 * S, FOOT * S], fill=(90, 88, 84, 255), outline=(60, 60, 60, 255), width=2 * S)
    sm = Image.new("RGBA", im.size, (0, 0, 0, 0)); sd = ImageDraw.Draw(sm)
    for k in range(3): sd.ellipse([(100 + k * 10 - 16) * S, (FOOT - 200 - k * 22 - 16) * S, (100 + k * 10 + 16) * S, (FOOT - 200 - k * 22 + 16) * S], fill=(200, 200, 200, 150))
    im = Image.alpha_composite(im, sm.filter(ImageFilter.GaussianBlur(3 * S)))
    return fin(im)


def skull_rock():
    im, dr = cv(); shadow(dr, 50)
    blob(dr, 128, FOOT - 46, 56, 46, (190, 184, 168))
    for x in (110, 146): dr.ellipse([(x - 12) * S, (FOOT - 70) * S, (x + 12) * S, (FOOT - 46) * S], fill=(40, 34, 30, 255))
    dr.polygon([(122 * S, (FOOT - 38) * S), (134 * S, (FOOT - 38) * S), (128 * S, (FOOT - 28) * S)], fill=(40, 34, 30, 255))
    for k in range(4): dr.rectangle([(110 + k * 10) * S, (FOOT - 18) * S, (116 + k * 10) * S, (FOOT - 8) * S], fill=(230, 226, 210, 255))
    return fin(im)


def trees_for_maps():
    return [
        round_tree((76, 150, 58)), pine((44, 100, 66)), round_tree((120, 170, 70)), dead_tree((60, 70, 56)),
        gravestone(), palm(), cactus(), column(),
        rock_spire((122, 112, 98)), pine((70, 96, 100)), pine((80, 120, 100), snow=True), crystal((140, 210, 240)),
        dead_tree((40, 34, 32)), rock_spire((60, 44, 40)), lamp(), pipes(),
        dead_tree((96, 70, 120)), skull_rock(), crystal((90, 220, 255)), crystal((170, 100, 255)),
        round_tree((214, 132, 52)), round_tree((200, 70, 60)), pine((52, 116, 70)), round_tree((96, 160, 62)),
    ]


# ---------------- Kapı parçaları (gate.png: 512x256; sol 384x128 enerji paneli, sağ 128x256 direk) ----------------
def gate_sheet():
    sheet = Image.new("RGBA", (512, 256), (0, 0, 0, 0))
    # panel: beyaz (renklendirilir): kenarlar parlak, ortası yarı saydam, çapraz parıltı çizgileri
    pw, ph = 384, 128
    y = np.linspace(-1, 1, ph)[:, None]; x = np.linspace(-1, 1, pw)[None, :]
    a = .38 + .62 * np.abs(y) ** 6
    stripes = (np.sin((x * 14 + y * 4) * math.pi) > .85) * .25
    a = np.clip(a + stripes, 0, 1)
    fade = np.clip((1 - np.abs(x)) * 14, 0, 1)
    pan = np.dstack([np.full((ph, pw), 255)] * 3 + [a * fade * 255]).astype(np.uint8)
    sheet.alpha_composite(Image.fromarray(pan, "RGBA"), (0, 0))
    # direk: taş sütun + üstte küre (küre beyaz, renklendirilmez; direk kendi rengiyle)
    im = Image.new("RGBA", (128 * 2, 256 * 2), (0, 0, 0, 0)); dr = ImageDraw.Draw(im)
    dr.ellipse([40, 470, 216, 510], fill=(0, 0, 0, 90))
    dr.rounded_rectangle([70, 420, 186, 492], radius=10, fill=(120, 112, 104, 255))
    dr.rounded_rectangle([88, 150, 168, 430], radius=10, fill=(170, 162, 150, 255))
    dr.rounded_rectangle([88, 150, 116, 430], radius=10, fill=(205, 198, 186, 255))
    for k in range(5): dr.line([90, 190 + k * 50, 166, 190 + k * 50], fill=(130, 122, 112, 255), width=4)
    dr.rounded_rectangle([74, 120, 182, 160], radius=8, fill=(120, 112, 104, 255))
    dr.ellipse([84, 40, 172, 128], fill=(255, 255, 255, 255))
    dr.ellipse([100, 52, 136, 82], fill=(255, 255, 255, 255))
    a2 = im.split()[3].point(lambda v: 255 if v > 160 else 0).filter(ImageFilter.MaxFilter(7))
    out = Image.new("RGBA", im.size, (0, 0, 0, 0)); ol = Image.new("RGBA", im.size, (30, 26, 24, 255)); ol.putalpha(a2.point(lambda v: int(v * .85)))
    out.alpha_composite(ol); out.alpha_composite(im)
    sheet.alpha_composite(out.resize((128, 256), Image.LANCZOS), (384, 0))
    return sheet


if __name__ == "__main__":
    prev = sys.argv[1] if len(sys.argv) > 1 else None
    bgs = [compose(i) for i in range(len(MAPS))]
    trees = trees_for_maps()
    if prev:
        s = Image.new("RGB", (180 * 10, 240 * 2 + 128 * 3), (40, 40, 40))
        for i, b in enumerate(bgs): s.paste(b.resize((180, 240)), ((i % 10) * 180, (i // 10) * 240))
        for i, t in enumerate(trees): s.paste(Image.new("RGB", (128, 128), (90, 120, 80)), ((i % 8) * 128, 480 + (i // 8) * 128)); s.paste(t.resize((128, 128)), ((i % 8) * 128, 480 + (i // 8) * 128), t.resize((128, 128)))
        g = gate_sheet(); s.paste(g, (1100, 520), g)
        s.save(prev, quality=88); print("önizleme")
    else:
        for i, b in enumerate(bgs): b.resize((360, 480), Image.LANCZOS).save(os.path.join(OUT, f"bg_m{i:02d}.png"))
        sheet = Image.new("RGBA", (256 * 8, 256 * 3), (0, 0, 0, 0))
        for i, t in enumerate(trees): sheet.alpha_composite(t, ((i % 8) * 256, (i // 8) * 256))
        sheet.save(os.path.join(OUT, "trees.png"))
        gate_sheet().save(os.path.join(OUT, "gate.png"))
        print("ok")
