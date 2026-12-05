# Karargâh görselleri (Art/bld/hq_t1..t5.png): dokulu izometrik kale, kademe kademe büyür.
# Çalıştırma: python Tools/artgen/gen_hq.py [önizleme.png]
import os, sys
from PIL import Image
import iso
from iso import P, box, hip_roof, cyl_tower, crenels, flag, banner, plate, bricks, finish

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Art", "bld")
WIN = (255, 210, 110, 255)


def stone(base, bw=30, bh=15):
    return lambda w, h, s: bricks(w, h, base, bw=bw, bh=bh, seed=s)


def wall_run(c, x0, y0, x1, y1, z, base):
    box(c, x0, y0, x1, y1, 0, z, stone(base, 24, 12), top=base, seed=int(x0 + y0))
    crenels(c, x0, y0, x1, y1, z, base, step=26, h=14, d=10)


def keep(c, s, z, base, roof, wins=2, door=True, roof_h=None, seed=1):
    box(c, -s, -s, s, s, 0, z, stone(base), win=(wins, WIN), door=door, seed=seed)
    return hip_roof(c, -s, -s, s, s, z, roof_h or s * 1.7, roof, over=12, seed=seed + 4)


def t1():
    c = iso.Image.new("RGBA", (iso.W, iso.H), (0, 0, 0, 0)); plate(c)
    sand, red = (200, 172, 128), (178, 66, 48)
    ap = keep(c, 80, 196, sand, red, wins=2, roof_h=150)
    box(c, -60, 86, 44, 190, 0, 108, stone(sand), win=(2, WIN), seed=5)
    hip_roof(c, -60, 86, 44, 190, 108, 80, red, over=12, seed=9)
    flag(c, ap[0], ap[1] + 4, 70, (60, 110, 200))
    return finish(c)


def t2():
    c = iso.Image.new("RGBA", (iso.W, iso.H), (0, 0, 0, 0)); plate(c)
    st, blue = (186, 176, 158), (58, 96, 176)
    ap = keep(c, 80, 236, st, blue, wins=2, roof_h=156, seed=2)
    wall_run(c, 80, -80, 136, -44, 110, st)
    box(c, -60, 88, 40, 186, 0, 106, stone(st), win=(2, WIN), seed=6)
    hip_roof(c, -60, 88, 40, 186, 106, 78, blue, over=12, seed=12)
    tp = cyl_tower(c, 150, -50, 42, 0, 292, st, blue, seed=21)
    flag(c, ap[0], ap[1] + 4, 74, (220, 60, 50))
    flag(c, tp[0], tp[1] + 4, 56, (60, 110, 200), size=46)
    return finish(c)


def t3():
    c = iso.Image.new("RGBA", (iso.W, iso.H), (0, 0, 0, 0)); plate(c)
    st, blue = (190, 182, 166), (52, 90, 178)
    t_back = cyl_tower(c, -110, -110, 32, 0, 220, st, blue, seed=30)
    wall_run(c, -110, -126, 110, -100, 96, st)
    wall_run(c, -126, -110, -100, 110, 96, st)
    ap = keep(c, 68, 220, st, blue, wins=2, roof_h=140, seed=3)
    iso_l = P(-68, 68, 0)
    wall_run(c, 100, -110, 126, 110, 96, st)
    wall_run(c, -110, 100, 110, 126, 96, st)
    tr = cyl_tower(c, 130, -110, 36, 0, 262, st, blue, seed=31)
    tl = cyl_tower(c, -110, 130, 36, 0, 262, st, blue, seed=32)
    banner(c, P(-20, 68, 180)[0], P(-20, 68, 180)[1], 36, 70, (200, 50, 46))
    banner(c, P(68, 20, 180)[0], P(68, 20, 180)[1], 36, 70, (200, 50, 46))
    flag(c, ap[0], ap[1] + 4, 80, (220, 60, 50))
    flag(c, tr[0], tr[1] + 4, 56, (60, 110, 200), size=46); flag(c, tl[0], tl[1] + 4, 56, (60, 110, 200), size=46)
    return finish(c)


def castle(c, st, roof, keep_z, tower_z, wall_z, spire=False, gold_trim=False):
    R = 150
    cyl_tower(c, -R, -R, 36, 0, tower_z, st, roof, seed=40)
    wall_run(c, -R, -R - 14, R, -R + 14, wall_z, st)
    wall_run(c, -R - 14, -R, -R + 14, R, wall_z, st)
    ap = keep(c, 74, keep_z, st, roof, wins=3, roof_h=150, seed=4)
    if spire:
        ap2 = cyl_tower(c, 0, 0, 26, keep_z + 60, keep_z + 170, st, roof, roof_h=150, seed=48)
        ap = ap2
    wall_run(c, R - 14, -R, R + 14, R, wall_z, st)
    wall_run(c, -R, R - 14, R, R + 14, wall_z, st)
    # kapı (sol-ön surda)
    gx = P(-10, R + 14, 0)
    d = iso.ImageDraw.Draw(c)
    d.polygon([P(-40, R + 14, 0), P(20, R + 14, 0), P(20, R + 14, 70), P(-10, R + 14, 92), P(-40, R + 14, 70)], fill=(70, 50, 36, 255))
    for i in range(5):
        x = -36 + i * 13; d.line([P(x, R + 14, 2), P(x, R + 14, 74 + (8 if 1 <= i <= 3 else 0))], fill=(40, 30, 24, 255), width=3)
    trs = [cyl_tower(c, R, -R, 40, 0, tower_z + 20, st, roof, seed=41), cyl_tower(c, -R, R, 40, 0, tower_z + 20, st, roof, seed=42)]
    trs.append(cyl_tower(c, R, R, 44, 0, tower_z + 40, st, roof, seed=43))
    for x in (-60, 40):
        banner(c, P(x, R + 14, wall_z - 6)[0], P(x, R + 14, wall_z - 6)[1], 30, 56, (200, 50, 46), emblem=(240, 200, 80))
    flag(c, ap[0], ap[1] + 4, 90, (220, 60, 50), size=70)
    for t in trs: flag(c, t[0], t[1] + 4, 56, (60, 110, 200) if not gold_trim else (220, 60, 50), size=44)


def t4():
    c = iso.Image.new("RGBA", (iso.W, iso.H), (0, 0, 0, 0)); plate(c)
    castle(c, (188, 182, 170), (50, 86, 172), 250, 210, 110)
    return finish(c)


def t5():
    c = iso.Image.new("RGBA", (iso.W, iso.H), (0, 0, 0, 0)); plate(c, top=(176, 168, 150))
    castle(c, (230, 226, 214), (214, 168, 58), 270, 230, 120, spire=True, gold_trim=True)
    return finish(c, glow=(255, 220, 120))


if __name__ == "__main__":
    tiers = [t1(), t2(), t3(), t4(), t5()]
    if len(sys.argv) > 1:
        sheet = Image.new("RGBA", (512 * 5, 768), (80, 120, 70, 255))
        for i, t in enumerate(tiers): sheet.alpha_composite(t, (i * 512, 0))
        sheet.convert("RGB").resize((1280, 384)).save(sys.argv[1]); print("önizleme", sys.argv[1])
    else:
        for i, t in enumerate(tiers): t.save(os.path.join(OUT, f"hq_t{i + 1}.png"))
        print("ok")
