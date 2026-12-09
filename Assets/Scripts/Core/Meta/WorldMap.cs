using System;
using System.Collections.Generic;
using SuruSavasi.Core.Battle;

namespace SuruSavasi.Core.Meta
{
    /// <summary>İttifak bölgesi haritası (2. aşama, botlarla). 60×60 karelik bölge; ortada ittifak karargâhı, çevresinde üye üsleri.
    /// Haritada yalnızca kendi ittifakının üyeleri görünür. İki etkinlik var:
    /// 1) İttifak Canavarı: her gün 13:00, 19:00 ve 22:00'de karargâh yakınına çıkar, 2 saat kalır. Üyeler ayrı ayrı saldırır
    ///    (canavar başına en çok 3 kez); canavar ölünce ganimet herkesin verdiği hasar oranında paylaşılır.
    /// 2) Değerli madenler (Expedition): 4 saatte bir yenilenir, her birini küçük bir bekçi sürü korur. Önce bekçiyi yen,
    ///    sonra seferle madeni yağmala.
    /// Her şey ittifak kimliği + zamandan hesaplanır; kayıtta yalnızca oyuncunun kendi izleri tutulur. Sunucu gelince
    /// canavar canı ve hasar tablosu sunucuda tutulur, kurallar aynı kalır.</summary>
    public static class WorldMap
    {
        public const int Size = 60, Mid = 30, MapVer = 2;
        public const int EnergyMaxBase = 100, EnergyRegenSec = 300;
        public const int CostZombie = 8, CostMonster = 15, MonsterHits = 3, MonsterMinutes = 120, BotHitDmg = 420;
        public const int AdEnergy = 30, AdPerDay = 3, GemEnergy = 50, GemEnergyCost = 60;
        public const int HqRadius = 8;
        public static readonly int[] MonsterHours = { 13, 19, 22 };
        public const long WindowMs = 4L * 3600 * 1000;

        /// <summary>Saat kaynağı: UTC milisaniye (testlerde değiştirilir).</summary>
        public static Func<long> Clock = () => GameClock.UnixMs;
        static long Now => Clock();
        public static long Window => Now / WindowMs;
        static string Today => DateTimeOffset.FromUnixTimeMilliseconds(Now).ToLocalTime().ToString("yyyyMMdd");
        public static DateTime LocalNow => DateTimeOffset.FromUnixTimeMilliseconds(Now).LocalDateTime;
        static long ToMs(DateTime local) => new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Local)).ToUnixTimeMilliseconds();

        public static bool Open(SaveData d) => d.unlocked >= Alliance.OpenAt;

        public static int H(int a, int b, int c = 0, int e = 0)
        {
            unchecked
            {
                uint h = 2166136261;
                h = (h ^ (uint)a) * 16777619; h = (h ^ (uint)b) * 16777619; h = (h ^ (uint)c) * 16777619; h = (h ^ (uint)e) * 16777619;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (int)(h & 0x7fffffff);
            }
        }
        public static int Hs(string s) { unchecked { int h = 17; foreach (var c in s) h = h * 31 + c; return h; } }
        public static int Cheb(int ax, int ay, int bx, int by) => Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by));
        public static bool InBounds(int x, int y) => x >= 1 && y >= 1 && x <= Size - 2 && y <= Size - 2;
        /// <summary>Bölgenin tohumu: ittifak kimliği (ittifak yoksa oyuncunun kendi tohumu).</summary>
        public static int Seed(SaveData d) => Alliance.Joined(d) ? d.allyId : (d.allySeed != 0 ? d.allySeed : 4242);

        // ---------------- Zorluk ----------------
        /// <summary>Oyuncunun saldırabileceği en yüksek sürü seviyesi (kampanya ilerlemesine göre).</summary>
        public static int MaxAttack(SaveData d) => Math.Max(1, Math.Min(30, (d.unlocked + 2) / 3 + 1));
        /// <summary>Sürü seviyesinin savaştaki karşılığı (kampanya bölümü).</summary>
        public static int CampaignLevel(int lvl) => Math.Max(1, Math.Min(Balance.MaxLevel, 3 * lvl - 2));
        /// <summary>Maden seviyesi karargâha uzaklıkla artar (1–8): uzak madenler zengin ama yol uzun.</summary>
        public static int RingLevel(int x, int y) => Math.Max(1, Math.Min(8, 1 + (Cheb(x, y, Mid, Mid) - 7) / 3));

        // ---------------- Varlıklar ----------------
        public enum Kind { Me, Member, Zombie, Monster }
        public class Ent { public Kind kind; public int x, y, lvl, hp; public string key, name, tag, color; public long until; public bool mine, gold; }

        /// <summary>Üssü bölgeye yerleştirir: karargâhın 3–7 kare çevresinde boş bir yer. İttifak değişince yeniden yerleşir.</summary>
        public static void Ensure(SaveData d)
        {
            int ally = Alliance.Joined(d) ? d.allyId : 0;
            if (d.mapVer == MapVer && d.mapAlly == ally && InBounds(d.mapX, d.mapY)) return;
            if (d.mapVer != MapVer) { d.marches.Clear(); d.nodeUsed.Clear(); d.mapKilled.Clear(); }
            d.mapVer = MapVer; d.mapAlly = ally; d.mapX = 0; d.mapY = 0;
            var mem = MemberBases(d); int seed = H(Seed(d), 77);
            for (int i = 0; i < 400; i++)
            {
                int r = 3 + H(seed, i, 3) % 5;
                int x = Mid + H(seed, i, 1) % (2 * r + 1) - r, y = Mid + H(seed, i, 2) % (2 * r + 1) - r;
                if (Cheb(x, y, Mid, Mid) < 3 || Near(mem, x, y)) continue;
                d.mapX = x; d.mapY = y; return;
            }
            d.mapX = Mid + 5; d.mapY = Mid + 5;
        }
        static bool Near(List<Ent> l, int x, int y) { foreach (var e in l) if (Cheb(e.x, e.y, x, y) < 2) return true; return false; }
        static bool Clear(List<Ent> l, int x, int y, int r) { foreach (var e in l) if (Cheb(e.x, e.y, x, y) < r) return false; return true; }

        public static (int x, int y) Center(SaveData d) => (Mid, Mid);

        static List<Ent> memCache; static string memKey;
        /// <summary>Üye üsleri: karargâhın 3–11 kare çevresinde, isme göre sabit konumlar.</summary>
        public static List<Ent> MemberBases(SaveData d)
        {
            if (!Alliance.Joined(d)) return new List<Ent>();
            var mems = Alliance.MembersOf(d);
            string ck = $"{d.allyId}_{mems.Count}_{d.allyRoster.Count}_{(mems.Count > 1 ? mems[mems.Count - 1].name : "")}";
            if (memCache != null && memKey == ck) return memCache;
            var list = new List<Ent>(); var info = Alliance.Mine(d);
            foreach (var m in mems)
            {
                if (m.me) continue;
                int h = Hs(m.name) ^ d.allyId, k = 0, x, y;
                do { int r = 3 + H(h, k, 3) % 9; x = Mid + H(h, k, 1) % (2 * r + 1) - r; y = Mid + H(h, k, 2) % (2 * r + 1) - r; k++; }
                while ((Cheb(x, y, Mid, Mid) < 3 || Near(list, x, y) || !InBounds(x, y)) && k < 60);
                list.Add(new Ent { kind = Kind.Member, x = x, y = y, name = m.name, tag = info.tag, color = info.color, lvl = m.role });
            }
            memCache = list; memKey = ck;
            return list;
        }

        // ---------------- Toprak ----------------
        /// <summary>İttifak toprağı: karargâhın 8 kare çevresi.</summary>
        public static bool InMyTerritory(SaveData d, int x, int y) => Alliance.Joined(d) && Cheb(x, y, Mid, Mid) <= HqRadius;
        public static bool HomeInTerritory(SaveData d) => InMyTerritory(d, d.mapX, d.mapY);
        /// <summary>Üretim çarpanı: Bereket teknolojisi + üssün ittifak toprağındaysa %5.</summary>
        public static float ProdMul(SaveData d)
        {
            if (!Alliance.Joined(d)) return 1f;
            return 1f + .02f * AllianceTech.Lv(d, AllianceTech.Harvest) + (HomeInTerritory(d) ? .05f : 0f);
        }

        /// <summary>Kare boş mu: harita içinde, başka üsse en az 2 kare. self=true: kendi üssünü yok say.</summary>
        public static bool IsFree(SaveData d, int x, int y, bool self)
        {
            if (!InBounds(x, y) || Cheb(x, y, Mid, Mid) < 2) return false;
            if (!self && Cheb(d.mapX, d.mapY, x, y) < 2) return false;
            return !Near(MemberBases(d), x, y);
        }
        /// <summary>Üssü taşı (ücretsiz): ittifaktaysan yalnızca ittifak toprağına. Hata metni ya da null.</summary>
        public static string MoveBase(SaveData d, int x, int y)
        {
            if (Alliance.Joined(d) && !InMyTerritory(d, x, y)) return Dil.T("Üssünü yalnızca ittifak toprağına taşıyabilirsin");
            if (!IsFree(d, x, y, false)) return Dil.T("Bu kare dolu ya da bir üsse çok yakın");
            d.mapX = x; d.mapY = y;
            return null;
        }

        // ---------------- Bekçi sürüler ----------------
        static readonly string[] ZNames = { Dil.T("Aylak Sürü"), Dil.T("Çürük Sürü"), Dil.T("Kemirgen Sürü"), Dil.T("Zırhlı Sürü"), Dil.T("Uluyan Sürü"), Dil.T("Kızıl Sürü") };
        public static string ZombieName(int lvl) => ZNames[Math.Min(ZNames.Length - 1, (lvl - 1) / 5)];
        public static LevelReward ZombieReward(int lvl)
        {
            int g = (int)(50 * (1 + lvl * .6f));
            return new LevelReward { gold = g, iron = g / 3, food = g / 2 };
        }
        /// <summary>Bekçi yenildi: kaydeder, küçük ödülü döndürür (asıl ganimet madenin kendisi). İstilada madalya da verir.</summary>
        public static LevelReward KillGuard(SaveData d, string key, int lvl)
        {
            if (!d.mapKilled.Contains(key)) d.mapKilled.Add(key);
            d.mapKills++;
            Invasion.Add(d, Invasion.ZombieMedals(lvl));
            return ZombieReward(lvl);
        }

        // ---------------- Savaş kurulumu (oyun ve denge testi aynı kodu kullanır) ----------------
        // Denge (Tools/battle/run_battle.ps1 ile ölçüldü): sürü kolay av, patron tek başına ~%35-55 can indirir.
        public static float ZombieTime = 60, RallyTime = 60, TroopsPerArmy = 15f, ZombieHpMul = 1f, RallyHpMul = 4f;
        public static bool MapFatigue = true;
        /// <summary>Geç bölümlerde (60+) harita savaşları yumuşar: kampanya oradan sonra çok sertleşiyor.</summary>
        public static float LateEase(int campaignLevel) => campaignLevel <= 60 ? 1f : Math.Max(.45f, 1f - (campaignLevel - 60) * .018f);
        /// <summary>Bekçi sürü: koşu atlanır, doğrudan son düşman grubu.</summary>
        public static void SetupZombieBattle(BattleSim s) { s.L.fin.hp = (float)Math.Ceiling(s.L.fin.hp * ZombieHpMul * LateEase(s.lv)); s.SkipToFinal(1f); s.noFatigue = !MapFatigue; }
        /// <summary>Canavar savaşı: son düşman canavara dönüşür; canı hp1000/1000 oranında (kalan can bir vuruştan azsa küçülür).</summary>
        public static void SetupRallyBattle(BattleSim s, int lvl, int hp1000, int troops, string name)
        {
            int bi = Math.Max(0, Math.Min(BattleData.BossNames.Length - 1, (lvl - 1) / 3));
            var F = s.L.fin;
            if (!F.boss) F.hp *= Balance.BossHp * Balance.BossEase(s.lv);
            F.boss = true; F.bossIndex = bi; F.name = name; F.color = BattleData.BossColors[bi];
            F.sc = 3.6f + s.lv / 100f * .8f; F.typeId = null;
            F.hp = (float)Math.Ceiling(F.hp * RallyHpMul * LateEase(s.lv) * Math.Max(.05f, hp1000 / 1000f));
            s.SkipToFinal(1f + troops / TroopsPerArmy);
            s.noFatigue = !MapFatigue;
        }

        // ---------------- İttifak Canavarı ----------------
        static readonly string[] BNames = { Dil.T("Çürük Dev"), Dil.T("Kemik Kral"), Dil.T("Zehir Ana"), Dil.T("Demir Kasap"), Dil.T("Kızıl Behemot"), Dil.T("Kıyamet Ayısı") };
        public static string BossName(int lvl) => BNames[Math.Min(BNames.Length - 1, (lvl - 1) / 5)];
        public class Monster { public string key, name; public int x, y, lvl, hp; public long start, end; public bool gold; }
        public struct BotHit { public string who; public long t; public int dmg; }

        static string MKey(DateTime day, int hour) => $"m{day:yyyyMMdd}_{hour}";
        /// <summary>Anahtardan canavarı yeniden kurar (kayıt yalnızca anahtarı ve senin hasarını tutar).</summary>
        public static Monster MonsterOf(SaveData d, string key)
        {
            if (key == null || key.Length < 11 || key[0] != 'm') return null;
            if (!DateTime.TryParseExact(key.Substring(1, 8), "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var day)) return null;
            if (!int.TryParse(key.Substring(10), out int hour)) return null;
            return Build(d, day, hour);
        }
        static Monster Build(SaveData d, DateTime day, int hour)
        {
            var st = day.Date.AddHours(hour); string key = MKey(day, hour);
            int h = H(Hs(key), Seed(d)), x = Mid, y = Mid; var mem = MemberBases(d);
            for (int k = 0; k < 40; k++)
            {
                int r = 3 + H(h, k, 1) % 3;
                x = Mid + H(h, k, 2) % (2 * r + 1) - r; y = Mid + H(h, k, 3) % (2 * r + 1) - r;
                if (Cheb(x, y, Mid, Mid) >= 3 && Clear(mem, x, y, 3) && Cheb(x, y, d.mapX, d.mapY) >= 3) break;
            }
            var row = Row(d, key);
            int lvl = row != null && row.Length > 5 ? int.Parse(row[5]) : Math.Max(1, Math.Min(30, MaxAttack(d) + 2));
            bool gold = Invasion.ActiveAt(st);
            var m = new Monster { key = key, x = x, y = y, lvl = lvl, start = ToMs(st), end = ToMs(st.AddMinutes(MonsterMinutes)), gold = gold, name = (gold ? Dil.T("Altın ") : "") + BossName(lvl) };
            m.hp = Plan(d, m, out _);
            return m;
        }

        /// <summary>Şu an haritada olan canavar (ölü olsa bile, 2 saatlik penceresi içindeyse). İttifak yoksa null.</summary>
        public static Monster CurrentMonster(SaveData d)
        {
            if (!Alliance.Joined(d)) return null;
            var now = LocalNow;
            for (int back = 0; back <= 1; back++)
            {
                var day = now.Date.AddDays(-back);
                foreach (int hr in MonsterHours)
                {
                    var st = day.AddHours(hr);
                    if (now >= st && now < st.AddMinutes(MonsterMinutes)) return Build(d, day, hr);
                }
            }
            return null;
        }
        /// <summary>Bir sonraki canavarın çıkış anı (yerel saat).</summary>
        public static DateTime NextMonster(DateTime from)
        {
            for (int k = 0; k <= 1; k++) foreach (int hr in MonsterHours) { var t = from.Date.AddDays(k).AddHours(hr); if (t > from) return t; }
            return from.Date.AddDays(1).AddHours(MonsterHours[0]);
        }

        // Botların vuruş planı (canavar başına bir kez hesaplanır)
        static readonly Dictionary<string, (List<BotHit> hits, int hp)> plans = new Dictionary<string, (List<BotHit>, int)>();
        static int Plan(SaveData d, Monster m, out List<BotHit> hits)
        {
            var mems = Alliance.MembersOf(d);
            string ck = $"{m.key}_{d.allyId}_{mems.Count}";
            if (plans.TryGetValue(ck, out var p)) { hits = p.hits; return p.hp; }
            if (plans.Count > 12) plans.Clear();
            hits = new List<BotHit>(); int my = Math.Max(1, Alliance.Power(d)); long sum = 0;
            foreach (var mb in mems)
            {
                if (mb.me) continue;
                int h = H(Hs(m.key), Hs(mb.name));
                if (h % 100 >= (int)(mb.activity * 90)) continue;               // bu canavara gelmiyor
                int n = 1 + ((h / 100) % 100 < (int)(mb.activity * 60) ? 1 : 0);  // 1-2 vuruş
                float pr = Math.Max(.5f, Math.Min(1.6f, mb.power / (float)my));
                for (int k = 0; k < n; k++)
                {
                    long t = m.start + (4 + H(h, k, 1) % 70 + k * 30) * 60000L;
                    int dmg = (int)(BotHitDmg * (.6f + .8f * (H(h, k, 2) % 100) / 100f) * pr);
                    hits.Add(new BotHit { who = mb.name, t = t, dmg = dmg }); sum += dmg;
                }
            }
            hits.Sort((a, b) => a.t.CompareTo(b.t));
            int hp = (int)(sum * .85f + 900);
            plans[ck] = (hits, hp);
            return hp;
        }

        // Senin izin: "anahtar|hasar|vuruş|alındı|ilkVuruşMs|seviye"
        static string[] Row(SaveData d, string key) { foreach (var s in d.monRows) if (s.StartsWith(key + "|")) return s.Split('|'); return null; }
        static void SetRow(SaveData d, string[] p)
        {
            string s = string.Join("|", p);
            for (int i = 0; i < d.monRows.Count; i++) if (d.monRows[i].StartsWith(p[0] + "|")) { d.monRows[i] = s; return; }
            d.monRows.Add(s);
        }
        public static int MyDmg(SaveData d, string key) { var r = Row(d, key); return r != null ? int.Parse(r[1]) : 0; }
        public static int MyHits(SaveData d, string key) { var r = Row(d, key); return r != null ? int.Parse(r[2]) : 0; }

        /// <summary>Canavarın öldüğü an (ms); pencere içinde ölmüyorsa 0. Senin hasarın ilk vuruşunda sayılır.</summary>
        public static long DeadAt(SaveData d, Monster m)
        {
            Plan(d, m, out var hits); var row = Row(d, m.key);
            int my = row != null ? int.Parse(row[1]) : 0; long myT = row != null ? long.Parse(row[4]) : 0;
            long cum = 0; bool added = my == 0;
            foreach (var h in hits)
            {
                if (!added && myT <= h.t) { cum += my; added = true; if (cum >= m.hp) return myT; }
                cum += h.dmg; if (cum >= m.hp) return h.t;
            }
            if (!added) { cum += my; if (cum >= m.hp) return myT; }
            return 0;
        }
        static long Until(SaveData d, Monster m) { long da = DeadAt(d, m); return Math.Min(Now, da != 0 ? da : m.end); }
        public static bool Alive(SaveData d, Monster m)
        {
            long now = Now; if (m == null || now < m.start || now >= m.end) return false;
            long da = DeadAt(d, m); return da == 0 || da > now;
        }

        /// <summary>Hasar tablosu (şu ana kadar): ad, hasar, sen misin. Çoktan aza.</summary>
        public static List<(string name, int dmg, bool me)> Table(SaveData d, Monster m)
        {
            Plan(d, m, out var hits); long until = Until(d, m);
            var sum = new Dictionary<string, int>();
            foreach (var h in hits) if (h.t <= until) { sum.TryGetValue(h.who, out int v); sum[h.who] = v + h.dmg; }
            var l = new List<(string, int, bool)>();
            foreach (var kv in sum) l.Add((kv.Key, kv.Value, false));
            int my = MyDmg(d, m.key); if (my > 0) l.Add((Dil.T("Sen"), my, true));
            l.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            return l;
        }
        /// <summary>Şu ana kadar verilen toplam hasar (en çok can kadar).</summary>
        public static int Dealt(SaveData d, Monster m) { long s = 0; foreach (var t in Table(d, m)) s += t.dmg; return (int)Math.Min(m.hp, s); }
        public static float HpFrac(SaveData d, Monster m) => Math.Max(0, 1 - Dealt(d, m) / (float)m.hp);

        /// <summary>Saldırabilir misin? Hata metni ya da null.</summary>
        public static string CanHit(SaveData d, Monster m)
        {
            if (!Alive(d, m)) return Dil.T("Canavar artık yok");
            if (MyHits(d, m.key) >= MonsterHits) return Dil.F("Bir canavara en çok {0} kez saldırabilirsin", MonsterHits);
            if (Energy(d) < CostMonster) return Dil.T("Yeterli enerji yok");
            return null;
        }
        /// <summary>Bu vuruşta canavarın canından düşebilecek en çok hasar (bir vuruş = 1000, kalan azsa o kadar).</summary>
        public static int HitCap(SaveData d, Monster m) => Math.Max(50, Math.Min(1000, m.hp - Dealt(d, m)));
        public static bool StartHit(SaveData d, Monster m) => CanHit(d, m) == null && UseEnergy(d, CostMonster);
        /// <summary>Savaş bitti: frac = canavarın bu savaştaki canının ne kadarı indirildi. Verilen hasarı döndürür.</summary>
        public static int Hit(SaveData d, Monster m, float frac, int cap)
        {
            int dmg = (int)Math.Round(Math.Max(0, Math.Min(1, frac)) * cap * (1 + .05f * AllianceTech.Lv(d, AllianceTech.Rally)));
            var r = Row(d, m.key) ?? new[] { m.key, "0", "0", "0", "0", m.lvl.ToString() };
            r[1] = (int.Parse(r[1]) + dmg).ToString(); r[2] = (int.Parse(r[2]) + 1).ToString();
            if (r[4] == "0") r[4] = Now.ToString();
            SetRow(d, r);
            Invasion.Add(d, Invasion.RallyMedals);
            if (dmg > 0 && MyHits(d, m.key) == 1) Alliance.Say(d, Dil.T("Sen"), Dil.F("{0} canavarına {1} hasar verdi!", m.name, dmg), true);
            return dmg;
        }

        /// <summary>Biten ve ganimeti alınmamış canavarlar (hasar verdiysen).</summary>
        public static List<string> Ended(SaveData d)
        {
            var l = new List<string>(); long now = Now;
            d.monRows.RemoveAll(s => { var p = s.Split('|'); var m = MonsterOf(d, p[0]); return m == null || now > m.end + 3 * 86400000L; });
            foreach (var s in d.monRows)
            {
                var p = s.Split('|'); if (p.Length < 6 || p[3] == "1" || p[1] == "0") continue;
                var m = MonsterOf(d, p[0]); if (m == null) continue;
                long da = DeadAt(d, m);
                if (now >= m.end || (da != 0 && da <= now)) l.Add(p[0]);
            }
            return l;
        }
        /// <summary>Ganimet: hasarın kadar altın/demir/yiyecek; elmas ve katkı puanı hasar payınla. Ölmediyse teselli (%35).</summary>
        public static LevelReward? Claim(SaveData d, string key, out float share, out bool killed, out int rank)
        {
            share = 0; killed = false; rank = 0;
            var m = MonsterOf(d, key); var row = Row(d, key);
            if (m == null || row == null || row[3] == "1") return null;
            long da = DeadAt(d, m); killed = da != 0;
            if (Now < m.end && !(killed && da <= Now)) return null;
            var t = Table(d, m); long total = 0; int my = int.Parse(row[1]);
            for (int i = 0; i < t.Count; i++) { total += t[i].dmg; if (t[i].me) rank = i + 1; }
            share = total > 0 ? my / (float)total : 0;
            float mul = 1 + m.lvl * .5f;
            int g = (int)(.6f * mul * my * (killed ? 1f : .35f));
            var r = new LevelReward { gold = g, iron = g / 3, food = g / 2 };
            if (killed)
            {
                r.gems = 2 + (int)Math.Round(25 * share) + (rank == 1 ? 10 : 0);
                d.allyCoins += 10 + (int)(40 * share); d.mapBossKills++;
                if (m.gold) Invasion.Add(d, Invasion.GoldBossMedals);
            }
            else d.allyCoins += 3;
            row[3] = "1"; SetRow(d, row);
            return r;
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

        /// <summary>Üs düğmesinde kırmızı nokta: saldırmadığın canlı canavar, alınmamış ganimet, dönen sefer ya da istila sandığı.</summary>
        public static bool AnyTodo(SaveData d)
        {
            if (!Open(d)) return false;
            if (Ended(d).Count > 0 || Expedition.BackCount(d) > 0 || Invasion.AnyMilestone(d)) return true;
            if (Expedition.Active(d) == 0 && Energy(d) >= EnergyMax(d)) return true;   // enerji dolu, sefer yok: boşa gidiyor
            var m = CurrentMonster(d);
            return m != null && Alive(d, m) && MyHits(d, m.key) == 0;
        }
    }
}
