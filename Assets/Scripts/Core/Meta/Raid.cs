using System;
using System.Collections.Generic;
using SuruSavasi.Core.Battle;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Köy yağması (3. aşama, Clash tarzı, şimdilik bot köylerle). Gücü sana yakın 3 rakip köy listelenir; eğittiğin askerlerle
    /// saldırırsın (köyün önündeki yol + kapılar + köy muhafızı). Yıkım yüzdesi kadar ganimet (depolarının %25'i) ve yıldıza göre kupa.
    /// Kupa arenayı belirler; üst arenada köyler zengin, galibiyet bonusu büyük. İlk yağmandan sonra bot köyler de sana saldırır:
    /// savunman (Kale Duvarı + Gözetleme Kulesi) tutmazsa korunan miktarın üstündeki kaynağının bir kısmı gider ve 12 saat kalkan alırsın.
    /// Seni yağmalayanlara bir kez intikam saldırısı yapabilirsin (+%50 ganimet). Sunucu gelince rakipler gerçek oyuncuların köyleri olur.</summary>
    public static class Raid
    {
        public const int Unlock = 10, Slots = 3, ShieldHours = 12, LogMax = 10;
        public const float LootShare = .25f, RevengeMul = 1.5f;
        public static readonly string[] ArenaNames = { Dil.T("Bronz Arena"), Dil.T("Gümüş Arena"), Dil.T("Altın Arena"), Dil.T("Kristal Arena"), Dil.T("Şampiyon Arena"), Dil.T("Efsane Arena") };
        public static readonly string[] ArenaColors = { "#d08a4a", "#cfd8dc", "#ffd23f", "#7fe8ff", "#ff8a65", "#c07bff" };
        public static readonly int[] ArenaAt = { 0, 400, 800, 1400, 2000, 3000 };

        /// <summary>Saat kaynağı (UTC ms; testlerde değiştirilir).</summary>
        public static Func<long> Clock = () => GameClock.UnixMs;
        static long Now => Clock();

        public static bool Open(SaveData d) => d.unlocked >= Unlock;

        // ---------------- Arena ----------------
        public static int Arena(int trophies) { int a = 0; for (int i = 0; i < ArenaAt.Length; i++) if (trophies >= ArenaAt[i]) a = i; return a; }
        public static int ArenaOf(SaveData d) => Arena(d.raidTrophies);
        /// <summary>Galibiyet bonusu (altın, 3 yıldızda tamamı): arena yükseldikçe ve bölüm ilerledikçe artar.</summary>
        public static int WinBonus(SaveData d) => (int)(120 * (1 + ArenaOf(d)) * (1 + Math.Min(100, d.unlocked) / 20f));
        /// <summary>Sonraki arenaya (cur, need); son arenadaysa need = 0.</summary>
        public static (int cur, int need) ArenaProgress(SaveData d)
        {
            int a = ArenaOf(d); if (a >= ArenaAt.Length - 1) return (d.raidTrophies - ArenaAt[a], 0);
            return (d.raidTrophies - ArenaAt[a], ArenaAt[a + 1] - ArenaAt[a]);
        }

        // ---------------- Köyler ----------------
        static readonly string[] Names =
        {
            Dil.T("Kurt Kalesi"), Dil.T("Demir Köy"), Dil.T("Kızılyurt"), Dil.T("Karakaya"), Dil.T("Sisli Vadi"), Dil.T("Yanık Ova"), Dil.T("Taşhisar"), Dil.T("Kuzgun Yuvası"), Dil.T("Ayazköy"), Dil.T("Boz Tepe"),
            Dil.T("Çakal Obası"), Dil.T("Gökbayır"), Dil.T("Kara Orman"), Dil.T("Yıldızlı Köy"), Dil.T("Selvi Köyü"), Dil.T("Eski Kale"), Dil.T("Kuru Dere"), Dil.T("Kartal Yuvası"), Dil.T("Paslı Değirmen"),
            Dil.T("Kayıp Kasaba"), Dil.T("Sarıtaş"), Dil.T("Uzun Yayla"), Dil.T("Gümüşsu"), Dil.T("Ateş Ocağı")
        };
        static readonly string[] Tags = { "KRT", "DMR", "AK", "YLD", "BZK", Dil.T("SİS"), Dil.T("ATŞ"), Dil.T("GÖK"), "KZL", Dil.T("TAŞ") };

        public class Village
        {
            public int seed, slot = -1, logIdx = -1, hq, trophies, power, gold, iron, food;
            public string name, owner, tag; public float hard; public bool revenge;
            public int LootGold => (int)(gold * LootShare * (revenge ? RevengeMul : 1));
            public int LootIron => (int)(iron * LootShare * (revenge ? RevengeMul : 1));
            public int LootFood => (int)(food * LootShare * (revenge ? RevengeMul : 1));
        }

        static int H(int a, int b, int c = 0) => WorldMap.H(a, b, c, 31);

        /// <summary>Tohumdan köy kurar (aynı tohum → aynı köy). Depo: sahibinin 6–14 saatlik üretimi, arenaya göre zenginleşir.</summary>
        public static Village Make(SaveData d, int seed)
        {
            var r = new Random(seed);
            int my = Math.Max(200, Alliance.Power(d));
            float ratio = .86f + (float)r.NextDouble() * .3f;
            int hqMy = Math.Max(1, Progress.Level(d, BuildingKind.Headquarters));
            float hrs = 6 + (float)r.NextDouble() * 8, rich = 1 + .12f * ArenaOf(d);
            float floor = 500 * (1 + Math.Min(100, d.unlocked) / 10f);
            var v = new Village
            {
                seed = seed,
                name = Names[r.Next(Names.Length)],
                owner = Alliance.BotName(r.Next(1000)),
                tag = Tags[r.Next(Tags.Length)],
                hq = Math.Max(1, Math.Min(Progress.HqMax, hqMy + r.Next(-1, 2))),
                trophies = Math.Max(0, d.raidTrophies + r.Next(-70, 71)),
                power = (int)(my * ratio),
                hard = ratio,
                gold = (int)(Math.Max(floor, BaseLogic.RateGold(d) * 60 * hrs) * rich * (.8f + (float)r.NextDouble() * .4f)),
                iron = (int)(Math.Max(floor * .5f, BaseLogic.RateIron(d) * 60 * hrs) * rich * (.8f + (float)r.NextDouble() * .4f)),
                food = (int)(Math.Max(floor * .7f, BaseLogic.RateFood(d) * 60 * hrs) * rich * (.8f + (float)r.NextDouble() * .4f)),
            };
            return v;
        }

        static void Fix(SaveData d)
        {
            if (d.raidPick == null || d.raidPick.Length < Slots) { var p = new int[Slots]; d.raidPick?.CopyTo(p, 0); d.raidPick = p; }
            if (d.raidSeed == 0) d.raidSeed = 1 + (Environment.TickCount & 0xfffff);   // her oyuncuya farklı rakipler
        }
        /// <summary>Şu anki 3 rakip.</summary>
        public static List<Village> Opponents(SaveData d)
        {
            Fix(d); var l = new List<Village>();
            for (int i = 0; i < Slots; i++) { var v = Make(d, H(d.raidSeed + 7, i, d.raidPick[i])); v.slot = i; l.Add(v); }
            return l;
        }
        /// <summary>"Yeni rakipler" ücreti (altın).</summary>
        public static int NextCost(SaveData d) => 20 + 6 * Math.Min(100, d.unlocked);
        public static void NextOpponents(SaveData d) { Fix(d); d.raidSeed++; }

        // ---------------- Ordu ----------------
        /// <summary>Saldırı için en az bu kadar eğitimli asker gerekir (kışla kapasitesinin yarısı, en az 5).</summary>
        public static int MinTroops(SaveData d) => Troops.Capacity(d) <= 0 ? int.MaxValue : Math.Max(5, Troops.Capacity(d) / 2);
        /// <summary>Saldırabilir misin? Hata metni ya da null.</summary>
        public static string CanAttack(SaveData d)
        {
            if (!Open(d)) return Dil.F("Yağma {0}. bölümde açılır", Unlock);
            if (Troops.Capacity(d) <= 0) return Dil.T("Önce Kışla kur");
            if (d.troops < MinTroops(d)) return Dil.F("En az {0} eğitimli asker gerekli (Kışla'da eğit)", MinTroops(d));
            return null;
        }

        // ---------------- Savaş ----------------
        /// <summary>Savaşın kampanya karşılığı: ilerlemenin biraz gerisi; zorluk köyün gücüyle (0,86–1,16).</summary>
        public static int BattleLevel(SaveData d)
        {
            int lv = Math.Max(1, Math.Min(Balance.MaxLevel, d.unlocked - 3));
            while (lv > 1 && (lv % 10 == 0 || lv % 10 == 9)) lv--;   // bölüm sonu patronu ve ondan önceki zor bölüm değil
            return lv;
        }
        public static float BossHpMul = 1f;
        // Muhafız canı ilerlemeye göre (Tools/battle/run_battle.ps1 ile ölçüldü: ortalama oyuncu, kışla dolu ordu, orta köyde 2+ yıldız ~%60-85)
        static readonly int[] MulAt = { 10, 21, 31, 41, 51, 61, 71, 81, 91, 101 };
        static readonly float[] MulV = { 3.4f, 3.0f, 2.6f, 1.8f, 1.2f, .8f, .9f, .5f, .6f, .33f };
        public static float StageMul(int unlocked)
        {
            if (unlocked <= MulAt[0]) return MulV[0];
            for (int i = 1; i < MulAt.Length; i++)
                if (unlocked <= MulAt[i]) return MulV[i - 1] + (MulV[i] - MulV[i - 1]) * (unlocked - MulAt[i - 1]) / (float)(MulAt[i] - MulAt[i - 1]);
            return MulV[MulV.Length - 1];
        }
        /// <summary>Köyün önündeki son düşman grubu "köy muhafızı"na dönüşür (patron gibi tek hedef, zayıf noktası var).</summary>
        public static void SetupBattle(BattleSim s, Village v)
        {
            var F = s.L.fin;
            int bi = Math.Abs(v.seed) % BattleData.BossNames.Length;
            if (!F.boss) F.hp *= Balance.BossHp * Balance.BossEase(s.lv);
            F.boss = true; F.bossIndex = bi; F.name = v.name + Dil.T(" Muhafızı"); F.color = BattleData.BossColors[bi];
            F.sc = 3.2f + s.lv / 100f * .8f; F.typeId = null;
            F.hp = (float)Math.Ceiling(F.hp * BossHpMul * StageMul(s.lv + 3) * WorldMap.LateEase(s.lv));
        }
        /// <summary>Yıkım (0–1): kazandıysan 1; muhafıza ulaştıysan %50 + muhafızın canından indirilen kadar; ulaşamadıysan yolun yarısı kadar.</summary>
        public static float Destruction(BattleSim s)
        {
            if (s.state == BattleState.Won) return 1;
            if (s.boss != null) return .5f + .5f * Math.Max(0, Math.Min(1, 1 - s.boss.hp / s.boss.max));
            return .5f * Math.Max(0, Math.Min(1, s.scroll / Math.Max(1, s.endScroll)));
        }
        /// <summary>Yıldız: %50 yıkım 1, köyü düşürmek 2, ordunun yarısı ayaktayken düşürmek 3.</summary>
        public static int Stars(BattleSim s, float destr)
        {
            if (s.state == BattleState.Won) return s.n >= s.peak * .5f ? 3 : 2;
            return destr >= .5f ? 1 : 0;
        }

        public class Result { public int stars, trophies, bonus; public float destr; public LevelReward loot; }
        /// <summary>Kupa: kazanınca 8–40 (rakip senden yüksekse çok), kaybedince 5–25.</summary>
        public static int TrophyGain(SaveData d, Village v, int stars)
        {
            int diff = v.trophies - d.raidTrophies;
            if (stars <= 0) return -Math.Max(5, Math.Min(25, 14 - diff / 15));
            return (int)Math.Round(Math.Max(8, Math.Min(40, 22 + diff / 12)) * (.6f + .2f * stars));
        }
        /// <summary>Saldırı bitti: ganimet, bonus ve kupa uygulanır (kaynakları çağıran verir), rakip yenilenir, kalkan düşer.</summary>
        public static Result Finish(SaveData d, Village v, float destr, int stars)
        {
            destr = Math.Max(0, Math.Min(1, destr));
            var res = new Result { stars = stars, destr = destr };
            res.loot = new LevelReward { gold = (int)(v.LootGold * destr), iron = (int)(v.LootIron * destr), food = (int)(v.LootFood * destr) };
            if (stars > 0) { res.bonus = WinBonus(d) * stars / 3; res.loot.gold += res.bonus; }
            res.trophies = TrophyGain(d, v, stars);
            d.raidTrophies = Math.Max(0, d.raidTrophies + res.trophies);
            d.raidBest = Math.Max(d.raidBest, d.raidTrophies);
            d.raidCount++; if (stars > 0) d.raidWins++;
            d.shieldUntil = 0;                                     // saldırmak kalkanı kaldırır
            if (d.raidDefAt == 0) d.raidDefAt = Now + Gap(Now);    // ilk yağmadan sonra bot köyler de saldırmaya başlar
            Fix(d);
            if (v.slot >= 0) d.raidPick[v.slot]++;
            if (v.revenge && v.logIdx >= 0 && v.logIdx < d.raidLog.Count) { var p = d.raidLog[v.logIdx].Split('|'); if (p.Length >= 10) { p[9] = "1"; d.raidLog[v.logIdx] = string.Join("|", p); } }
            return res;
        }

        // ---------------- Savunma (botların sana saldırısı) ----------------
        static long Gap(long at) => (5 + H((int)(at / 60000 % int.MaxValue), 3) % 6) * 3600000L;   // 5–10 saat
        public static bool Shielded(SaveData d) => Now < d.shieldUntil;
        public static TimeSpan ShieldLeft(SaveData d) => TimeSpan.FromMilliseconds(Math.Max(0, d.shieldUntil - Now));
        /// <summary>Saldırıya karşı korunan kaynak (her biri için).</summary>
        public static int Protected(SaveData d) => (int)(1000 * (1 + Progress.Level(d, BuildingKind.Headquarters)) * (1 + Math.Min(100, d.unlocked) / 20f));
        /// <summary>Savunmanın tutma ihtimali: Kale Duvarı ve Gözetleme Kulesi seviyesiyle artar (%25–80).</summary>
        public static float DefenseChance(SaveData d) => Math.Max(.25f, Math.Min(.8f, .25f + .025f * (Progress.Level(d, BuildingKind.Wall) + Progress.Level(d, BuildingKind.Tower))));

        /// <summary>Geçen sürede gelen bot saldırılarını işler (en çok 3). Yeni kayıt sayısını döndürür.</summary>
        public static int Tick(SaveData d)
        {
            if (!Open(d) || d.raidCount == 0 || d.raidDefAt == 0) return 0;
            if (d.raidLog == null) d.raidLog = new List<string>();
            long now = Now; int n = 0;
            while (d.raidDefAt <= now)
            {
                long at = d.raidDefAt;
                if (n >= 3) { d.raidDefAt = now + Gap(now); break; }
                if (at < d.shieldUntil) { d.raidDefAt = d.shieldUntil + Gap(at); continue; }
                Defend(d, at); n++;
                d.raidDefAt = Math.Max(at, d.shieldUntil) + Gap(at);
            }
            return n;
        }

        static void Defend(SaveData d, long at)
        {
            int seed = H((int)(at / 1000 % int.MaxValue), 77);
            var r = new Random(seed); var v = Make(d, seed);
            bool held = r.NextDouble() < DefenseChance(d);
            int g = 0, i = 0, f = 0, tr;
            if (held) tr = 5 + r.Next(6);
            else
            {
                int prot = Protected(d);
                g = (int)(.12f * Math.Max(0, d.gold - prot)); i = (int)(.12f * Math.Max(0, d.iron - prot)); f = (int)(.12f * Math.Max(0, d.food - prot));
                d.gold -= g; d.iron -= i; d.food -= f;
                tr = -(10 + r.Next(11));
                d.shieldUntil = at + ShieldHours * 3600000L;
            }
            d.raidTrophies = Math.Max(0, d.raidTrophies + tr);
            d.raidLog.Insert(0, $"{seed}|{v.name}|{v.owner}|{at}|{(held ? 1 : 0)}|{g}|{i}|{f}|{tr}|0");
            while (d.raidLog.Count > LogMax) d.raidLog.RemoveAt(d.raidLog.Count - 1);
        }

        public class Entry { public int idx, seed, gold, iron, food, trophies; public string name, owner; public long at; public bool held, revenged; }
        public static List<Entry> Log(SaveData d)
        {
            var l = new List<Entry>(); if (d.raidLog == null) return l;
            for (int k = 0; k < d.raidLog.Count; k++)
            {
                var p = d.raidLog[k].Split('|'); if (p.Length < 10) continue;
                l.Add(new Entry { idx = k, seed = int.Parse(p[0]), name = p[1], owner = p[2], at = long.Parse(p[3]), held = p[4] == "1", gold = int.Parse(p[5]), iron = int.Parse(p[6]), food = int.Parse(p[7]), trophies = int.Parse(p[8]), revenged = p[9] == "1" });
            }
            return l;
        }
        /// <summary>İntikam hedefi: seni yağmalayan köy (+%50 ganimet), bir kez.</summary>
        public static Village Revenge(SaveData d, Entry e)
        {
            if (e == null || e.held || e.revenged) return null;
            var v = Make(d, e.seed); v.revenge = true; v.logIdx = e.idx; v.name = e.name; v.owner = e.owner;
            return v;
        }
        public static int Unseen(SaveData d) { int n = 0; foreach (var e in Log(d)) if (e.at > d.raidSeen) n++; return n; }
        public static void MarkSeen(SaveData d) => d.raidSeen = Now;

        /// <summary>Üs düğmesinde kırmızı nokta: görülmemiş savunma kaydı ya da ordu hazır.</summary>
        public static bool AnyTodo(SaveData d) => Open(d) && (Unseen(d) > 0 || (d.raidCount == 0 && CanAttack(d) == null));
    }
}
