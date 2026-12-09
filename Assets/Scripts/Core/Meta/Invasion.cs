using System;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Zombi İstilası: iki haftada bir cuma–pazar (3 gün) süren harita etkinliği. Maden bekçileri altın sürüye, ittifak canavarı
    /// altın canavara döner: bekçi yenmek, canavara vurmak ve altın canavarı devirmek İstila madalyası verir.
    /// Madalyalar kademe sandıklarını açar ve İstila Mağazası'nda harcanır (mağaza etkinlikten sonra 2 gün daha açık).</summary>
    public static class Invasion
    {
        public const int ShopExtraDays = 2;
        public static readonly int[] Milestones = { 150, 400, 800, 1500 };
        static readonly DateTime Anchor = new DateTime(2026, 11, 30); // pazartesi: bu haftanın cuması ilk istila

        static DateTime Now => DateTimeOffset.FromUnixTimeMilliseconds(WorldMap.Clock()).LocalDateTime;
        static DateTime WeekStart(DateTime t) => t.Date.AddDays(-(((int)t.DayOfWeek + 6) % 7));
        static int WeekIndex(DateTime t) => (int)Math.Floor((WeekStart(t) - Anchor).TotalDays / 7);

        /// <summary>İçinde bulunulan ya da en son başlayan istilanın başlangıcı (cuma 00:00).</summary>
        static DateTime LastStart(DateTime t)
        {
            int wi = WeekIndex(t); if (wi % 2 != 0) wi--;
            var s = Anchor.AddDays(wi * 7 + 4);
            if (s > t) s = s.AddDays(-14);
            return s;
        }
        public static DateTime Start => LastStart(Now);
        public static DateTime End => Start.AddDays(3);
        public static DateTime ShopEnd => End.AddDays(ShopExtraDays);
        public static bool Active => Now >= Start && Now < End;
        /// <summary>Verilen yerel anda istila sürüyor mu?</summary>
        public static bool ActiveAt(DateTime t) { var s = LastStart(t); return t >= s && t < s.AddDays(3); }
        public static bool ShopOpen => Now >= Start && Now < ShopEnd;
        public static DateTime NextStart => Active ? Start : Start.AddDays(14);
        public static TimeSpan LeftActive => Active ? End - Now : TimeSpan.Zero;
        public static int Id => WeekIndex(Start);

        public static bool Open(SaveData d) => WorldMap.Open(d);

        static void Check(SaveData d)
        {
            if (d.evBuys == null || d.evBuys.Length < Shop.Length) d.evBuys = new int[Shop.Length];
            int id = Id;
            if (d.evId == id) return;
            d.evId = id; d.evMedals = 0; d.evTotal = 0; d.evClaim = 0; d.evBuys = new int[Shop.Length];
        }
        public static int Medals(SaveData d) { Check(d); return d.evMedals; }
        public static int Total(SaveData d) { Check(d); return d.evTotal; }

        /// <summary>Madalya ekler (yalnızca etkinlik sürerken).</summary>
        public static int Add(SaveData d, int n)
        {
            if (!Active || n <= 0) return 0;
            Check(d); d.evMedals += n; d.evTotal += n;
            return n;
        }
        public static int ZombieMedals(int lvl) => 10 + lvl;
        public const int RallyMedals = 30, GoldBossMedals = 60;

        // ---------------- Kademe sandıkları ----------------
        public static bool MilestoneReady(SaveData d, int i) { Check(d); return ShopOpen && (d.evClaim & (1 << i)) == 0 && d.evTotal >= Milestones[i]; }
        public static bool MilestoneClaimed(SaveData d, int i) { Check(d); return (d.evClaim & (1 << i)) != 0; }
        public static LevelReward MilestoneReward(SaveData d, int i)
        {
            float m = 1 + Math.Min(100, d.unlocked) / 20f;
            int g = (int)(new[] { 800, 1200, 1800, 3000 }[i] * m);
            return new LevelReward { gold = g, iron = g / 3, food = g / 2, gems = new[] { 0, 10, 0, 20 }[i] };
        }
        /// <summary>Sandığı açar; ek eşyaları (hızlandırıcı, parça, ışınlanma) burada verir. Ek metni döndürür.</summary>
        public static string ClaimMilestone(SaveData d, int i)
        {
            if (!MilestoneReady(d, i)) return null;
            d.evClaim |= 1 << i;
            switch (i)
            {
                case 1: d.speedTokens++; return Dil.T("+1 hızlandırıcı");
                case 2: { int h = HeroShards.Give(d, 5); return h >= 0 ? Dil.F("+5 {0} parçası", Progress.Heroes[h].name) : ""; }
                case 3: d.speedTokens += 2; return Dil.T("+2 hızlandırıcı");
            }
            return "";
        }
        public static bool AnyMilestone(SaveData d) { for (int i = 0; i < Milestones.Length; i++) if (MilestoneReady(d, i)) return true; return false; }

        // ---------------- İstila Mağazası ----------------
        public class Item { public string id, name; public int price, limit; }
        public static readonly Item[] Shop =
        {
            new Item { id = "shards", name = Dil.T("5 kahraman parçası"), price = 60, limit = 4 },
            new Item { id = "token", name = Dil.T("Hızlandırıcı"), price = 40, limit = 5 },
            new Item { id = "res", name = Dil.T("Kaynak sandığı"), price = 50, limit = 3 },
            new Item { id = "energy", name = Dil.T("+50 enerji"), price = 30, limit = 3 },
            new Item { id = "gear", name = Dil.T("Nadir ekipman"), price = 200, limit = 1 },
        };
        public static int Bought(SaveData d, int i) { Check(d); return d.evBuys[i]; }
        public static bool CanBuy(SaveData d, int i) { Check(d); return ShopOpen && d.evMedals >= Shop[i].price && d.evBuys[i] < Shop[i].limit; }
        public static string Buy(SaveData d, int i, Random rnd)
        {
            if (!CanBuy(d, i)) return null;
            d.evMedals -= Shop[i].price; d.evBuys[i]++;
            switch (Shop[i].id)
            {
                case "shards": { int h = HeroShards.Give(d, 5); if (h >= 0) return Dil.F("+5 {0} parçası", Progress.Heroes[h].name); d.speedTokens++; return Dil.T("Tüm kahramanlar açık: +1 hızlandırıcı"); }
                case "token": d.speedTokens++; return Dil.T("+1 hızlandırıcı");
                case "res": { int g = (int)(700 * (1 + Math.Min(100, d.unlocked) / 20f)); d.gold += g; d.iron += g / 3; d.food += g / 2; return Dil.F("+{0} altın, +{1} demir, +{2} yiyecek", g, g / 3, g / 2); }
                case "energy": WorldMap.AddEnergy(d, 50); return Dil.T("+50 enerji");
                case "gear": { var it = new GearItem { id = ++d.gearSeq, slot = rnd.Next(3), rarity = 1 }; Gear.AddToBag(d, it); return Dil.F("{0} (Nadir)", Gear.Name(it)); }
            }
            return "";
        }
    }
}
