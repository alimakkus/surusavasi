using System;
using SuruSavasi.Core.Battle;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Patron rozetleri ve patron ganimetleri. Her patron ilk kez yenilince rozet (kalıcı +%1 hasar)
    /// ve o patrona karşı özel bir etkisi olan Epik ekipman verir. Ganimet parçalanamaz, normal ekipman gibi yükseltilir.</summary>
    public static class BossRelics
    {
        public struct Relic { public string name, perk; public int slot; }

        public static readonly Relic[] All =
        {
            new Relic { name = Dil.T("Şapkacının Bastonu"), slot = 0, perk = Dil.T("Mermilerin kaya ve şapka gibi düşman mermilerini tek vuruşta düşürür") },
            new Relic { name = Dil.T("Dev Kalkanı"), slot = 1, perk = Dil.T("Yer yarığı ve dev dalgası yarı hasar verir") },
            new Relic { name = Dil.T("Kraliçenin Panzehiri"), slot = 2, perk = Dil.T("Zehir ve asit alanları %60 daha az yakar") },
            new Relic { name = Dil.T("Buz Kalbi"), slot = 1, perk = Dil.T("Buz mermileri ateşini yavaşlatamaz") },
            new Relic { name = Dil.T("Mezarcı Feneri"), slot = 2, perk = Dil.T("Mumyalar dirilemez, çağrılan ölüler yarı canla gelir") },
            new Relic { name = Dil.T("Ateş Pelerini"), slot = 1, perk = Dil.T("Ateş duvarı, ateş topu ve alev patlaması yarı hasar verir") },
            new Relic { name = Dil.T("Kara Kılıç"), slot = 0, perk = Dil.T("Zırhları ilk vuruşta kırar") },
            new Relic { name = Dil.T("Kasap Satırı"), slot = 0, perk = Dil.T("Bölünenin parçaları yarı canla doğar, iri düşmanlara +%15 hasar") },
            new Relic { name = Dil.T("Gölge Pelerini"), slot = 2, perk = Dil.T("Görünmez hayaletleri de vurursun, hançerler yarı hasar verir") },
            new Relic { name = Dil.T("Boşluk Kristali"), slot = 2, perk = Dil.T("Kara delik seni çekemez, yetenek %10 daha çabuk dolar") },
        };

        public const float BadgeDmg = .01f;   // rozet başına kalıcı hasar
        public const int Count = 10;

        public static bool Has(SaveData d, int i) => i >= 0 && i < Count && (d.bossBadges & (1 << i)) != 0;
        public static bool Claimed(SaveData d, int i) => i >= 0 && i < Count && (d.relicClaimed & (1 << i)) != 0;
        public static bool CanClaim(SaveData d, int i) => Has(d, i) && !Claimed(d, i);
        public static int Badges(SaveData d) { int c = 0; for (int i = 0; i < Count; i++) if (Has(d, i)) c++; return c; }
        public static bool AnyClaim(SaveData d) { for (int i = 0; i < Count; i++) if (CanClaim(d, i)) return true; return false; }

        /// <summary>Bölümün patronu (10, 20 ... 100. bölüm), patron bölümü değilse -1.</summary>
        public static int BossOfLevel(int lv) => lv % 10 == 0 && lv >= 10 ? Math.Min(Count - 1, lv / 10 - 1) : -1;

        /// <summary>Rozeti kazanılmış patronun ganimetini çantaya koyar.</summary>
        public static GearItem Claim(SaveData d, int i)
        {
            if (!CanClaim(d, i)) return null;
            d.relicClaimed |= 1 << i;
            var g = new GearItem { id = ++d.gearSeq, slot = All[i].slot, rarity = Nightmare.Won(d, i) ? 3 : 2, relic = i + 1 };
            Gear.AddToBag(d, g);
            return g;
        }

        /// <summary>Patron zaferi: ilk kezse rozet ve ganimet. Dönen: yeni ganimet ya da null.</summary>
        public static GearItem OnBossWin(SaveData d, int bossIndex)
        {
            if (bossIndex < 0 || bossIndex >= Count || Has(d, bossIndex)) return null;
            d.bossBadges |= 1 << bossIndex;
            return Claim(d, bossIndex);
        }

        /// <summary>Eski kayıtlar: geçilmiş patron bölümleri rozet sayılır (ganimet Rozetler'den alınır).</summary>
        public static void Sync(SaveData d)
        {
            if (d.stars == null) return;
            for (int i = 0; i < Count; i++) { int idx = (i + 1) * 10 - 1; if (idx < d.stars.Length && d.stars[idx] > 0) d.bossBadges |= 1 << i; }
        }

        public static void Apply(SaveData d, BattleMods m)
        {
            m.dmgMul *= 1 + BadgeDmg * Badges(d);
            if ((m.relics & (1 << 9)) != 0) m.skillCd *= .9f;
        }
    }
}
