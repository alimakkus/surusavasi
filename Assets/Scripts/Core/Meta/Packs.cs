using System;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Mağaza teklifleri ve takvimi (ürün fiyatları mağaza panelinde; burada içerik ve kurallar):
    /// - İlk elmas alımı 2 kat
    /// - Hafta sonu (Cumartesi-Pazar) elmas paketlerinde +%50
    /// - Haftalık kahraman paketi: kilitli kahramana 30 parça (hepsi açıksa haftanın görünümü) + 300 elmas, haftada 1
    /// - Hız paketi: 3 hızlandırıcı (her biri inşaatı 1 saat kısaltır) + 150 elmas, günde 1</summary>
    public static class Packs
    {
        public const int HeroPackShards = 30, HeroPackGems = 300, SpeedPackTokens = 3, SpeedPackGems = 150, TokenSeconds = 3600;
        public const float WeekendBonus = .5f;

        public static bool Weekend(DateTime now) => now.DayOfWeek == DayOfWeek.Saturday || now.DayOfWeek == DayOfWeek.Sunday;
        public static bool FirstDouble(SaveData d) => !d.firstPurchaseDone;

        /// <summary>Elmas paketinden verilecek toplam elmas (ilk alım ×2, hafta sonu +%50; ikisi üst üste binmez, büyük olan).</summary>
        public static int DiamondsFor(SaveData d, int baseGems, DateTime now)
        {
            float m = 1;
            if (FirstDouble(d)) m = 2;
            else if (Weekend(now)) m = 1 + WeekendBonus;
            return (int)Math.Round(baseGems * m);
        }

        public static TimeSpan WeekendLeft(DateTime now)
        {
            if (Weekend(now)) { var end = now.Date.AddDays(now.DayOfWeek == DayOfWeek.Saturday ? 2 : 1); return end - now; }
            int days = ((int)DayOfWeek.Saturday - (int)now.DayOfWeek + 7) % 7;
            return now.Date.AddDays(days) - now;   // başlamasına kalan
        }

        // ---------- Haftalık kahraman paketi ----------
        /// <summary>Paketin hedefi: kilitli parça kahramanlarından en çok parçası olan; hepsi açıksa -1 (görünüm verilir).</summary>
        public static int HeroPackTarget(SaveData d)
        {
            int best = -1;
            for (int i = 3; i < Progress.Heroes.Length; i++)
                if (!HeroShards.Owned(d, i) && (best < 0 || d.heroShards[i] > d.heroShards[best])) best = i;
            return best;
        }
        public static bool HeroPackBought(SaveData d) => d.heroPackWeek == League.WeekKey(GameClock.Now);

        /// <summary>Kahramanlar açıksa pakette verilecek görünüm: haftanın görünümü, o varsa sahip olunmayan ilk görünüm (-1: hepsi var).</summary>
        public static (int hero, int skin) HeroPackSkin(SaveData d)
        {
            var (h, s) = Skins.WeeklyDeal();
            if (Progress.HeroOpen(d, h) && !Skins.Owned(d, h, s)) return (h, s);
            for (int i = 0; i < Progress.Heroes.Length; i++) for (int k = 1; k < Skins.Ids.Length; k++) if (!Skins.Exclusive(k))
                    if (Progress.HeroOpen(d, i) && !Skins.Owned(d, i, k)) return (i, k);
            return (-1, -1);
        }

        public static string HeroPackDesc(SaveData d)
        {
            int t = HeroPackTarget(d);
            if (t >= 0) return Dil.F("{0} {1} parçası + {2} elmas", HeroPackShards, Progress.Heroes[t].name, HeroPackGems);
            var (h, s) = HeroPackSkin(d);
            return h >= 0 ? Dil.F("{0} {1} görünümü + {2} elmas", Progress.Heroes[h].name, Skins.Names[s], HeroPackGems) : Dil.F("{0} elmas (tüm görünümler sende)", HeroPackGems * 2);
        }

        /// <summary>İçeriği verir (elmas hariç; elmas ürün tanımından gelir). Dönen yazı ekranda gösterilir.</summary>
        public static string GrantHeroPack(SaveData d)
        {
            d.heroPackWeek = League.WeekKey(GameClock.Now);
            int t = HeroPackTarget(d);
            if (t >= 0) { HeroShards.Give(d, HeroPackShards, t); return Dil.F("+{0} {1} parçası", HeroPackShards, Progress.Heroes[t].name); }
            var (h, s) = HeroPackSkin(d);
            if (h >= 0) { Skins.Give(d, h, s); return Dil.F("{0} {1} görünümü", Progress.Heroes[h].name, Skins.Names[s]); }
            return "BONUS";   // hepsi varsa: çağıran ek elmas verir
        }

        // ---------- Hız paketi ----------
        public static bool SpeedPackBought(SaveData d) => d.speedPackDay == Daily.Today;
        public static void GrantSpeedPack(SaveData d) { d.speedPackDay = Daily.Today; d.speedTokens += SpeedPackTokens; }
        public static bool UseToken(SaveData d, BuildingKind k)
        {
            if (d.speedTokens <= 0 || !BaseLogic.Busy(d, k)) return false;
            d.speedTokens--; BaseLogic.Shorten(d, k, TokenSeconds);
            return true;
        }

        /// <summary>Mağaza düğmesinde kırmızı nokta: alınabilir yeni teklif var.</summary>
        public static bool AnyNew(SaveData d) =>
            d.unlocked >= 3 && ((!HeroPackBought(d) && d.offerSeenWeek != League.WeekKey(GameClock.Now)) || (Weekend(GameClock.Now) && d.offerSeenDay != Daily.Today));
        public static void MarkSeen(SaveData d) { d.offerSeenWeek = League.WeekKey(GameClock.Now); d.offerSeenDay = Daily.Today; }
    }
}
