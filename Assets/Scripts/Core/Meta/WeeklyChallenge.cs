using System;
using System.Collections.Generic;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Haftalık meydan okuma: her pazartesi (UTC) kendiliğinden değişen bir kuralla oynanan, kampanya benzeri koşu.
    /// Puan: ilerleme + öldürme + zafer bonusu. Haftanın en iyi puanı Play Games haftalık sıralamasına gider.
    /// Bronz/Gümüş/Altın puan eşiklerine ulaşınca ödül hafta başına bir kez verilir. Hak sınırı yok.</summary>
    public static class WeeklyChallenge
    {
        public class Twist
        {
            public string id, name, desc;
            public float enemyHp = 1, enemySpeed = 1, heroHp = 1, dmg = 1, fire = 1, guard = 1, barrel = 1, gate = 0, skillCd = 1;
        }

        public static readonly Twist[] Twists =
        {
            new Twist { id = "fast", name = Dil.T("Hızlı Sürü"), desc = Dil.T("Düşmanlar %35 daha hızlı"), enemySpeed = 1.35f },
            new Twist { id = "glass", name = Dil.T("Cam Top"), desc = Dil.T("Kahraman canı yarı yarıya, mermi hasarı ×1,5"), heroHp = .5f, dmg = 1.5f },
            new Twist { id = "giant", name = Dil.T("Dev Sürü"), desc = Dil.T("Düşmanlar %60 dayanıklı, fıçılardan ×1,5 asker"), enemyHp = 1.6f, barrel = 1.5f },
            new Twist { id = "gates", name = Dil.T("Kapı Şansı"), desc = Dil.T("İyi kapılar çok güçlü, düşmanlar %30 dayanıklı"), gate = .6f, enemyHp = 1.3f },
            new Twist { id = "noskill", name = Dil.T("Yeteneksiz"), desc = Dil.T("Yetenek kapalı, ateş %30 daha hızlı"), skillCd = 99f, fire = .77f },
            new Twist { id = "iron", name = Dil.T("Demir Ordu"), desc = Dil.T("Alınan hasar %40 az, mermi hasarı %25 az"), guard = .6f, dmg = .75f },
            new Twist { id = "barrels", name = Dil.T("Fıçı Şöleni"), desc = Dil.T("Fıçılardan ×2 asker, düşmanlar %40 dayanıklı"), barrel = 2f, enemyHp = 1.4f },
            new Twist { id = "heavy", name = Dil.T("Ağır Tetik"), desc = Dil.T("Ateş %30 yavaş, mermi hasarı ×1,6"), fire = 1.3f, dmg = 1.6f },
        };

        public static readonly int[] TierScore = { 600, 1200, 1800 };
        public static readonly int[] TierGems = { 5, 10, 15 };
        public static readonly string[] TierNames = { Dil.T("Bronz"), Dil.T("Gümüş"), Dil.T("Altın") };
        public const string Reason = "weekly";
        public const int UnlockLevel = 8;   // 7. bölüm geçilince açılır

        static readonly DateTime Epoch = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc); // pazartesi

        public static int Week(DateTime utc) => (int)Math.Floor((utc - Epoch).TotalDays / 7);
        public static Twist Current(DateTime utc) => Twists[((Week(utc) % Twists.Length) + Twists.Length) % Twists.Length];
        public static TimeSpan Left(DateTime utc) => Epoch.AddDays((Week(utc) + 1) * 7) - utc;
        public static bool Open(SaveData d) => d.unlocked >= UnlockLevel;
        public static int Level(SaveData d) => Math.Max(1, Math.Min(Balance.MaxLevel, d.unlocked - 2));

        /// <summary>Hafta değiştiyse en iyi puan ve ödüller sıfırlanır.</summary>
        public static void Ensure(SaveData d, DateTime utc)
        {
            int w = Week(utc);
            if (d.weeklyWeek == w) return;
            d.weeklyWeek = w; d.weeklyBest = 0; d.weeklyClaimed = 0; d.weeklyRuns = 0;
        }

        /// <summary>Puan: yolun ne kadarı gidildi (600) + öldürme başına 4 + zaferde 500 + yıldız başına 150 + kalan ordu (en çok 500).</summary>
        public static int Score(float progress, int kills, bool won, int stars, float army)
        {
            int s = (int)Math.Round(Math.Max(0, Math.Min(1, progress)) * 600) + kills * 4;
            if (won) s += 500 + stars * 150 + (int)Math.Min(500, Math.Max(0, army));
            return s;
        }

        /// <summary>Koşu bitince: en iyi puanı günceller, yeni ulaşılan kademeleri işaretler ve döndürür (ödülü çağıran verir).</summary>
        public static List<int> Submit(SaveData d, int score, DateTime utc)
        {
            Ensure(d, utc);
            d.weeklyRuns++;
            if (score > d.weeklyBest) d.weeklyBest = score;
            var got = new List<int>();
            for (int t = 0; t < TierScore.Length; t++)
                if (d.weeklyBest >= TierScore[t] && (d.weeklyClaimed & (1 << t)) == 0) { d.weeklyClaimed |= 1 << t; got.Add(t); }
            return got;
        }

        public static int TierReached(SaveData d) { int t = 0; foreach (var s in TierScore) if (d.weeklyBest >= s) t++; return t; }

        public static int TierGold(SaveData d, int t) => (150 + 15 * Math.Max(1, d.unlocked)) * (t + 1);
    }
}
