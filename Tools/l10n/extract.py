# Çevrilecek metinleri toplar: Dil.T("…") / Dil.F("…") içindeki Türkçe metinler + Cloud klasöründeki oyuncuya görünen mesajlar.
# Çıktı: Tools/l10n/missing.txt (Assets/Resources/Lang/en.txt'te karşılığı olmayanlar, "Türkçe<TAB>" biçiminde).
# Kullanım: python Tools/l10n/extract.py   (en.txt'teki artık kullanılmayan satırları da sayar)
import re, os, io, sys
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
SCRIPTS = os.path.join(ROOT, 'Assets', 'Scripts')
EN = os.path.join(ROOT, 'Assets', 'Resources', 'Lang', 'en.txt')
CALL = re.compile(r'Dil\.[TF]\("((?:[^"\\\n]|\\.)*)"')
LIT = re.compile(r'"((?:[^"\\\n]|\\.)*)"')
TR = re.compile('[ÇĞİÖŞÜçğıöşü]')

def unesc(s):
    return re.sub(r'\\(u[0-9a-fA-F]{4}|.)', lambda m: chr(int(m.group(1)[1:], 16)) if m.group(1)[0] == 'u' and len(m.group(1)) == 5 else {'n': '\n', 't': '\t', '"': '"', '\\': '\\', '0': '\0'}.get(m.group(1), m.group(1)), s)

def esc(s):
    return s.replace('\n', '\\n').replace('\t', '\\t')

keys = {}
for d, ds, fs in os.walk(SCRIPTS):
    for f in fs:
        if not f.endswith('.cs'): continue
        p = os.path.join(d, f)
        cloud = os.sep + 'Cloud' + os.sep in p
        for no, line in enumerate(io.open(p, encoding='utf-8-sig'), 1):
            if line.strip().startswith('//'): continue
            for m in CALL.finditer(line):
                keys.setdefault(unesc(m.group(1)), f'{f}:{no}')
            if cloud and 'Debug.' not in line:
                for m in LIT.finditer(line):
                    t = unesc(m.group(1))
                    if TR.search(t) or re.search(r'[A-Za-z]{3,} [a-z]{3,}', t):
                        if not re.fullmatch(r'[a-z0-9_:\.\-/]+', t): keys.setdefault(t, f'{f}:{no}')

have = {}
if os.path.exists(EN):
    for line in io.open(EN, encoding='utf-8-sig'):
        line = line.rstrip('\r\n')
        if not line or line.startswith('#') or '\t' not in line: continue
        a, b = line.split('\t', 1)
        have[a.replace('\\n', '\n').replace('\\t', '\t')] = b

missing = [k for k in keys if k not in have]
unused = [k for k in have if k not in keys]
with io.open(os.path.join(HERE, 'missing.txt'), 'w', encoding='utf-8', newline='\n') as o:
    for k in missing: o.write(esc(k) + '\t\n')
print(f'metin {len(keys)}, ceviri {len(have)}, eksik {len(missing)}, kullanilmayan {len(unused)}')
if '--unused' in sys.argv:
    for k in unused: print('  -', esc(k))
