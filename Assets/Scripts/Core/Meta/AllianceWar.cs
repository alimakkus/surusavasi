using System;
using System.Collections.Generic;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Haftalık İttifak Düellosu (Last War "VS" / X-Clash düellosu tarzı). Her hafta ittifakın, gücü yakın bir rakip
    /// ittifakla eşleşir. Pazartesi–cumartesi her günün bir teması vardır; o temadaki işler (bina yükseltme, savaş, eğitim...)
    /// düello puanı verir. Günün sonunda daha çok puan toplayan ittifak o günü kazanır (cumartesi 2 sayılır, toplam 7).
    /// Pazar sonuç günüdür: 4+ gün kazanan ittifakın üyeleri büyük sandığı alır. Oyuncu ayrıca her gün kendi puanıyla
    /// 3 kişisel sandık açar. Rakip ve takım arkadaşları şimdilik bot; puanları kimlik + gün + saatten hesaplanır.</summary>
    public static class AllianceWar
    {
        public const int Days = 6, ResultDay = 6, WinTarget = 7, TotalWins = 13;
        /// <summary>Günlerin galibiyet puanı (Last War düzeni): son gün tek başına 4.</summary>
        public static readonly int[] Weight = { 1, 2, 2, 2, 2, 4 };
        public const int BotDayPts = 5000;                       // tam aktif bir botun bir günde topladığı puan
        public static readonly int[] Chest = { 1500, 4000, 8000 }; // günlük kişisel sandık eşikleri

        public class Theme { public string name, icon, hint; public Dictionary<string, int> pts; }

        public static readonly Theme[] Themes =
        {
            new Theme { name = Dil.T("İnşaat Günü"), icon = "▲", hint = Dil.T("Bina yükselt, üretim topla, ittifaka yardım et"),
                pts = new Dictionary<string, int> { { "upgrade", 1500 }, { "gather", 80 }, { "ally_help", 60 }, { "map_gather", 400 } } },
            new Theme { name = Dil.T("Savaş Günü"), icon = "★", hint = Dil.T("Bölüm geç, 3 yıldız al, patron devir"),
                pts = new Dictionary<string, int> { { "clear", 400 }, { "stars3", 200 }, { "boss", 600 }, { "gates", 20 }, { "map_zombie", 300 }, { "map_rally", 900 }, { "raid", 700 } } },
            new Theme { name = Dil.T("Eğitim Günü"), icon = "♦", hint = Dil.T("Asker eğit, yetenek aç, bağış yap"),
                pts = new Dictionary<string, int> { { "train", 500 }, { "talent", 700 }, { "donate", 250 } } },
            new Theme { name = Dil.T("Meydan Okuma"), icon = "♜", hint = Dil.T("Kule, Hayatta Kalma ve Patron Avı"),
                pts = new Dictionary<string, int> { { "tower_floor", 350 }, { "surv_wave", 60 }, { "hunt_tier", 600 }, { "clear", 150 }, { "map_zombie", 250 }, { "raid", 600 } } },
            new Theme { name = Dil.T("Ortak Güç"), icon = "♥", hint = Dil.T("İttifak patronu, bağış, yardım, görevler"),
                pts = new Dictionary<string, int> { { "ally_boss", 1200 }, { "donate", 300 }, { "ally_help", 80 }, { "quest", 300 }, { "map_rally", 1000 } } },
            new Theme { name = Dil.T("Topyekün Savaş"), icon = "♛", hint = Dil.T("Her iş puan verir (%60) · gün 4 galibiyet sayar"),
                pts = null },
        };
        public static readonly string[] DayShort = { Dil.T("Pzt"), Dil.T("Sal"), Dil.T("Çar"), Dil.T("Per"), Dil.T("Cum"), Dil.T("Cmt"), Dil.T("Paz") };

        static DateTime Now => Alliance.Clock();
        public static int DayIndex(DateTime t) => ((int)t.DayOfWeek + 6) % 7;
        public static int Today => DayIndex(Now);
        public static bool Open(SaveData d) => Alliance.Open(d) && Alliance.Joined(d);

        /// <summary>Bir işin belirli günde verdiği puan (birim başına).</summary>
        public static int PtsFor(int day, string key)
        {
            if (day < 0 || day >= Days) return 0;
            if (Themes[day].pts != null) return Themes[day].pts.TryGetValue(key, out var p) ? p : 0;
            int best = 0;
            for (int i = 0; i < Days - 1; i++) if (Themes[i].pts.TryGetValue(key, out var q) && q > best) best = q;
            return (int)(best * .6f);
        }

        // ---------------- Hafta durumu ----------------
        /// <summary>Yeni hafta: geçen haftanın ödülü alınmadıysa sonucu "bekleyen" olarak saklar, sonra sıfırlar.</summary>
        public static void WeekCheck(SaveData d)
        {
            int wk = League.WeekKey(Now);
            if (d.warPts == null || d.warPts.Length < 7) d.warPts = new int[7];
            if (d.warWeek == wk) return;
            if (d.warWeek != 0 && !d.warDone && Alliance.Joined(d) && Mine(d.warPts) > 0)
            {
                var start = WeekStartOf(d.warWeek);
                var res = Result(d, d.warWeek, d.warOpp, d.warPts, start.AddDays(7));
                d.warPendWeek = d.warWeek; d.warPendRes = res.win ? 1 : 2;
            }
            d.warWeek = wk; d.warOpp = 0; d.warPts = new int[7]; d.warClaim = 0; d.warDone = false;
        }
        static int Mine(int[] p) { int s = 0; foreach (var v in p) s += v; return s; }
        static DateTime WeekStartOf(int key) => new DateTime(key / 1000, 1, 1).AddDays(key % 1000 - 1);

        /// <summary>Bu haftanın rakibi (ittifaka ve haftaya göre sabit).</summary>
        public static int Opponent(SaveData d)
        {
            WeekCheck(d);
            if (d.warOpp == 0)
            {
                int id = 1000 + Math.Abs(d.warWeek * 7 + d.allyId * 13 + 5) % 90000;
                if (id == d.allyId) id++;
                d.warOpp = id;
            }
            return d.warOpp;
        }

        /// <summary>Oyun olayı (Daily.Add'den): bugünün temasına uyan işler düello puanı verir. Verilen puanı döndürür.</summary>
        public static int OnEvent(SaveData d, string key, int n = 1)
        {
            if (!Open(d) || n <= 0) return 0;
            WeekCheck(d);
            int day = Today, p = (int)(PtsFor(day, key) * n * (1 + .04f * AllianceTech.Lv(d, AllianceTech.Duel)));
            if (p <= 0) return 0;
            d.warPts[day] += p;
            return p;
        }

        // ---------------- Puan hesabı ----------------
        /// <summary>Gün içi ilerleme: bitmiş gün 1, bugün saat ilerledikçe 0→1, gelecek gün 0.</summary>
        static float DayFrac(DateTime weekStart, int day, DateTime now)
        {
            var s = weekStart.AddDays(day);
            if (now >= s.AddDays(1)) return 1;
            if (now <= s) return 0;
            float f = (float)(now - s).TotalHours / 24f;
            return (float)Math.Pow(f, .9);
        }

        /// <summary>Takımın (botların) tam gün puanı: üye aktiflikleri × 5000.</summary>
        static int TeamFull(SaveData d)
        {
            float s = 0; foreach (var m in Alliance.MembersOf(d)) if (!m.me) s += m.activity;
            return (int)(s * BotDayPts) + 1200; // +1200: üye azken de rakibin boş kalmaması için taban
        }

        /// <summary>Rakibin o günkü gücü: takımın %85–%115'i (gün gün değişir; bazı günler zor, bazıları kolay).</summary>
        static float OppFactor(int week, int opp, int day) => .85f + (float)new Random(week * 31 + opp * 7 + day * 101).NextDouble() * .30f;

        public struct DayScore { public int us, them, mine; public bool done, won, skip; } // skip: kendi ittifakın o gün henüz kurulmamıştı

        public static DayScore Score(SaveData d, int day) => ScoreAt(d, d.warWeek, Opponent(d), d.warPts, day, Now);

        static DayScore ScoreAt(SaveData d, int week, int opp, int[] pts, int day, DateTime now)
        {
            var ws = WeekStartOf(week); float f = DayFrac(ws, day, now);
            int full = TeamFull(d);
            var s = new DayScore { mine = pts[day] };
            if (d.allyOwn && (int)(ws.AddDays(day) - new DateTime(2026, 1, 1)).TotalDays < d.allyJoinDay) { s.skip = true; s.done = f >= 1; return s; }
            s.us = (int)(full * f) + pts[day];
            s.them = (int)((full + 4000) * OppFactor(week, opp, day) * f); // rakipte de senin gibi bir aktif oyuncu var
            s.done = f >= 1; s.won = s.done && s.us > s.them;
            return s;
        }

        public struct WeekResult { public int usWins, themWins; public bool decided, win, allDone; }

        public static WeekResult Week(SaveData d) { WeekCheck(d); return Result(d, d.warWeek, Opponent(d), d.warPts, Now); }

        static WeekResult Result(SaveData d, int week, int opp, int[] pts, DateTime now)
        {
            var r = new WeekResult { allDone = true };
            for (int i = 0; i < Days; i++)
            {
                var s = ScoreAt(d, week, opp, pts, i, now);
                if (!s.done) { r.allDone = false; continue; }
                if (s.skip) continue;
                int w = Weight[i];
                if (s.won) r.usWins += w; else r.themWins += w;
            }
            r.decided = r.usWins >= WinTarget || r.themWins >= WinTarget || r.allDone;
            r.win = r.usWins >= WinTarget || (r.allDone && r.usWins > r.themWins);
            return r;
        }

        // ---------------- Kişisel günlük sandıklar ----------------
        public static bool ChestClaimed(SaveData d, int day, int i) => (d.warClaim & (1 << (day * 3 + i))) != 0;
        public static bool ChestReady(SaveData d, int day, int i) { WeekCheck(d); return day < Days && !ChestClaimed(d, day, i) && d.warPts[day] >= Chest[i]; }
        public static LevelReward ChestReward(SaveData d, int i)
        {
            float m = 1 + Math.Min(100, d.unlocked) / 20f;
            int g = (int)((i == 0 ? 600 : i == 1 ? 1000 : 1500) * m);
            return new LevelReward { gold = g, iron = i >= 1 ? g / 3 : 0, food = g / 2, gems = i == 2 ? 3 : 0 };
        }
        /// <summary>Sandığı açar (kaynakları çağıran verir). Hızlandırıcı/katkı puanını burada ekler.</summary>
        public static bool ClaimChest(SaveData d, int day, int i)
        {
            if (!ChestReady(d, day, i)) return false;
            d.warClaim |= 1 << (day * 3 + i);
            if (i >= 1) d.speedTokens++;
            if (i == 2) d.allyCoins += 20;
            return true;
        }
        public static bool AnyChest(SaveData d) { if (!Open(d)) return false; for (int day = 0; day < Days; day++) for (int i = 0; i < 3; i++) if (ChestReady(d, day, i)) return true; return false; }

        // ---------------- Hafta ödülü ----------------
        /// <summary>Haftalık ödül: kazanan büyük, kaybeden teselli sandığı. Bu hafta en az 1 puan toplamış olmak gerekir.</summary>
        public static LevelReward WeekReward(SaveData d, bool win)
        {
            float m = 1 + Math.Min(100, d.unlocked) / 20f;
            int g = (int)((win ? 3000 : 1200) * m);
            return new LevelReward { gold = g, iron = g / 3, food = g / 2, gems = win ? 40 : 15 };
        }
        /// <summary>Alınabilir hafta ödülü: geçen haftadan bekleyen ya da bu hafta pazar günü sonuç. -1: yok, 1: galibiyet, 0: yenilgi.</summary>
        public static int WeekClaimable(SaveData d)
        {
            if (!Alliance.Joined(d)) return -1;
            WeekCheck(d);
            if (d.warPendRes != 0) return d.warPendRes == 1 ? 1 : 0;
            if (d.warDone || Today != ResultDay || Mine(d.warPts) <= 0) return -1;
            var r = Week(d); return r.win ? 1 : 0;
        }
        public static void ClaimWeek(SaveData d)
        {
            int c = WeekClaimable(d); if (c < 0) return;
            if (d.warPendRes != 0) { d.warPendRes = 0; d.warPendWeek = 0; }
            else d.warDone = true;
            d.allyCoins += c == 1 ? 150 : 60; d.speedTokens += c == 1 ? 2 : 1;
            Alliance.Say(d, Dil.T("Sistem"), c == 1 ? Dil.T("İttifak düellosunu kazandık! Ödüller dağıtıldı.") : Dil.T("Düelloyu kaybettik. Teselli sandıkları dağıtıldı."));
        }

        // ---------------- Bugünkü katkı sıralaması ----------------
        public static List<(string name, int pts, bool me)> Ranking(SaveData d, int day)
        {
            var s = Score(d, day); int bots = s.us - s.mine;
            var mem = Alliance.MembersOf(d); float sum = 0;
            foreach (var m in mem) if (!m.me) sum += m.activity * m.activity;
            var list = new List<(string, int, bool)>();
            foreach (var m in mem) list.Add(m.me ? (Dil.T("Sen"), s.mine, true) : (m.name, sum <= 0 ? 0 : (int)(bots * m.activity * m.activity / sum), false));
            list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            return list;
        }
    }
}
