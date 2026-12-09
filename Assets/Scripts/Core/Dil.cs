using System;
using System.Collections.Generic;

namespace SuruSavasi.Core
{
    /// <summary>Dil desteği. Oyundaki her metin Türkçe yazılır ve Dil.T("…") / Dil.F("… {0}", x) ile gösterilir;
    /// İngilizce seçiliyse karşılığı çeviri tablosundan (Resources/Lang/en.txt) gelir, tabloda yoksa Türkçe kalır.
    /// Yeni metin eklendiğinde: python Tools/l10n/wrap.py (sarar) ve python Tools/l10n/extract.py (eksik çevirileri listeler).</summary>
    public static class Dil
    {
        public enum Lang { Tr, En }
        public static Lang Current { get; private set; } = Lang.Tr;
        public static bool En => Current == Lang.En;
        static readonly Dictionary<string, string> en = new Dictionary<string, string>();
        public static int Count => en.Count;

        public static void Set(Lang l) => Current = l;

        /// <summary>Tablo biçimi: her satır "Türkçe&lt;TAB&gt;English"; satır sonu \n olarak yazılır.</summary>
        public static void Load(string table)
        {
            en.Clear();
            if (string.IsNullOrEmpty(table)) return;
            foreach (var raw in table.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                int t = line.IndexOf('\t'); if (t <= 0 || t == line.Length - 1) continue;
                en[Unesc(line.Substring(0, t))] = Unesc(line.Substring(t + 1));
            }
        }

        static string Unesc(string s) => s.IndexOf('\\') < 0 ? s : s.Replace("\\n", "\n").Replace("\\t", "\t");

        /// <summary>Büyük yazı ayarı: metinlerdeki &lt;size=N&gt; etiketleri bu oranla büyür.</summary>
        public static float SizeScale = 1f;

        /// <summary>Metni seçili dile çevirir.</summary>
        public static string T(string tr)
        {
            if (tr == null) return null;
            string s = Current == Lang.Tr ? tr : en.TryGetValue(tr, out var e) ? e : tr;
            return SizeScale != 1f ? Sized(s) : s;
        }

        /// <summary>Biçimli metin: Dil.F("Bölüm {0} tamam", level).</summary>
        public static string F(string tr, params object[] args)
        {
            string f = Current == Lang.Tr ? tr : en.TryGetValue(tr, out var e) ? e : tr;
            // yalnızca kalıp büyütülür: içine giren metinler kendi Dil.T çağrısında zaten büyütülmüştür
            if (SizeScale != 1f) f = Sized(f);
            try { return string.Format(f, args); }
            catch (FormatException) { return string.Format(SizeScale != 1f ? Sized(tr) : tr, args); }
        }

        /// <summary>&lt;size=12&gt; → &lt;size=14&gt; (büyük yazı).</summary>
        static string Sized(string s)
        {
            int i = s.IndexOf("<size=", StringComparison.Ordinal);
            if (i < 0) return s;
            var sb = new System.Text.StringBuilder(s.Length + 8);
            int last = 0;
            while (i >= 0)
            {
                int j = i + 6, k = j;
                while (k < s.Length && char.IsDigit(s[k])) k++;
                if (k > j && k < s.Length && s[k] == '>' && int.TryParse(s.Substring(j, k - j), out int n))
                {
                    sb.Append(s, last, j - last).Append((int)Math.Round(n * SizeScale));
                    last = k;
                }
                i = s.IndexOf("<size=", k, StringComparison.Ordinal);
            }
            return sb.Append(s, last, s.Length - last).ToString();
        }
    }
}
