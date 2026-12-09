# Google Play Games başarım paketi üretir: oyundaki 13 başarım × 3 kademe (Bronz/Gümüş/Altın) = 39 başarım.
# Çıktı (bu klasöre):
#   achievements_import.zip  -> Play Console > Play Games Services > Başarımlar > Başarımları içe aktar
#   achievements_map.txt     -> oyun anahtarı ve İngilizce ad (derleme, Play Console kimlikleriyle eşlerken kullanır)
#   preview.png              -> simgelerin önizlemesi
# Varsayılan dil İngilizce (en-US), Türkçe (tr-TR) çeviri olarak eklenir.
# Kademeler Assets/Scripts/Core/Meta/Achievements.cs'ten okunur. Kullanım: python Tools/release/play_games/make_achievements.py
import re, os, io, math, zipfile
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Assets', 'Scripts', 'Core', 'Meta', 'Achievements.cs'))

EN = {  # id: (İngilizce ad, açıklama, tekil açıklama)
    'kills':   ('Zombie Hunter', 'Kill {n} zombies', None),
    'levels':  ('End of the Road', 'Clear {n} levels', None),
    'stars':   ('Star Collector', 'Collect {n} stars', None),
    'bosses':  ('Boss Slayer', 'Defeat {n} bosses or elites', None),
    'tower':   ('Tower Conqueror', 'Reach floor {n} in Tower Climb', None),
    'hunt':    ('Boss Hunter', 'Deal {n}% damage to the boss in Boss Hunt', None),
    'surv':    ('Survivor', 'Reach wave {n} in Survival', None),
    'gates':   ('Gate Master', 'Pass through {n} good gates', None),
    'jackpot': ('Lucky Dice', "Hit the jackpot {n} times with Cem's dice", "Hit the jackpot with Cem's dice"),
    'turret':  ('Engineering', 'Deploy {n} turrets with Deniz', None),
    'league':  ('League Star', 'Reach the {L} League', None),
    'heroes':  ('Collector', 'Unlock {n} heroes', None),
    'hq':      ('Master Builder', 'Upgrade the Headquarters to level {n}', None),
}
TR = {
    'kills': '{n} zombi öldür', 'levels': '{n} bölüm geç', 'stars': '{n} yıldız topla', 'bosses': '{n} patron ya da elit yen',
    'tower': "Kule Tırmanışı'nda {n}. kata ulaş", 'hunt': "Patron Avı'nda patrona %{n} hasar ver",
    'surv': "Hayatta Kalma'da {n}. dalgaya ulaş", 'gates': '{n} iyi kapıdan geç', 'jackpot': "Cem'in zarıyla {n} kez büyük ikramiye kazan",
    'turret': 'Deniz ile {n} taret kur', 'league': "{L} Ligi'ne yüksel", 'heroes': '{n} kahraman aç', 'hq': "Karargâh'ı {n}. seviyeye çıkar",
}
LEAGUE_EN = ['Bronze', 'Silver', 'Gold', 'Crystal', 'Champion', 'Legend']
LEAGUE_TR = ['Bronz', 'Gümüş', 'Altın', 'Kristal', 'Şampiyon', 'Efsane']
TIER_EN, TIER_TR = ['Bronze', 'Silver', 'Gold'], ['Bronz', 'Gümüş', 'Altın']
POINTS = [5, 15, 30]
TIER_RGB = [(196, 124, 62), (201, 211, 219), (242, 194, 48)]

def parse():
    src = io.open(SRC, encoding='utf-8-sig').read()
    return [(m.group(1), m.group(2), [int(x) for x in m.group(3).split(',')])
            for m in re.finditer(r'new Def \{ id = "(\w+)", name = Dil\.T\("([^"]+)"\).*?tiers = new\[\] \{ ([\d, ]+) \}', src)]

def num(n, lang):
    s = f'{n:,}'
    return s.replace(',', '.') if lang == 'tr' else s.replace(',', ' ')

def desc(i, n, lang):
    if i == 'league':
        return (EN[i][1] if lang == 'en' else TR[i]).replace('{L}', (LEAGUE_EN if lang == 'en' else LEAGUE_TR)[n])
    if lang == 'en':
        s = EN[i][2] if (n == 1 and EN[i][2]) else EN[i][1]
    else:
        s = "Cem'in zarıyla büyük ikramiye kazan" if (i == 'jackpot' and n == 1) else TR[i]
    return s.replace('{n}', num(n, lang))

S = 1024
def star(d, cx, cy, r, fill, k=.45, rot=-90):
    d.polygon([(cx + (r if j % 2 == 0 else r * k) * math.cos(math.radians(rot + j * 36)),
                cy + (r if j % 2 == 0 else r * k) * math.sin(math.radians(rot + j * 36))) for j in range(10)], fill=fill)

def emblem(d, i, c, dark):
    cx, cy = S / 2, S / 2 - 20
    if i == 'kills':
        for sgn in (-1, 1):
            a = math.radians(45 * sgn); dx, dy = math.sin(a), -math.cos(a); L, w = 440, 64
            pts = [(cx + dx * t + (-dy) * s, cy + dy * t + dx * s) for t, s in ((-L / 2 + 60, -w / 2), (L / 2, -w / 2 + 10), (L / 2 + 70, 0), (L / 2, w / 2 - 10), (-L / 2 + 60, w / 2))]
            d.polygon(pts, fill=c)
            gx, gy = cx - dx * L * .3, cy - dy * L * .3
            d.line([(gx - dy * 95, gy + dx * 95), (gx + dy * 95, gy - dx * 95)], fill=c, width=50)
            hx, hy = cx - dx * L * .47, cy - dy * L * .47
            d.line([(gx, gy), (hx, hy)], fill=c, width=40)
            d.ellipse([hx - 36, hy - 36, hx + 36, hy + 36], fill=c)
    elif i == 'levels':
        d.rectangle([cx - 150, cy - 230, cx - 118, cy + 230], fill=c)
        d.polygon([(cx - 118, cy - 230), (cx + 200, cy - 140), (cx - 118, cy - 40)], fill=c)
        d.ellipse([cx - 210, cy + 200, cx - 60, cy + 255], fill=c)
    elif i == 'stars':
        star(d, cx, cy, 255, c)
    elif i == 'bosses':
        d.ellipse([cx - 200, cy - 230, cx + 200, cy + 130], fill=c)
        d.rectangle([cx - 120, cy + 60, cx + 120, cy + 220], fill=c)
        for ex in (-85, 85): d.ellipse([cx + ex - 60, cy - 80, cx + ex + 60, cy + 40], fill=dark)
        d.polygon([(cx, cy + 50), (cx - 35, cy + 110), (cx + 35, cy + 110)], fill=dark)
        for tx in (-60, 0, 60): d.rectangle([cx + tx - 10, cy + 150, cx + tx + 10, cy + 220], fill=dark)
    elif i == 'tower':
        d.rectangle([cx - 140, cy - 150, cx + 140, cy + 240], fill=c)
        for bx in (-140, -40, 60): d.rectangle([cx + bx, cy - 230, cx + bx + 80, cy - 150], fill=c)
        d.rectangle([cx - 50, cy + 110, cx + 50, cy + 240], fill=dark); d.ellipse([cx - 50, cy + 60, cx + 50, cy + 160], fill=dark)
        d.rectangle([cx - 25, cy - 70, cx + 25, cy + 10], fill=dark)
    elif i == 'hunt':
        for r, col in ((250, c), (190, dark), (130, c), (70, dark), (28, c)): d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col)
    elif i == 'surv':
        r = 125
        d.ellipse([cx - 2 * r + 10, cy - 200, cx + 10, cy - 200 + 2 * r], fill=c)
        d.ellipse([cx - 10, cy - 200, cx + 2 * r - 10, cy - 200 + 2 * r], fill=c)
        d.polygon([(cx - 2 * r + 18, cy - 40), (cx + 2 * r - 18, cy - 40), (cx, cy + 240)], fill=c)
    elif i == 'gates':
        d.rectangle([cx - 230, cy - 120, cx - 160, cy + 240], fill=c); d.rectangle([cx + 160, cy - 120, cx + 230, cy + 240], fill=c)
        d.pieslice([cx - 230, cy - 340, cx + 230, cy + 100], 180, 360, fill=c)
        d.pieslice([cx - 160, cy - 270, cx + 160, cy + 30], 180, 360, fill=dark)
        d.polygon([(cx - 40, cy + 150), (cx + 60, cy - 30), (cx + 60, cy + 60), (cx + 140, cy + 60), (cx + 40, cy + 230), (cx + 40, cy + 150)], fill=c)
    elif i == 'jackpot':
        d.rounded_rectangle([cx - 210, cy - 210, cx + 210, cy + 210], radius=60, fill=c)
        for px, py in ((-1, -1), (1, -1), (0, 0), (-1, 1), (1, 1), (-1, 0), (1, 0)):
            d.ellipse([cx + px * 110 - 38, cy + py * 110 - 38, cx + px * 110 + 38, cy + py * 110 + 38], fill=dark)
    elif i == 'turret':
        d.rounded_rectangle([cx - 210, cy + 90, cx + 210, cy + 230], radius=30, fill=c)
        d.pieslice([cx - 160, cy - 110, cx + 160, cy + 210], 180, 360, fill=c)
        d.polygon([(cx - 10, cy - 20), (cx + 230, cy - 190), (cx + 260, cy - 145), (cx + 30, cy + 25)], fill=c)
        d.ellipse([cx - 45, cy - 5, cx + 45, cy + 85], fill=dark)
    elif i == 'league':
        d.polygon([(cx - 240, cy + 150), (cx - 260, cy - 160), (cx - 120, cy - 20), (cx, cy - 220), (cx + 120, cy - 20), (cx + 260, cy - 160), (cx + 240, cy + 150)], fill=c)
        d.rectangle([cx - 240, cy + 170, cx + 240, cy + 230], fill=c)
        for bx in (-260, 0, 260):
            by = cy - (220 if bx == 0 else 160); d.ellipse([cx + bx - 35, by - 35, cx + bx + 35, by + 35], fill=c)
    elif i == 'heroes':
        for bx, s2 in ((-170, .8), (170, .8), (0, 1)):
            hr = 75 * s2; up = 0 if bx else 30
            d.ellipse([cx + bx - hr, cy - 120 * s2 - hr - up, cx + bx + hr, cy - 120 * s2 + hr - up], fill=c)
            d.pieslice([cx + bx - 150 * s2, cy - 20 * s2 - up, cx + bx + 150 * s2, cy + 280 * s2 - up], 180, 360, fill=c)
    elif i == 'hq':
        d.polygon([(cx, cy - 250), (cx + 260, cy - 40), (cx - 260, cy - 40)], fill=c)
        d.rectangle([cx - 200, cy - 40, cx + 200, cy + 230], fill=c)
        d.rectangle([cx - 55, cy + 80, cx + 55, cy + 230], fill=dark)
        d.rectangle([cx - 160, cy + 10, cx - 90, cy + 80], fill=dark); d.rectangle([cx + 90, cy + 10, cx + 160, cy + 80], fill=dark)

def icon(i, t):
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    rim = TIER_RGB[t]
    d.ellipse([20, 20, S - 20, S - 20], fill=tuple(int(v * .55) for v in rim) + (255,))
    d.ellipse([44, 44, S - 44, S - 44], fill=rim + (255,))
    # iç disk: üstten alta koyulaşan gece mavisi (opak, karıştırma gerektirmez)
    disc = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dd = ImageDraw.Draw(disc)
    for y in range(92, S - 92):
        f = (y - 92) / (S - 184)
        dd.line([(0, y), (S, y)], fill=(int(46 - 30 * f), int(70 - 44 * f), int(112 - 66 * f), 255))
    mask = Image.new('L', (S, S), 0); ImageDraw.Draw(mask).ellipse([92, 92, S - 92, S - 92], fill=255)
    im.paste(disc, (0, 0), mask)
    d = ImageDraw.Draw(im)
    emblem(d, i, rim + (255,), (22, 34, 60, 255))
    for k in range(t + 1): star(d, S / 2 + (k - t / 2) * 110, S - 160, 56, (255, 255, 255, 255))
    return im.resize((512, 512), Image.LANCZOS)

def main():
    defs = parse()
    assert len(defs) == 13, f'beklenen 13 başarım, bulunan {len(defs)}'
    meta, loc, icons, mapping, files = [], [], [], [], {}
    order = 0
    for i, tr_name, tiers in defs:
        for t in range(3):
            order += 1; n = tiers[t]
            name_en, name_tr = f'{EN[i][0]} - {TIER_EN[t]}', f'{tr_name} - {TIER_TR[t]}'
            d_en, d_tr = desc(i, n, 'en'), desc(i, n, 'tr')
            for s in (name_en, name_tr, d_en, d_tr): assert ',' not in s, s
            meta.append(f'{name_en},{d_en},False,,Revealed,{POINTS[t]},{order}')
            loc.append(f'{name_en},{name_tr},{d_tr},tr-TR')
            fn = f'ach_{i}_{t + 1}.png'; icons.append(f'{name_en},{fn}')
            buf = io.BytesIO(); icon(i, t).save(buf, 'PNG', optimize=True); files[fn] = buf.getvalue()
            mapping.append(f'{i}{t}\t{name_en}')
    total = sum(POINTS) * len(defs); assert total <= 1000, total
    z = os.path.join(HERE, 'achievements_import.zip')
    with zipfile.ZipFile(z, 'w', zipfile.ZIP_DEFLATED) as zf:
        zf.writestr('AchievementsMetadata.csv', '\n'.join(meta) + '\n')
        zf.writestr('AchievementsLocalizations.csv', '\n'.join(loc) + '\n')
        zf.writestr('AchievementsIconsMappings.csv', '\n'.join(icons) + '\n')
        for fn, b in files.items(): zf.writestr(fn, b)
    io.open(os.path.join(HERE, 'achievements_map.txt'), 'w', encoding='utf-8', newline='\n').write(
        '# oyun anahtarı (başarım id + kademe 0-2) <TAB> Play Console İngilizce adı\n' + '\n'.join(mapping) + '\n')
    prev = Image.new('RGBA', (13 * 132, 3 * 132), (30, 30, 36, 255))
    for c, (i, _, _) in enumerate(defs):
        for t in range(3):
            im = Image.open(io.BytesIO(files[f'ach_{i}_{t + 1}.png'])).resize((128, 128), Image.LANCZOS)
            prev.paste(im, (c * 132 + 2, t * 132 + 2), im)
    prev.save(os.path.join(HERE, 'preview.png'))
    print(f'{len(meta)} başarım, toplam {total} puan -> {os.path.getsize(z) // 1024} KB')
    # skor tabloları (Play Console'da elle 3 tane oluşturulur; simgeleri ve eşleme dosyası buradan)
    lb_dir = os.path.join(HERE, 'leaderboard_icons'); os.makedirs(lb_dir, exist_ok=True)
    rows = []
    for key, en, tr, emb in LEADERBOARDS:
        icon(emb, 2).save(os.path.join(lb_dir, f'leaderboard_{key}.png'), optimize=True)
        rows.append(f'{key}\t{en}')
    io.open(os.path.join(HERE, 'leaderboards_map.txt'), 'w', encoding='utf-8', newline='\n').write(
        '# oyun anahtarı <TAB> Play Console İngilizce adı (skor tabloları)\n' + '\n'.join(rows) + '\n')
    print(f'{len(rows)} skor tablosu simgesi -> leaderboard_icons/')

LEADERBOARDS = [  # anahtar, İngilizce ad, Türkçe ad, simge
    ('tower', 'Tower Climb', 'Kule Tırmanışı', 'tower'),
    ('surv', 'Survival', 'Hayatta Kalma', 'surv'),
    ('stars', 'Total Stars', 'Toplam Yıldız', 'stars'),
    ('weekly', 'Weekly Challenge', 'Haftalık Meydan Okuma', 'hunt'),
]

if __name__ == '__main__': main()
