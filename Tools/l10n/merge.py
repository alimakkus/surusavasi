# Çeviri parçalarını birleştirir: missing.txt'in N. satırı (Türkçe) ile parça dosyalarındaki N. satır (İngilizce) eşleşir.
# Kullanım: python Tools/l10n/merge.py parca1.txt [parca2.txt ...]   (parçalar sırayla missing.txt'i izler)
# Denetimler: satır sayısı, {0} yer tutucuları ve <color>/<b>/<size> etiketleri aynı olmalı.
import re, os, io, sys
HERE = os.path.dirname(os.path.abspath(__file__))
EN = os.path.normpath(os.path.join(HERE, '..', '..', 'Assets', 'Resources', 'Lang', 'en.txt'))
src = [l.rstrip('\n').rstrip('\t') for l in io.open(os.path.join(HERE, 'missing.txt'), encoding='utf-8')]
tr_all = []
for p in sys.argv[1:]:
    tr_all += [l.rstrip('\r\n') for l in io.open(p, encoding='utf-8-sig')]
if len(tr_all) > len(src): print('FAZLA satir', len(tr_all), '>', len(src)); sys.exit(1)
ph = re.compile(r'\{\d+(?:[:,][^}]*)?\}')
tag = re.compile(r'</?(?:color|b|i|size)\b[^>]*>')
bad = 0; out = []
for i, en in enumerate(tr_all):
    tr = src[i]
    if sorted(ph.findall(tr)) != sorted(ph.findall(en)):
        print(f'{i+1}: yer tutucu farkli\n  TR {tr}\n  EN {en}'); bad += 1; continue
    if sorted(re.sub(r'=[^>]*', '', t) for t in tag.findall(tr)) != sorted(re.sub(r'=[^>]*', '', t) for t in tag.findall(en)):
        print(f'{i+1}: etiket farkli\n  TR {tr}\n  EN {en}'); bad += 1; continue
    if not en.strip(): print(f'{i+1}: bos'); bad += 1; continue
    out.append(tr + '\t' + en)
if bad: print('HATA', bad); sys.exit(1)
os.makedirs(os.path.dirname(EN), exist_ok=True)
new = not os.path.exists(EN)
with io.open(EN, 'a', encoding='utf-8', newline='\n') as o:
    if new: o.write('# Sürü Savaşı İngilizce çeviri tablosu: Türkçe<TAB>English. Tools/l10n/extract.py eksikleri listeler.\n')
    for l in out: o.write(l + '\n')
print('eklendi', len(out), 'kalan', len(src) - len(out))
