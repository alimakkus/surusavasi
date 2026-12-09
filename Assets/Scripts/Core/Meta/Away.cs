using System;
using System.Collections.Generic;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Oyuncu yokken olanların özeti: depolarda biriken üretim, biten inşaatlar, hazır askerler, dönen seferler
    /// ve uzun aradan sonra hoş geldin hediyesi.</summary>
    public class AwayReport
    {
        public long awayMs;
        public int gold, iron, food;
        public bool storageFull;
        public List<(BuildingKind kind, int level)> builds = new List<(BuildingKind, int)>();
        public int troopsReady, marchesBack;
        public int giftGems, giftGold, giftIron, giftFood;
        public bool HasGift => giftGems > 0;
        public bool HasLoot => gold > 0 || iron > 0 || food > 0;
        public bool HasAny => HasLoot || builds.Count > 0 || troopsReady > 0 || marchesBack > 0 || HasGift;
    }

    public static class Away
    {
        public const long MinAwayMs = 30 * 60 * 1000L;            // 30 dk'dan kısa aralarda pencere çıkmaz
        public const long GiftAwayMs = 3 * 24 * 3600 * 1000L;     // 3 gün ve üstü yokluk: hoş geldin hediyesi
        public const long GiftEveryMs = 7 * 24 * 3600 * 1000L;    // hediye en çok haftada bir
        public const int GiftGems = 30;                           // sunucuda "other" (günde 50) sınırının altında
        public const string GiftReason = "welcome_back";

        /// <summary>fromMs: oyuncunun son görüldüğü an. Gösterilecek bir şey yoksa null.</summary>
        public static AwayReport Build(SaveData d, long fromMs, long nowMs)
        {
            if (d == null || fromMs <= 0 || nowMs - fromMs < MinAwayMs) return null;
            var r = new AwayReport { awayMs = nowMs - fromMs };

            BaseLogic.TickProduction(d);
            r.gold = (int)Math.Floor(d.pendGold); r.iron = (int)Math.Floor(d.pendIron); r.food = (int)Math.Floor(d.pendFood);
            r.storageFull = Full(d.pendGold, BaseLogic.RateGold(d)) || Full(d.pendIron, BaseLogic.RateIron(d)) || Full(d.pendFood, BaseLogic.RateFood(d));

            for (int s = 0; s < BaseLogic.MaxBuilders; s++)
            {
                int k = BaseLogic.SlotKind(d, s);
                if (k >= 0 && BaseLogic.SlotEnd(d, s) <= nowMs) r.builds.Add(((BuildingKind)k, BaseLogic.SlotFrom(d, s) + 1));
            }
            if (d.trainQueue > 0 && Troops.RemainingSeconds(d, nowMs) <= 0) r.troopsReady = d.trainQueue;
            try { r.marchesBack = Expedition.BackCount(d); } catch (Exception) { r.marchesBack = 0; }

            if (r.awayMs >= GiftAwayMs && nowMs - d.welcomeGiftAt >= GiftEveryMs && d.unlocked >= 3)
            {
                int lv = Math.Max(1, d.unlocked);
                r.giftGems = GiftGems;
                r.giftGold = 300 + 30 * lv; r.giftIron = 150 + 15 * lv; r.giftFood = 200 + 20 * lv;
            }
            return r.HasAny ? r : null;
        }

        static bool Full(float pend, float rate) => rate > 0 && pend >= rate * BaseLogic.CapMinutes - 1;

        /// <summary>Hediye alındı: bir hafta yeniden verilmez.</summary>
        public static void MarkGift(SaveData d, long nowMs) => d.welcomeGiftAt = nowMs;

        /// <summary>"2 gün 5 saat", "3 saat 20 dakika", "45 dakika"</summary>
        public static string Duration(long ms)
        {
            long m = Math.Max(0, ms) / 60000, h = m / 60, g = h / 24;
            if (g > 0) return h % 24 > 0 ? Dil.F("{0} gün {1} saat", g, h % 24) : Dil.F("{0} gün", g);
            if (h > 0) return m % 60 > 0 ? Dil.F("{0} saat {1} dakika", h, m % 60) : Dil.F("{0} saat", h);
            return Dil.F("{0} dakika", m);
        }
    }
}
