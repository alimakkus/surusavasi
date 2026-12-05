using System;
using System.Collections.Generic;
using SuruSavasi.Core.Battle;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Dünya haritası (1. aşama, botlarla). 200×200 karelik bölge; merkez en tehlikeli (zombi seviyesi 30), köşeler en kolay (1).
    /// Haritada: senin üssün, ittifak üyelerinin üsleri, rakip ittifaklar, bayraklar/toprak, 4 saatte bir yenilenen zombi sürüleri,
    /// zombi kesince bazen ortaya çıkan patronlar ve ittifak üyelerinin başlattığı toplu saldırılar. Enerji ile avlanılır;
    /// ışınlanma ile üs taşınır. Her şey kimlik + zamandan hesaplanır, kayıtta yalnızca oyuncunun kendi izleri tutulur.
    /// Sunucu gelince aynı kurallar gerçek oyuncu konumlarıyla çalışır.</summary>
    public static class WorldMap
    {
        public const int Size = 200, Zone = 20, Zones = Size / Zone, PerZone = 14;
        public const int EnergyMaxBase = 100, EnergyRegenSec = 300;
        public const int CostZombie = 8, CostRally = 15, CostJoin = 10;
        public const int AdEnergy = 30, AdPerDay = 3, GemEnergy = 50, GemEnergyCost = 60;
        public const int TeleportGems = 200, RallySeconds = 300, RallyMax = 8, BossHours = 8, BossChance = 22, MaxMarks = 10;
        public const int HqRadius = 6, FlagRadius = 5, FlagReach = 12;
        public const long WindowMs = 4L * 3600 * 1000;

        /// <summary>Saat kaynağı: UTC milisaniye (testlerde değiştirilir).</summary>
        public static Func<long> Clock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        static long Now => Clock();
        public static long Window => Now / WindowMs;
        static string Today => DateTimeOffset.FromUnixTimeMilliseconds(Now).ToLocalTime().ToString("yyyyMMdd");

        public static bool Open(SaveData d) => d.unlocked >= Alliance.OpenAt;

        static int H(int a, int b, int c = 0, int e = 0)
        {
            unchecked
            {
                uint h = 2166136261;
                h = (h ^ (uint)a) * 16777619; h = (h ^ (uint)b) * 16777619; h = (h ^ (uint)c) * 16777619; h = (h ^ (uint)e) * 16777619;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (int)(h & 0x7fffffff);
            }
        }
        static int Hs(string s) { unchecked { int h = 17; foreach (var c in s) h = h * 31 + c; return h; } }
        static int Cheb(int ax, int ay, int bx, int by) => Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by));
        public static bool InBounds(int x, int y) => x >= 1 && y >= 1 && x <= Size - 2 && y <= Size - 2;

        // ---------------- Zorluk ----------------
        /// <summary>Bölge seviyesi: merkez 30, kenarlar 1 (kare halkalar; kenardan her ~3,3 kare içeri 1 seviye).</summary>
        public static int ZoneLevel(int x, int y)
        {
            double r = Math.Max(Math.Abs(x - Size / 2.0), Math.Abs(y - Size / 2.0)) / (Size / 2.0);   // kare halkalar
            return Math.Max(1, Math.Min(30, 1 + (int)((1 - r) * 30)));
        }
        /// <summary>Oyuncunun saldırabileceği en yüksek zombi seviyesi (kampanya ilerlemesine göre).</summary>
        public static int MaxAttack(SaveData d) => Math.Max(1, Math.Min(30, (d.unlocked + 2) / 3 + 1));
        /// <summary>Zombi seviyesinin savaştaki karşılığı (kampanya bölümü).</summary>
        public static int CampaignLevel(int lvl) => Math.Max(1, Math.Min(Balance.MaxLevel, 3 * lvl - 2));

        // ---------------- Varlıklar ----------------
        public enum Kind { Me, Member, Rival, Zombie, Boss, AllyBoss }
        public class Ent { public Kind kind; public int x, y, lvl, hp; public string key, name, tag, color; public long until; public bool mine, gold; }

        /// <summary>İlk açılışta üssü kolay bir bölgeye (seviye 1–4) yerleştirir.</summary>
        public static void Ensure(SaveData d)
        {
            if (d.mapX > 0 && d.mapY > 0) return;
            int seed = d.allySeed != 0 ? d.allySeed : 4242;
            for (int i = 0; i < 400; i++)
            {
                int x = 10 + H(seed, i, 1) % (Size - 20), y = 10 + H(seed, i, 2) % (Size - 20);
                if (ZoneLevel(x, y) > 4) continue;
                d.mapX = x; d.mapY = y;
                if (IsFree(d, x, y, true)) return;
            }
            d.mapX = 8; d.mapY = 8;
        }

        /// <summary>Bot ittifakın merkezi (karargâh) kimlikten; kendi ittifakında kurduğun yer.</summary>
        public static (int x, int y) Center(SaveData d)
        {
            if (d.allyOwn && d.allyCx > 0) return (d.allyCx, d.allyCy);
            return CenterOf(d.allyId);
        }
        public static (int x, int y) CenterOf(int id) => (25 + H(id, 11) % (Size - 50), 25 + H(id, 12) % (Size - 50));

        /// <summary>Üye üsleri: karargâhın çevresinde, isme göre sabit konumlar.</summary>
        public static List<Ent> MemberBases(SaveData d)
        {
            var list = new List<Ent>();
            if (!Alliance.Joined(d)) return list;
            var (cx, cy) = Center(d); var info = Alliance.Mine(d);
            var used = new HashSet<int> { d.mapX * 1000 + d.mapY };
            foreach (var m in Alliance.MembersOf(d))
            {
                if (m.me) continue;
                int h = Hs(m.name) ^ d.allyId, k = 0, x, y;
                do { x = cx + (H(h, k, 1) % 15) - 7; y = cy + (H(h, k, 2) % 15) - 7; k++; } while ((used.Contains(x * 1000 + y) || !InBounds(x, y)) && k < 30);
                used.Add(x * 1000 + y);
                list.Add(new Ent { kind = Kind.Member, x = x, y = y, name = m.name, tag = info.tag, color = info.color, lvl = m.role });
            }
            return list;
        }

        /// <summary>Çevredeki 4 rakip ittifak (oyuncuya göre sabit).</summary>
        public static List<int> Rivals(SaveData d)
        {
            var list = new List<int>(); int seed = d.allySeed != 0 ? d.allySeed : 4242;
            for (int k = 0; list.Count < 4 && k < 20; k++) { int id = 1000 + H(seed, k, 77) % 90000; if (id != d.allyId && !list.Contains(id)) list.Add(id); }
            return list;
        }
        public static List<Ent> RivalBases(SaveData d)
        {
            var list = new List<Ent>();
            foreach (int id in Rivals(d))
            {
                var info = Alliance.Describe(id); var (cx, cy) = CenterOf(id);
                for (int i = 0; i < 10; i++)
                {
                    int x = cx + H(id, i, 3) % 15 - 7, y = cy + H(id, i, 4) % 15 - 7;
                    if (!InBounds(x, y)) continue;
                    list.Add(new Ent { kind = Kind.Rival, x = x, y = y, name = Alliance.BotName(H(id, i, 5)), tag = info.tag, color = info.color, key = id.ToString() });
                }
            }
            return list;
        }

        // ---------------- Toprak ve bayraklar ----------------
        public class Flag { public int x, y; public bool hq; }
        /// <summary>Bir ittifakın karargâhı + bayrakları. Kendi ittifakında bayraklar kayıttan; bot ittifakta sabit halka.</summary>
        public static List<Flag> FlagsOf(SaveData d, int id, bool mine)
        {
            var list = new List<Flag>();
            var (cx, cy) = mine ? Center(d) : CenterOf(id);
            list.Add(new Flag { x = cx, y = cy, hq = true });
            if (mine && d.allyOwn)
            {
                foreach (var s in d.allyFlags) { var p = s.Split('|'); if (p.Length == 2) list.Add(new Flag { x = int.Parse(p[0]), y = int.Parse(p[1]) }); }
                return list;
            }
            int lv = mine ? Alliance.Level(d) : Alliance.Describe(id).baseLevel;
            int n = Math.Min(8, 2 + lv);
            for (int i = 0; i < n; i++)
            {
                double a = (i * 2 * Math.PI / n) + (H(id, 9) % 100) / 100.0;
                int x = cx + (int)Math.Round(Math.Cos(a) * 9), y = cy + (int)Math.Round(Math.Sin(a) * 9);
                if (InBounds(x, y)) list.Add(new Flag { x = x, y = y });
            }
            return list;
        }
        static bool Covers(List<Flag> fl, int x, int y)
        {
            foreach (var f in fl) if (Cheb(f.x, f.y, x, y) <= (f.hq ? HqRadius : FlagRadius)) return true;
            return false;
        }
        public static bool InMyTerritory(SaveData d, int x, int y) => Alliance.Joined(d) && Covers(FlagsOf(d, d.allyId, true), x, y);
        public static int RivalAt(SaveData d, int x, int y) { foreach (int id in Rivals(d)) if (Covers(FlagsOf(d, id, false), x, y)) return id; return 0; }
        public static bool HomeInTerritory(SaveData d) => InMyTerritory(d, d.mapX, d.mapY);

        public static int MaxFlags(SaveData d) => 2 + Alliance.Level(d) + AllianceTech.Lv(d, AllianceTech.Border);
        public static int FlagCost(SaveData d) => (int)(1500 * (1 + d.allyFlags.Count) * (1 + Math.Min(100, d.unlocked) / 25f));
        /// <summary>Bayrak dikilebilir mi? (yalnızca kendi ittifakının lideri) Hata metni ya da null.</summary>
        public static string CanFlag(SaveData d, int x, int y)
        {
            if (!d.allyOwn) return "Yalnızca kendi ittifakının lideri bayrak diker";
            if (!InBounds(x, y)) return "Harita dışı";
            if (d.allyFlags.Count >= MaxFlags(d)) return $"Bayrak sınırı: {MaxFlags(d)} (ittifak seviyesi ve Sınır Genişletme artırır)";
            var mine = FlagsOf(d, d.allyId, true); bool near = false;
            foreach (var f in mine) { if (f.x == x && f.y == y) return "Burada zaten bayrak var"; if (Cheb(f.x, f.y, x, y) <= FlagReach) near = true; }
            if (!near) return $"Bayrak, toprağına en çok {FlagReach} kare uzakta olmalı";
            if (RivalAt(d, x, y) != 0) return "Burası rakip ittifakın toprağı";
            return null;
        }
        public static bool PlaceFlag(SaveData d, int x, int y)
        {
            if (CanFlag(d, x, y) != null) return false;
            d.allyFlags.Add($"{x}|{y}");
            Alliance.Say(d, "Sistem", $"X:{x} Y:{y} noktasına bayrak dikildi.");
            return true;
        }
        public static void RemoveFlag(SaveData d, int x, int y) => d.allyFlags.Remove($"{x}|{y}");

        /// <summary>Üretim çarpanı: Bereket teknolojisi + üssün ittifak toprağındaysa %5.</summary>
        public static float ProdMul(SaveData d)
        {
            if (!Alliance.Joined(d)) return 1f;
            return 1f + .02f * AllianceTech.Lv(d, AllianceTech.Harvest) + (HomeInTerritory(d) ? .05f : 0f);
        }

        // ---------------- Zombiler ----------------
        static string ZKey(long w, int x, int y) => $"z{w}_{x}_{y}";
        static void Clean(SaveData d)
        {
            string pre = "z" + Window + "_", gpre = "g" + Window + "_";
            d.mapKilled.RemoveAll(k => !k.StartsWith(pre) && !k.StartsWith(gpre));
            long now = Now;
            d.mapBosses.RemoveAll(s => { var p = s.Split('|'); return p.Length < 7 || long.Parse(p[5]) < now || int.Parse(p[4]) <= 0; });
            d.mapJoined.RemoveAll(s => { var p = s.Split('|'); return p.Length < 4 || (p[3] == "1" && long.Parse(p[1]) < now - WindowMs); });
        }

        /// <summary>Bir dikdörtgendeki zombiler (bu 4 saatlik pencerede, kesilmemiş olanlar).</summary>
        public static List<Ent> ZombiesIn(SaveData d, int x0, int y0, int x1, int y1)
        {
            Clean(d);
            var list = new List<Ent>(); long w = Window;
            for (int zx = Math.Max(0, x0 / Zone); zx <= Math.Min(Zones - 1, x1 / Zone); zx++)
                for (int zy = Math.Max(0, y0 / Zone); zy <= Math.Min(Zones - 1, y1 / Zone); zy++)
                    for (int i = 0; i < PerZone; i++)
                    {
                        int x = zx * Zone + H((int)w, zx, zy, i) % Zone, y = zy * Zone + H((int)w, zx, zy, i + 50) % Zone;
                        if (x < x0 || x > x1 || y < y0 || y > y1 || !InBounds(x, y)) continue;
                        string k = ZKey(w, x, y);
                        if (d.mapKilled.Contains(k) || Expedition.NodeTile(x, y)) continue;
                        int lvl = Math.Max(1, Math.Min(30, ZoneLevel(x, y) + H((int)w, x, y, 3) % 3 - 1));
                        list.Add(new Ent { kind = Kind.Zombie, x = x, y = y, lvl = lvl, key = k, name = ZombieName(lvl) });
                    }
            if (Invasion.Active)   // Zombi İstilası: her bölgede 3 altın zombi
                for (int zx = Math.Max(0, x0 / Zone); zx <= Math.Min(Zones - 1, x1 / Zone); zx++)
                    for (int zy = Math.Max(0, y0 / Zone); zy <= Math.Min(Zones - 1, y1 / Zone); zy++)
                        for (int i = 0; i < Invasion.GoldPerZone; i++)
                        {
                            int x = zx * Zone + H((int)w, zx, zy, i + 100) % Zone, y = zy * Zone + H((int)w, zx, zy, i + 150) % Zone;
                            if (x < x0 || x > x1 || y < y0 || y > y1 || !InBounds(x, y)) continue;
                            string k = $"g{w}_{x}_{y}";
                            if (d.mapKilled.Contains(k) || Expedition.NodeTile(x, y) || list.Exists(z => z.x == x && z.y == y)) continue;
                            list.Add(new Ent { kind = Kind.Zombie, x = x, y = y, lvl = ZoneLevel(x, y), key = k, name = "Altın Zombi", gold = true });
                        }
            return list;
        }
        static readonly string[] ZNames = { "Aylak Sürü", "Çürük Sürü", "Kemirgen Sürü", "Zırhlı Sürü", "Uluyan Sürü", "Kızıl Sürü" };
        public static string ZombieName(int lvl) => ZNames[Math.Min(ZNames.Length - 1, (lvl - 1) / 5)];
        public static Ent ZombieAt(SaveData d, int x, int y) { foreach (var z in ZombiesIn(d, x, y, x, y)) return z; return null; }

        public static LevelReward ZombieReward(int lvl)
        {
            int g = (int)(80 * (1 + lvl * .6f));
            return new LevelReward { gold = g, iron = g / 3, food = g / 2 };
        }

        /// <summary>Zombi kesildi: kaydeder, ödülü döndürür; şans tutarsa yakınında patron ortaya çıkar (boss != null).</summary>
        public static LevelReward KillZombie(SaveData d, Ent z, out Ent boss)
        {
            boss = null;
            if (!d.mapKilled.Contains(z.key)) d.mapKilled.Add(z.key);
            d.mapKills++;
            if (z.gold) Invasion.Add(d, Invasion.ZombieMedals(z.lvl));
            bool spawn = z.gold ? H((int)Window, z.x, z.y, 8) % Invasion.GoldBossOneIn == 0 : H((int)Window, z.x, z.y, 7) % 100 < BossChance;
            if (spawn || d.mapKills == 3) // 3. av her zaman patron gösterir (tanıtım)
            {
                for (int k = 0; k < 20 && boss == null; k++)
                {
                    int bx = z.x + H(z.x, z.y, k, 1) % 5 - 2, by = z.y + H(z.x, z.y, k, 2) % 5 - 2;
                    if (!IsFree(d, bx, by, false) || BossAt(d, bx, by) != null) continue;
                    int lvl = Math.Min(30, z.lvl + 2);
                    string key = $"b{Window}_{bx}_{by}";
                    d.mapBosses.Add($"{key}|{bx}|{by}|{lvl}|1000|{Now + BossHours * 3600 * 1000L}|1|{(z.gold && spawn ? 1 : 0)}");
                    boss = BossAt(d, bx, by);
                }
            }
            return ZombieReward(z.lvl);
        }

        // ---------------- Patronlar ----------------
        static readonly string[] BNames = { "Çürük Dev", "Kemik Kral", "Zehir Ana", "Demir Kasap", "Kızıl Behemot", "Kıyamet Ayısı" };
        public static string BossName(int lvl) => BNames[Math.Min(BNames.Length - 1, (lvl - 1) / 5)];
        static Ent ParseBoss(string s)
        {
            var p = s.Split('|'); if (p.Length < 7) return null;
            int lvl = int.Parse(p[3]);
            return new Ent { kind = Kind.Boss, key = p[0], x = int.Parse(p[1]), y = int.Parse(p[2]), lvl = lvl, hp = int.Parse(p[4]), until = long.Parse(p[5]), mine = p[6] == "1", gold = p.Length > 7 && p[7] == "1", name = (p.Length > 7 && p[7] == "1" ? "Altın " : "") + BossName(lvl) };
        }
        public static List<Ent> Bosses(SaveData d) { Clean(d); var l = new List<Ent>(); foreach (var s in d.mapBosses) { var b = ParseBoss(s); if (b != null) l.Add(b); } return l; }
        public static Ent BossAt(SaveData d, int x, int y) { foreach (var s in d.mapBosses) { var b = ParseBoss(s); if (b != null && b.x == x && b.y == y && b.hp > 0) return b; } return null; }
        public static Ent BossByKey(SaveData d, string key) { foreach (var s in d.mapBosses) if (s.StartsWith(key + "|")) return ParseBoss(s); return null; }
        static void SetBossHp(SaveData d, string key, int hp)
        {
            for (int i = 0; i < d.mapBosses.Count; i++)
                if (d.mapBosses[i].StartsWith(key + "|")) { var p = d.mapBosses[i].Split('|'); p[4] = Math.Max(0, hp).ToString(); d.mapBosses[i] = string.Join("|", p); }
        }

        // ---------------- Savaş kurulumu (oyun ve denge testi aynı kodu kullanır) ----------------
        // Denge (Tools/battle/run_battle.ps1 ile ölçüldü): zombi kolay av, patron tek başına ~%35-55, 24 askerle ~%65-100.
        public static float ZombieTime = 60, RallyTime = 60, TroopsPerArmy = 15f, ZombieHpMul = 1f, RallyHpMul = 4f;
        public static bool MapFatigue = true;
        /// <summary>Geç bölümlerde (60+) harita savaşları yumuşar: kampanya oradan sonra çok sertleşiyor.</summary>
        public static float LateEase(int campaignLevel) => campaignLevel <= 60 ? 1f : Math.Max(.45f, 1f - (campaignLevel - 60) * .018f);
        /// <summary>Harita zombisi: koşu atlanır, doğrudan son düşman grubu.</summary>
        public static void SetupZombieBattle(BattleSim s) { s.L.fin.hp = (float)Math.Ceiling(s.L.fin.hp * ZombieHpMul * LateEase(s.lv)); s.SkipToFinal(1f); s.noFatigue = !MapFatigue; }
        /// <summary>Patron toplu saldırısı: son düşman patrona dönüşür, kalan canı kadar; katılanların askerleri orduyu büyütür.</summary>
        public static void SetupRallyBattle(BattleSim s, int lvl, int hp1000, int troops, string name)
        {
            int bi = Math.Max(0, Math.Min(BattleData.BossNames.Length - 1, (lvl - 1) / 3));
            var F = s.L.fin;
            if (!F.boss) F.hp *= Balance.BossHp * Balance.BossEase(s.lv);
            F.boss = true; F.bossIndex = bi; F.name = name; F.color = BattleData.BossColors[bi];
            F.sc = 3.6f + s.lv / 100f * .8f; F.typeId = null;
            F.hp = (float)Math.Ceiling(F.hp * RallyHpMul * LateEase(s.lv) * Math.Max(.1f, hp1000 / 1000f));
            s.SkipToFinal(1f + troops / TroopsPerArmy);
            s.noFatigue = !MapFatigue;
        }

        // ---------------- Toplu saldırı (senin başlattığın) ----------------
        public static bool Rallying(SaveData d) => !string.IsNullOrEmpty(d.rallyKey) && BossByKey(d, d.rallyKey) != null;
        public static float RallyLeft(SaveData d) => Math.Max(0, RallySeconds - (Now - d.rallyAt) / 1000f);
        public static bool RallyReady(SaveData d) => Rallying(d) && RallyLeft(d) <= 0;

        public static bool StartRally(SaveData d, string bossKey)
        {
            if (Rallying(d) || BossByKey(d, bossKey) == null || !UseEnergy(d, CostRally)) return false;
            d.rallyKey = bossKey; d.rallyAt = Now;
            var b = BossByKey(d, bossKey);
            Alliance.Say(d, "Sen", $"{b.name} (Sv. {b.lvl}) için toplu saldırı başlattı! X:{b.x} Y:{b.y}", true);
            return true;
        }
        public static void CancelRally(SaveData d) { d.rallyKey = ""; d.rallyAt = 0; }

        /// <summary>Katılanlar: aktif üyeler zamanla katılır (en çok 8). Her biri gücüne göre asker getirir.</summary>
        public static List<(string name, int troops)> RallyJoiners(SaveData d)
        {
            var list = new List<(string, int)>();
            if (!Rallying(d) || !Alliance.Joined(d)) return list;
            float el = (Now - d.rallyAt) / 1000f; int my = Math.Max(1, Alliance.Power(d));
            foreach (var m in Alliance.MembersOf(d))
            {
                if (m.me || list.Count >= RallyMax) continue;
                int h = H(Hs(d.rallyKey), Hs(m.name));
                if (h % 100 >= (int)(m.activity * 85)) continue;           // bu sefer gelmiyor
                float at = 15 + (1 - m.activity) * 220 + h % 40;             // katılma anı (sn)
                if (el < at) continue;
                list.Add((m.name, 3 + (int)(4f * m.power / my)));
            }
            return list;
        }
        /// <summary>Toplu saldırıya gelen ek asker: katılanlar × (1 + Ortak Güç + toprak bonusu).</summary>
        public static int RallyTroops(SaveData d)
        {
            int s = 0; foreach (var j in RallyJoiners(d)) s += j.troops;
            float mul = 1 + .05f * AllianceTech.Lv(d, AllianceTech.Rally) + (HomeInTerritory(d) ? .10f : 0);
            return (int)Math.Round(s * mul);
        }

        /// <summary>Toplu saldırı savaşı bitti: frac = patron canının ne kadarı indirildi (0-1). Ödülü döndürür; killed = patron öldü.</summary>
        public static LevelReward RallyResult(SaveData d, float frac, out bool killed)
        {
            killed = false;
            var b = BossByKey(d, d.rallyKey);
            int joiners = RallyJoiners(d).Count;
            CancelRally(d);
            if (b == null) return new LevelReward();
            int hp = b.hp - (int)Math.Round(Math.Max(0, Math.Min(1, frac)) * 1000);
            SetBossHp(d, b.key, hp);
            float m = 1 + b.lvl * .5f;
            Invasion.Add(d, Invasion.RallyMedals);
            int g = (int)(150 * m * Math.Max(.2f, frac));
            var r = new LevelReward { gold = g, iron = g / 3, food = g / 2 };
            if (hp <= 0)
            {
                killed = true; d.mapBossKills++;
                if (b.gold) Invasion.Add(d, Invasion.GoldBossMedals);
                r.gold += (int)(600 * m); r.iron += (int)(200 * m); r.food += (int)(300 * m); r.gems += 5 + (b.mine ? 5 : 0);
                d.allyCoins += 10 + joiners * 2;
                Alliance.Say(d, "Sistem", $"{b.name} devrildi! {joiners} üye ödül aldı.");
            }
            return r;
        }

        // ---------------- İttifak üyelerinin toplu saldırıları (katıl) ----------------
        /// <summary>Bu pencerede ittifak üyelerinin başlattığı 2 toplu saldırı. Katılınca, süre bitince sonuç ve ödül gelir.</summary>
        public static List<Ent> AllyRallies(SaveData d)
        {
            var list = new List<Ent>();
            if (!Alliance.Joined(d)) return list;
            var mem = Alliance.MembersOf(d); var bots = mem.FindAll(m => !m.me);
            if (bots.Count == 0) return list;
            long w = Window; var (cx, cy) = Center(d); long now = Now;
            for (int i = 0; i < 2; i++)
            {
                int h = H((int)w, d.allyId, i, 31);
                long start = w * WindowMs + (h % 180) * 60 * 1000L, end = start + 20 * 60 * 1000L; // pencere içinde 20 dk açık kalır
                if (now < start || now > end + WindowMs) continue;
                int x = cx + h % 17 - 8, y = cy + (h / 17) % 17 - 8;
                int lvl = Math.Max(1, Math.Min(30, Math.Min(MaxAttack(d) + 1, ZoneLevel(x, y) + 2)));
                var who = bots[h % bots.Count];
                list.Add(new Ent { kind = Kind.AllyBoss, key = $"a{w}_{i}", x = x, y = y, lvl = lvl, name = BossName(lvl), tag = who.name, until = end });
            }
            return list;
        }
        static string JoinedRow(SaveData d, string key) { foreach (var s in d.mapJoined) if (s.StartsWith(key + "|")) return s; return null; }
        public static bool HasJoined(SaveData d, string key) => JoinedRow(d, key) != null;
        public static bool CanJoin(SaveData d, Ent r) => r != null && r.kind == Kind.AllyBoss && Now < r.until && !HasJoined(d, r.key);
        public static bool Join(SaveData d, Ent r)
        {
            if (!CanJoin(d, r) || !UseEnergy(d, CostJoin)) return false;
            bool win = H(Hs(r.key), d.allyId, 5) % 100 < 65 + 5 * AllianceTech.Lv(d, AllianceTech.Rally) + (HomeInTerritory(d) ? 10 : 0);
            d.mapJoined.Add($"{r.key}|{r.until}|{(win ? 1 : 0)}|0|{r.lvl}");
            Invasion.Add(d, Invasion.JoinMedals);
            Alliance.Say(d, "Sen", $"{r.tag} liderliğindeki toplu saldırıya katıldı.", true);
            return true;
        }
        /// <summary>Süresi biten, ödülü alınmamış katılımlar.</summary>
        public static List<(string key, bool win, int lvl)> JoinResults(SaveData d)
        {
            var l = new List<(string, bool, int)>(); long now = Now;
            foreach (var s in d.mapJoined) { var p = s.Split('|'); if (p.Length >= 5 && p[3] == "0" && long.Parse(p[1]) <= now) l.Add((p[0], p[2] == "1", int.Parse(p[4]))); }
            return l;
        }
        public static LevelReward? ClaimJoin(SaveData d, string key)
        {
            for (int i = 0; i < d.mapJoined.Count; i++)
            {
                var p = d.mapJoined[i].Split('|');
                if (p[0] != key || p[3] != "0" || long.Parse(p[1]) > Now) continue;
                p[3] = "1"; d.mapJoined[i] = string.Join("|", p);
                bool win = p[2] == "1"; float m = 1 + int.Parse(p[4]) * .5f;
                int g = (int)((win ? 450 : 120) * m);
                if (win) d.allyCoins += 8;
                return new LevelReward { gold = g, iron = g / 3, food = g / 2, gems = win ? 2 : 0 };
            }
            return null;
        }

        // ---------------- Enerji ----------------
        public static int EnergyMax(SaveData d) => EnergyMaxBase + 5 * AllianceTech.Lv(d, AllianceTech.Stamina);
        public static int Energy(SaveData d)
        {
            long now = Now; int max = EnergyMax(d);
            if (d.energyAt <= 0) { d.energy = max; d.energyAt = now; }
            if (d.energy >= max) { d.energyAt = now; return d.energy; }
            long ticks = (now - d.energyAt) / (EnergyRegenSec * 1000L);
            if (ticks > 0) { d.energy = (int)Math.Min(max, d.energy + ticks); d.energyAt = d.energy >= max ? now : d.energyAt + ticks * EnergyRegenSec * 1000L; }
            return d.energy;
        }
        /// <summary>Bir sonraki enerjiye kalan saniye.</summary>
        public static int NextEnergyIn(SaveData d) { Energy(d); return d.energy >= EnergyMax(d) ? 0 : (int)Math.Max(0, EnergyRegenSec - (Now - d.energyAt) / 1000); }
        public static bool UseEnergy(SaveData d, int n) { if (Energy(d) < n) return false; bool full = d.energy >= EnergyMax(d); d.energy -= n; if (full) d.energyAt = Now; return true; }
        public static void AddEnergy(SaveData d, int n) { Energy(d); d.energy = Math.Min(EnergyMax(d) * 2, d.energy + n); }
        public static int AdsLeft(SaveData d) => d.energyAdDay == Today ? Math.Max(0, AdPerDay - d.energyAds) : AdPerDay;
        public static void AdWatched(SaveData d) { if (d.energyAdDay != Today) { d.energyAdDay = Today; d.energyAds = 0; } d.energyAds++; AddEnergy(d, AdEnergy); }

        // ---------------- Işınlanma ----------------
        /// <summary>Kare boş mu: harita içinde, başka üsse en az 2 kare, patron üstünde değil. self=true: kendi üssünü yok say.</summary>
        public static bool IsFree(SaveData d, int x, int y, bool self)
        {
            if (!InBounds(x, y)) return false;
            if (!self && Cheb(d.mapX, d.mapY, x, y) < 2) return false;
            foreach (var m in MemberBases(d)) if (Cheb(m.x, m.y, x, y) < 2) return false;
            foreach (var r in RivalBases(d)) if (Cheb(r.x, r.y, x, y) < 2) return false;
            foreach (var s in d.mapBosses) { var b = ParseBoss(s); if (b != null && b.x == x && b.y == y) return false; }
            return true;
        }
        static bool Move(SaveData d, int x, int y) { if (!IsFree(d, x, y, false)) return false; d.mapX = x; d.mapY = y; return true; }

        public static bool HasFreeTeleport(SaveData d) => !d.tpFree;
        /// <summary>İttifaka ışınlan: karargâhın çevresinde, toprak içinde boş bir kareye. Ücretsiz ilk ışınlanma ya da ittifak ışınlanması harcar.</summary>
        public static bool TeleportToAlliance(SaveData d)
        {
            if (!Alliance.Joined(d) || (d.tpFree && d.tpAlly <= 0)) return false;
            var (cx, cy) = Center(d);
            for (int r = 2; r <= 12; r++)
                for (int k = 0; k < 8 * r; k++)
                {
                    int x = cx + H(cx, cy, r, k) % (2 * r + 1) - r, y = cy + H(cy, cx, r, k) % (2 * r + 1) - r;
                    if (!InMyTerritory(d, x, y) || !Move(d, x, y)) continue;
                    if (!d.tpFree) d.tpFree = true; else d.tpAlly--;
                    return true;
                }
            return false;
        }
        /// <summary>Hedefe ışınlan: ücretsiz ilk ışınlanma ya da elmas (ödeme çağıranda).</summary>
        public static bool TeleportTo(SaveData d, int x, int y, bool paid)
        {
            if (!paid && d.tpFree) return false;
            if (!Move(d, x, y)) return false;
            if (!paid) d.tpFree = true;
            return true;
        }
        public static bool RandomFreeToday(SaveData d) => d.tpRandDay != Today;
        /// <summary>Rastgele ışınlanma: günde bir ücretsiz, gücüne uygun bir bölgeye.</summary>
        public static bool TeleportRandom(SaveData d)
        {
            if (!RandomFreeToday(d)) return false;
            int max = MaxAttack(d);
            for (int i = 0; i < 300; i++)
            {
                int x = 2 + H((int)(Now / 1000), i, 1) % (Size - 4), y = 2 + H((int)(Now / 1000), i, 2) % (Size - 4);
                int lv = ZoneLevel(x, y); if (lv > max || lv < max - 6) continue;
                if (Move(d, x, y)) { d.tpRandDay = Today; return true; }
            }
            return false;
        }

        // ---------------- Yer imleri ----------------
        public static bool AddMark(SaveData d, string name, int x, int y)
        {
            if (d.mapMarks.Count >= MaxMarks || !InBounds(x, y)) return false;
            name = string.IsNullOrWhiteSpace(name) ? $"X:{x} Y:{y}" : name.Replace("|", " ").Trim();
            d.mapMarks.Add($"{name}|{x}|{y}");
            return true;
        }
        public static List<(string name, int x, int y)> Marks(SaveData d)
        {
            var l = new List<(string, int, int)>();
            foreach (var s in d.mapMarks) { var p = s.Split('|'); if (p.Length == 3) l.Add((p[0], int.Parse(p[1]), int.Parse(p[2]))); }
            return l;
        }
        public static void RemoveMark(SaveData d, int i) { if (i >= 0 && i < d.mapMarks.Count) d.mapMarks.RemoveAt(i); }

        /// <summary>Üs düğmesinde kırmızı nokta: hazır toplu saldırı, sonucu gelen katılım ya da açık ittifak saldırısı.</summary>
        public static bool AnyTodo(SaveData d)
        {
            if (!Open(d)) return false;
            if (RallyReady(d) || JoinResults(d).Count > 0 || Expedition.BackCount(d) > 0 || Invasion.AnyMilestone(d)) return true;
            foreach (var r in AllyRallies(d)) if (CanJoin(d, r) && Now >= r.until - 20 * 60 * 1000L) return true;
            return false;
        }
    }
}
