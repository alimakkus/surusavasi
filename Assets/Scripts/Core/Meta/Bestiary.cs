using System;
using SuruSavasi.Core.Battle;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Bestiyer (zombi rehberi): kendiliğinden dolan, sürekli bir koleksiyon. Oyuncudan ek iş istemez:
    /// tür ilk görülünce kaydolur, öldürülenler her savaşta sayılır. Keşif ve ustalık kademeleri bir kez elmas verir;
    /// ustalık ayrıca o türe kalıcı hasar bonusu verir (ödül alınmasa da hemen geçerli).</summary>
    public static class Bestiary
    {
        public static string[] Order => BattleData.TypeOrder;
        public static int Count => BattleData.TypeOrder.Length;

        public static readonly int[] KillAt = { 30, 150, 600 };     // ustalık kademeleri (toplam öldürme)
        public static readonly int[] TierGems = { 10, 20, 40 };
        public const int FindGems = 10;
        public const float TierDmg = .03f;                         // kademe başına o türe +%3 hasar

        /// <summary>Nasıl yenilir: türün sırasıyla.</summary>
        public static readonly string[] Tips =
        {
            Dil.T("Uzaktan vur, canı yarıya inince hızlanır: önce zayıflayanı bitir."),
            Dil.T("Atılmadan önce kısa durur. Yakına gelmeden vurmak için orduyu önüne çek."),
            Dil.T("Asit önüne düşer ve yolla birlikte kayar: birikintiye girmeden yana geç."),
            Dil.T("Zırh çubuğu bitene kadar hasarın yarısı gider. Yeteneği zırhlılara sakla."),
            Dil.T("Öldürünce iki küçük zombi çıkar: hemen arkasından ateşe devam et."),
            Dil.T("Kayası 3 kurşunla düşer: kayanın hizasında kal ve vur, kaçmak zorunda kalmazsın."),
            Dil.T("Silikleşince kurşun geçer. Görünür olduğu anı bekle ya da yeteneği kullan."),
            Dil.T("Dalgası durdurulamaz ama yavaştır: geldiğini görünce şerit değiştir."),
            Dil.T("İlk ölümde ayağa kalkar ama dirilirken hareketsizdir: ikinci kez çabuk bitir."),
            Dil.T("Buz mermisini kurşunla düşür; değerse ateşin yavaşlar."),
            Dil.T("Yakında ölürse patlar: alev zombisini ordudan uzaktayken bitir."),
            Dil.T("Yanındakileri iyileştirir: kalabalıkta önce onu hedefle."),
        };

        public static int Index(string id) => Array.IndexOf(BattleData.TypeOrder, id);
        public static bool Seen(SaveData d, int i) => (d.bestSeen & (1 << i)) != 0;
        public static int Kills(SaveData d, int i) => d.bestKills != null && i < d.bestKills.Length ? d.bestKills[i] : 0;
        public static int Mastery(SaveData d, int i) { int k = Kills(d, i), m = 0; foreach (int a in KillAt) if (k >= a) m++; return m; }
        static int Taken(SaveData d, int i) => d.bestTier != null && i < d.bestTier.Length ? d.bestTier[i] : 0;   // 0 yok, 1 keşif, 2..4 ustalık
        public static int SeenCount(SaveData d) { int c = 0; for (int i = 0; i < Count; i++) if (Seen(d, i)) c++; return c; }
        public static int StarCount(SaveData d) { int c = 0; for (int i = 0; i < Count; i++) c += Mastery(d, i); return c; }

        /// <summary>Alınmamış elmas ödülü.</summary>
        public static int PendingGems(SaveData d, int i)
        {
            if (!Seen(d, i)) return 0;
            int t = Taken(d, i), g = t < 1 ? FindGems : 0, m = Mastery(d, i);
            for (int k = Math.Max(0, t - 1); k < m; k++) g += TierGems[k];
            return g;
        }
        public static int PendingGems(SaveData d) { int g = 0; for (int i = 0; i < Count; i++) g += PendingGems(d, i); return g; }
        public static bool AnyClaim(SaveData d) => PendingGems(d) > 0;

        /// <summary>Bütün ödülleri tek seferde işaretler; dönen elmas (cüzdana çağıran ekler).</summary>
        public static int ClaimAll(SaveData d)
        {
            Ensure(d); int g = 0;
            for (int i = 0; i < Count; i++) { int p = PendingGems(d, i); if (p <= 0) continue; g += p; d.bestTier[i] = 1 + Mastery(d, i); }
            return g;
        }

        /// <summary>Savaş bitince: görülen türler ve öldürülenler kayda geçer.</summary>
        public static void Record(SaveData d, BattleSim s)
        {
            if (s == null) return;
            Ensure(d);
            d.bestSeen |= s.seenMask;
            for (int i = 0; i < Count && i < s.killsByType.Length; i++) d.bestKills[i] += s.killsByType[i];
        }

        /// <summary>Ustalık hasar bonusları (kademeye ulaşınca hemen geçerli).</summary>
        public static void Apply(SaveData d, BattleMods m)
        {
            float[] t = null;
            for (int i = 0; i < Count; i++)
            {
                int ms = Mastery(d, i); if (ms <= 0) continue;
                t ??= Ones(); t[i] = 1 + TierDmg * ms;
            }
            m.typeDmg = t;
        }
        static float[] Ones() { var a = new float[BattleData.TypeOrder.Length]; for (int i = 0; i < a.Length; i++) a[i] = 1; return a; }

        /// <summary>Türün ilk çıktığı bölüm (keşfedilmemiş kartta ipucu).</summary>
        public static int FirstLevel(int i)
        {
            var T = BattleData.Types[Order[i]];
            return T.maps != null && T.maps.Length > 0 ? T.maps[0] * 5 + 1 : T.unlock;
        }

        public static void Ensure(SaveData d)
        {
            if (d.bestKills == null || d.bestKills.Length < Count) { var a = new int[Count]; d.bestKills?.CopyTo(a, 0); d.bestKills = a; }
            if (d.bestTier == null || d.bestTier.Length < Count) { var a = new int[Count]; d.bestTier?.CopyTo(a, 0); d.bestTier = a; }
        }
    }

    /// <summary>Kâbus: rozeti alınmış patronla daha zor tekrar savaş. Koşu atlanır, patron oyuncunun ilerlemesine göre güçlenir,
    /// canı ×1,5 ve özel saldırısı 1,6 kat sık. İlk zafer: ganimet Efsanevi olur (★) ve elmas. Hak sınırı ve bedeli yok.</summary>
    public static class Nightmare
    {
        public const float SpecRate = 1.6f;
        /// <summary>Patron canı çarpanı (patron sırasıyla): patronu yeni geçen ortalama oyuncu ~%30-50 kazanır, güçlendikçe kolaylaşır.</summary>
        public static float[] HpMul = { 6.5f, 3.8f, 3.4f, 2.4f, 1.5f, 1.4f, 1f, 1.1f, 1f, 1f };
        public const int WinGems = 50;

        public static bool Open(SaveData d, int b) => BossRelics.Has(d, b);
        public static bool Won(SaveData d, int b) => (d.nightmareWins & (1 << b)) != 0;
        /// <summary>Patronun kendi bölümü: sonradan güçlenen oyuncu için kolaylaşır (geri dönme hedefi).</summary>
        public static int Level(int b) => Math.Max(10, Math.Min(Balance.MaxLevel, (b + 1) * 10));

        public static void Setup(BattleSim s, int b)
        {
            var F = s.L.fin;
            if (!F.boss) F.hp *= Balance.BossHp * Balance.BossEase(s.lv);
            F.boss = true; F.bossIndex = b; F.name = Dil.T("Kâbus ") + BattleData.BossNames[b]; F.color = BattleData.BossColors[b];
            F.sc = 3.6f + s.lv / 100f * .8f; F.typeId = null;
            F.hp = (float)Math.Ceiling(F.hp * HpMul[Math.Max(0, Math.Min(9, b))]);
            s.SkipToFinal(1f);
            s.specRate = SpecRate;
            s.noFatigue = true;   // Kâbus yorulmaz: ordu tükenmeden indirmek gerekir
        }

        /// <summary>Zafer: ilk kezse ganimet ★ (Efsanevi) olur. Dönen elmas (cüzdana çağıran ekler).</summary>
        public static int OnWin(SaveData d, int b)
        {
            if (Won(d, b)) return 0;
            d.nightmareWins |= 1 << b;
            foreach (var g in d.gear) if (g.relic == b + 1) g.rarity = 3;
            return WinGems;
        }
    }
}
