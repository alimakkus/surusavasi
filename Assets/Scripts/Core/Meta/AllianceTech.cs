using System;

namespace SuruSavasi.Core.Meta
{
    /// <summary>İttifak teknolojisi (Ar-Ge): bağışlar ittifakın ortak araştırmasına gider. Her teknoloji en çok ittifak seviyesi
    /// kadar yükselebilir. Bağış sekmesindeki bağışlar "önerilen" teknolojiye, Ar-Ge sekmesindekiler seçilen teknolojiye gider;
    /// botlar her gün önerilen teknolojiye katkı verir.</summary>
    public static class AllianceTech
    {
        public const int Harvest = 0, Rally = 1, Stamina = 2, Duel = 3, Helpers = 4, Border = 5;
        public const int DonatePts = 60;

        public class Def { public string name, effect, icon; public float per; public string unit; public int max; }
        public static readonly Def[] Defs =
        {
            new Def { name = Dil.T("Bereket"), effect = Dil.T("Üretim"), icon = "♣", per = 2, unit = "%", max = 5 },
            new Def { name = Dil.T("Canavar Avcısı"), effect = Dil.T("İttifak canavarına hasar"), icon = "♜", per = 5, unit = "%", max = 5 },
            new Def { name = Dil.T("Dayanıklılık"), effect = Dil.T("Enerji sınırı"), icon = "♥", per = 5, unit = "", max = 5 },
            new Def { name = Dil.T("Düello Ustalığı"), effect = Dil.T("Düello puanı"), icon = "★", per = 4, unit = "%", max = 5 },
            new Def { name = Dil.T("Yardımlaşma"), effect = Dil.T("İnşaat başına yardım"), icon = "♦", per = 1, unit = "", max = 3 },
            new Def { name = Dil.T("Maden Ustalığı"), effect = Dil.T("Madenden gelen kaynak"), icon = "▲", per = 5, unit = "%", max = 3 },
        };

        /// <summary>lv → lv+1 için gereken puan.</summary>
        public static int Need(int lv) => (int)(400 * Math.Pow(lv + 1, 1.4));

        static void Fix(SaveData d)
        {
            if (d.allyTechLv == null || d.allyTechLv.Length < Defs.Length) d.allyTechLv = new int[Defs.Length];
            if (d.allyTechPts == null || d.allyTechPts.Length < Defs.Length) d.allyTechPts = new int[Defs.Length];
        }
        public static int Lv(SaveData d, int i) { if (!Alliance.Joined(d)) return 0; Fix(d); return d.allyTechLv[i]; }
        public static int Pts(SaveData d, int i) { Fix(d); return d.allyTechPts[i]; }
        public static bool Maxed(SaveData d, int i) => Lv(d, i) >= Defs[i].max;
        /// <summary>İttifak seviyesi sınırına takıldı mı (seviye atlayınca açılır).</summary>
        public static bool Capped(SaveData d, int i) => Maxed(d, i) || Lv(d, i) >= Alliance.Level(d);
        public static string Effect(int i, int lv) => lv <= 0 ? "—" : $"+{Defs[i].per * lv:0}{Defs[i].unit}";

        /// <summary>Puan ekler; dolan seviyeleri açar. Açılan seviye sayısını döndürür.</summary>
        public static int Add(SaveData d, int i, int pts)
        {
            if (!Alliance.Joined(d) || i < 0 || i >= Defs.Length) return 0;
            Fix(d); int up = 0;
            if (Capped(d, i)) return 0;
            d.allyTechPts[i] += pts;
            while (!Capped(d, i) && d.allyTechPts[i] >= Need(d.allyTechLv[i]))
            {
                d.allyTechPts[i] -= Need(d.allyTechLv[i]); d.allyTechLv[i]++; up++;
                Alliance.Say(d, Dil.T("Sistem"), Dil.F("Ar-Ge: {0} {1}. seviyeye çıktı ({2} {3}).", Defs[i].name, d.allyTechLv[i], Effect(i, d.allyTechLv[i]), Defs[i].effect.ToLowerInvariant()));
            }
            if (Capped(d, i)) d.allyTechPts[i] = Math.Min(d.allyTechPts[i], Need(d.allyTechLv[i]) - 1);
            return up;
        }

        /// <summary>Önerilen teknoloji: sınırına takılmamış en düşük seviyeli (eşitlikte sıradaki).</summary>
        public static int Recommended(SaveData d)
        {
            int best = -1;
            for (int i = 0; i < Defs.Length; i++) if (!Capped(d, i) && (best < 0 || Lv(d, i) < Lv(d, best))) best = i;
            return best;
        }

        /// <summary>İttifaka girince: kendi ittifakın sıfırdan; bot ittifak seviyesine uygun hazır teknolojiyle başlar.</summary>
        public static void Reset(SaveData d, bool own, int baseLevel, int id)
        {
            d.allyTechLv = new int[Defs.Length]; d.allyTechPts = new int[Defs.Length];
            if (own) return;
            var r = new Random(id * 41 + 3);
            for (int i = 0; i < Defs.Length; i++) d.allyTechLv[i] = Math.Min(Defs[i].max, Math.Max(0, baseLevel - 1 - r.Next(2)));
        }

        /// <summary>Botların günlük katkısı (Alliance.Tick içinden, geçen her gün için).</summary>
        public static void BotDay(SaveData d, int members, float activity)
        {
            int rec = Recommended(d);
            if (rec >= 0) Add(d, rec, (int)(members * 25 * activity));
        }
    }
}
