# Türkçe metinleri Dil.T("…") / Dil.F("…", …) ile sarar. Kullanım: python Tools/l10n/wrap.py [--dry] [dosya ...]
# Atlananlar: yorumlar, Debug kayıtları, sabitler (const, case), öznitelikler, kimlik benzeri metinler (gold, bld_x),
# kaynak yolları, Java çağrıları, Cloud klasörü (ayrı derleme) ve sunucuyla ortak GemLedger.cs.
# Zaten sarılı olanlara dokunmaz; tekrar çalıştırmak güvenlidir.
import re, os, sys, io

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Scripts')
SKIP_FILES = {'GemLedger.cs', 'Dil.cs', 'AutoShot.cs', 'Art.cs', 'RenderSetup.cs'}
SKIP_DIRS = {'Cloud', 'Editor'}
SKIP_LINE = re.compile(r'Debug\.Log|Debug\.Assert|throw new|PlayerPrefs\.|Resources\.Load|Shader\.Find|AndroidJava|CallStatic|\.Call<|GetStatic|new GameObject\(|LogEvent\(|DllImport|\bconst\b|nameof\(|typeof\(|GetType\(|Sheet\(|EditorPrefs|MenuItem|\[Header\(|\[Tooltip\(|Obsolete|ShotPopup|Shot\(|l10n:skip')
TR = re.compile('[ÇĞİÖŞÜçğıöşü]')
LET = re.compile(r'[A-Za-zÇĞİÖŞÜçğıöşü]{2,}')
DECL = re.compile(r'^\s*(?:\[[^\]]*\]\s*)*(?:public|private|internal|protected|static|override|virtual|async|void)\b[^=;{]*\(')
ENGLISH_IDS = {'Base', 'Splash', 'Levels', 'Heroes', 'Weapons', 'Shop', 'Season', 'Account', 'Gear', 'Modes', 'Alliance',
               'Main', 'Default', 'None', 'Editor', 'Store', 'Google', 'Apple', 'Samsung', 'Amazon', 'Huawei', 'Cloud', 'Sprites',
               'Camera', 'Canvas', 'Player', 'Unity', 'Battle', 'World', 'Map', 'Raid', 'League', 'Talent', 'Talents', 'Skins',
               'Themes', 'Daily', 'Offers', 'Packs', 'Invasion', 'Achievements', 'Bestiary', 'Nightmare', 'Support', 'Away',
               'Arial', 'Legacy', 'Standard', 'Sprite', 'Hidden', 'Internal', 'Background', 'Foreground', 'Title'}

def plain(text):
    return re.sub(r'<[^>]+>', '', re.sub(r'\{[^{}]*\}', '', text))

def is_ui(text):
    p = plain(text)
    if not LET.search(p): return False
    if re.fullmatch(r'[a-z0-9_:\.\-/#%{}]+', text): return False
    if re.fullmatch(r'#[0-9a-fA-F]{6,8}', text): return False
    if re.fullmatch(r'[a-z][A-Za-z0-9_]*', text): return False
    if re.fullmatch(r'[A-Za-z0-9_\.]+', text) and not TR.search(text):
        if not re.fullmatch(r'[A-Z][a-z]+', text): return False
        if text in ENGLISH_IDS: return False
    if text.startswith(('com.', 'http', 'mailto:', 'Assets/', 'Art/', 'UI/', 'ic_', 'suru')): return False
    return True

def scan_regular(s, i):
    j = i + 1
    while j < len(s):
        c = s[j]
        if c == '\\': j += 2; continue
        if c == '"': return j + 1
        if c == '\n': return j
        j += 1
    return j

def scan_verbatim(s, i):
    j = i + 2
    while j < len(s):
        if s[j] == '"':
            if j + 1 < len(s) and s[j + 1] == '"': j += 2; continue
            return j + 1
        j += 1
    return j

def scan_interp(s, i):
    j = i + 2; parts = []; buf = ''
    while j < len(s):
        c = s[j]
        if c == '\\': buf += s[j:j + 2]; j += 2; continue
        if c == '{':
            if j + 1 < len(s) and s[j + 1] == '{': buf += '{{'; j += 2; continue
            if buf: parts.append(('t', buf)); buf = ''
            depth = 0; k = j + 1; expr_end = None; spec_start = None
            while k < len(s):
                ch = s[k]
                if ch == '"':
                    if s[k - 1] == '$': k = scan_interp(s, k - 1)[0]; continue
                    if s[k - 1] == '@': k = scan_verbatim(s, k - 1); continue
                    k = scan_regular(s, k); continue
                if ch == "'":
                    k = k + 3 if s[k + 1] != '\\' else k + 4; continue
                if ch in '([{': depth += 1
                elif ch in ')]': depth -= 1
                elif ch == '}':
                    if depth == 0: break
                    depth -= 1
                elif ch in ':,' and depth == 0 and expr_end is None:
                    expr_end = k; spec_start = k
                k += 1
            if expr_end is None: expr_end = k
            parts.append(('h', s[j + 1:expr_end], s[spec_start:k] if spec_start is not None else ''))
            j = k + 1; continue
        if c == '}':
            if j + 1 < len(s) and s[j + 1] == '}': buf += '}}'; j += 2; continue
            buf += c; j += 1; continue
        if c == '"':
            if buf: parts.append(('t', buf))
            return j + 1, parts
        if c == '\n': break
        buf += c; j += 1
    if buf: parts.append(('t', buf))
    return j, parts

def transform(src, stats, fname, outer_line=None):
    out = []; i = 0; n = len(src)
    def line_of(pos):
        if outer_line is not None: return outer_line
        a = src.rfind('\n', 0, pos) + 1; b = src.find('\n', pos); b = n if b < 0 else b
        return src[a:b]
    while i < n:
        c = src[i]
        if c == '/' and i + 1 < n and src[i + 1] == '/':
            j = src.find('\n', i); j = n if j < 0 else j
            out.append(src[i:j]); i = j; continue
        if c == '/' and i + 1 < n and src[i + 1] == '*':
            j = src.find('*/', i + 2); j = n if j < 0 else j + 2
            out.append(src[i:j]); i = j; continue
        if c == "'":
            j = i + 1
            while j < n and src[j] != "'":
                j += 2 if src[j] == '\\' else 1
            out.append(src[i:j + 1]); i = j + 1; continue
        if c == '#' and src[src.rfind('\n', 0, i) + 1:i].strip() == '':
            j = src.find('\n', i); j = n if j < 0 else j
            out.append(src[i:j]); i = j; continue
        if c == '@' and i + 1 < n and src[i + 1] == '"':
            j = scan_verbatim(src, i); out.append(src[i:j]); i = j; continue
        if c == '$' and i + 1 < n and src[i + 1] == '"':
            j, parts = scan_interp(src, i)
            out.append(convert_interp(src, i, j, parts, line_of(i), stats, fname)); i = j; continue
        if c == '"':
            j = scan_regular(src, i)
            out.append(convert_plain(src, i, j, line_of(i), stats, fname)); i = j; continue
        out.append(c); i += 1
    return ''.join(out)

def context_skip(src, i, line):
    if SKIP_LINE.search(line): return True
    if line.lstrip().startswith('['): return True
    before = src[max(0, i - 12):i]
    if re.search(r'\bcase\s*$', before): return True
    if before.endswith(('Dil.T(', 'Dil.F(')): return True
    if re.search(r'\bis\s*$', before): return True
    if DECL.search(line) and re.search(r'=\s*$', before):
        pre = line[:line.find(src[i:i + 8])] if src[i:i + 8] in line else line
        if pre.count('(') > pre.count(')'): return True
    return False

def convert_plain(src, i, j, line, stats, fname):
    lit = src[i:j]; text = lit[1:-1]
    if not is_ui(text) or context_skip(src, i, line): return lit
    stats.append((fname, text))
    return 'Dil.T(' + lit + ')'

def convert_interp(src, i, j, parts, line, stats, fname):
    raw = src[i:j]
    texts = ''.join(p[1] for p in parts if p[0] == 't')
    holes = [p for p in parts if p[0] == 'h']
    inner = lambda expr: transform(expr, stats, fname, line)
    if not holes and is_ui(texts) and not context_skip(src, i, line):
        stats.append((fname, texts)); return 'Dil.T(' + raw[1:] + ')'
    if not holes or not is_ui(texts) or context_skip(src, i, line):
        if not holes: return raw
        rebuilt = '$"'
        for p in parts:
            rebuilt += p[1] if p[0] == 't' else '{' + inner(p[1]) + p[2] + '}'
        return rebuilt + '"'
    fmt = ''; args = []
    for p in parts:
        if p[0] == 't': fmt += p[1]
        else:
            fmt += '{' + str(len(args)) + p[2] + '}'
            args.append(inner(p[1]).strip())
    stats.append((fname, fmt))
    return 'Dil.F("' + fmt + '", ' + ', '.join(args) + ')'

def files_all():
    r = []
    for d, ds, fs in os.walk(ROOT):
        ds[:] = [x for x in ds if x not in SKIP_DIRS]
        for f in fs:
            if f.endswith('.cs') and f not in SKIP_FILES: r.append(os.path.join(d, f))
    return r

def main():
    dry = '--dry' in sys.argv
    files = [a for a in sys.argv[1:] if not a.startswith('--')] or files_all()
    total = []
    for p in files:
        src = io.open(p, encoding='utf-8-sig', newline='').read()
        stats = []
        new = transform(src, stats, os.path.basename(p))
        if stats and not dry:
            if 'using SuruSavasi.Core;' not in new and 'namespace SuruSavasi.Core' not in new:
                if re.search(r'^using ', new, re.M): new = re.sub(r'^(using [^\n]*\n)', lambda m: 'using SuruSavasi.Core;' + ('\r\n' if m.group(1).endswith('\r\n') else '\n') + m.group(1), new, count=1, flags=re.M)
                else: new = 'using SuruSavasi.Core;\n' + new
            io.open(p, 'w', encoding='utf-8', newline='').write(new)
        total += stats
    print('sarilan', len(total), 'dosya', len({f for f, _ in total}))
    if dry:
        with io.open(os.path.join(os.environ.get('TEMP', '.'), 'l10n', 'dry.txt'), 'w', encoding='utf-8') as o:
            for f, t in total: o.write(f + ' | ' + t + '\n')

if __name__ == '__main__': main()
