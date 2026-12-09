using System;
using System.Collections.Generic;

namespace SuruSavasi.Core.Meta
{
    /// <summary>İttifak (klan). Şimdilik üyeler çevrimdışı botlardır: katıldığın ittifak, üyeleri ve onların bağış/yardım/patron
    /// katkıları ittifak kimliğinden ve zamandan hesaplanır (lig gibi). Sunucu gelince aynı kurallar gerçek oyuncularla çalışır.
    /// Oyuncu: günde 5 bağış yapar (katkı puanı + ittifak XP), inşaatına yardım ister, başkalarına yardım eder,
    /// haftalık ittifak patronuna vurur ve katkı puanını İttifak Mağazası'nda harcar.</summary>
    public static class Alliance
    {
        public const int OpenAt = 9, Members = 20, MaxLevel = 10;
        public const int DonatePerDay = 5, DonateCoins = 10, DonateXp = 20;
        public const int HelpsOthersPerDay = 8, HelpCoins = 5;
        public const int BossTriesPerDay = 2;
        public const float BossTime = 60f, BossRunPct = 5f; // tek savaşta patronun en çok %5'i
        public static readonly int[] BossMilestones = { 25, 50, 75, 100 };

        static readonly string[] Prefix = { Dil.T("Demir"), Dil.T("Kızıl"), Dil.T("Gece"), Dil.T("Kurt"), Dil.T("Çelik"), Dil.T("Fırtına"), Dil.T("Yıldız"), Dil.T("Kara"), Dil.T("Gök"), Dil.T("Ateş"), Dil.T("Buz"), Dil.T("Aslan") };
        static readonly string[] Suffix = { Dil.T("Muhafızlar"), Dil.T("Kalkan"), Dil.T("Sürüsü"), Dil.T("Lejyonu"), Dil.T("Kardeşliği"), Dil.T("Bekçileri"), Dil.T("Kartalları"), Dil.T("Ordusu"), Dil.T("Akıncıları"), Dil.T("Kalesi") };
        static readonly string[] Colors = { "#ff8a65", "#7fd6ff", "#8be39d", "#ffd23f", "#c98bff", "#ff6f91", "#b0bec5", "#ffb02e" };
        static readonly string[] Bots =
        {
            Dil.T("KurtAvcı"), "Zeynep_K", "Barbaros34", Dil.T("GeceBekçisi"), "Mert.Usta", Dil.T("AyşeSavaşçı"), Dil.T("Kılıç_Arslan"), "Efe1903", Dil.T("Derya"), "Serdar_TR",
            Dil.T("ZombiKıran"), Dil.T("Yağız"), "Elif.88", "Komutan_Ali", Dil.T("Selin"), Dil.T("KaraŞahin"), "Burak07", Dil.T("Defne"), "Tolga_K", Dil.T("ÇelikYumruk"),
            Dil.T("Emre"), Dil.T("Nisan"), Dil.T("Atlas"), "Kaan_35", Dil.T("Ece"), "DemirKale", Dil.T("Ozan"), Dil.T("Melis"), Dil.T("Batu"), Dil.T("SürüLideri"), Dil.T("İpek"), "Arda_06", Dil.T("Ceren"), Dil.T("Yiğit"), Dil.T("Onur")
        };

        /// <summary>Saat kaynağı (testlerde değiştirilir). Yerel saat.</summary>
        public static Func<DateTime> Clock = () => GameClock.Now;
        static DateTime Now => Clock();
        static string Today => Now.ToString("yyyyMMdd");
        static int DayNo(DateTime t) => (int)(t.Date - new DateTime(2026, 1, 1)).TotalDays;

        public static bool Open(SaveData d) => d.unlocked >= OpenAt;
        public static string BotName(int i) => Bots[Math.Abs(i) % Bots.Length];
        public static bool Joined(SaveData d) => d.allyId != 0;

        // ---------------- İttifak tanımı (kimlikten türetilir) ----------------
        public class Info { public int id; public string name, tag, color; public int baseLevel; public float activity; public int members; }
        public class Member { public string name; public int power, role; public float activity; public bool me; } // role: 2 lider, 1 subay, 0 üye

        public static Info Describe(int id)
        {
            var r = new Random(id * 7919 + 17);
            string a = Prefix[r.Next(Prefix.Length)], b = Suffix[r.Next(Suffix.Length)];
            string tag = (a.Substring(0, 1) + b.Substring(0, 2)).ToUpperInvariant().Replace('İ', 'I');
            return new Info { id = id, name = a + " " + b, tag = tag, color = Colors[r.Next(Colors.Length)], baseLevel = 1 + r.Next(3), activity = .55f + (float)r.NextDouble() * .35f, members = Members - 1 - r.Next(3) };
        }

        /// <summary>Katılmak için önerilen 3 ittifak (cihaza ve haftaya göre sabit).</summary>
        public static List<Info> Suggestions(SaveData d)
        {
            var list = new List<Info>();
            int seed = Math.Abs((d.allySeed == 0 ? 1 : d.allySeed) * 31 + League.WeekKey(Now));
            for (int i = 0; i < 3; i++) list.Add(Describe(1000 + (seed + i * 977) % 90000));
            return list;
        }

        /// <summary>Oyuncunun ittifakı: kendi kurduysa kayıttaki bilgiler, değilse kimlikten türetilen bot ittifak.</summary>
        public static Info Mine(SaveData d)
        {
            if (!d.allyOwn) return Describe(d.allyId);
            float act = 0; int n = 0;
            foreach (var s in d.allyRoster) { var p = s.Split('|'); if (p.Length >= 4 && int.TryParse(p[3], out int a)) { act += a / 100f; n++; } }
            return new Info { id = d.allyId, name = d.allyName, tag = d.allyTag, color = d.allyColor, baseLevel = 1, activity = n == 0 ? .6f : act / n, members = d.allyRoster.Count };
        }

        // ---------------- Kendi ittifakını kurma ----------------
        public const int CreateGems = 100, MaxOfficers = 4, MaxApps = 8;
        public static readonly string[] ColorChoices = Colors;
        public static string RuleFree => Dil.T("Serbest katılım");
        public static string RuleApprove => Dil.T("Onaylı katılım");

        /// <summary>Ad 3–20 karakter (harf, rakam, boşluk), etiket 2–4 harf/rakam. Hata metni ya da null döndürür.</summary>
        public static string Validate(string name, string tag)
        {
            name = (name ?? "").Trim(); tag = (tag ?? "").Trim();
            if (name.Length < 3 || name.Length > 20) return Dil.T("Ad 3–20 karakter olmalı");
            foreach (var c in name) if (!char.IsLetterOrDigit(c) && c != ' ') return Dil.T("Adda yalnızca harf, rakam ve boşluk olabilir");
            if (tag.Length < 2 || tag.Length > 4) return Dil.T("Etiket 2–4 karakter olmalı");
            foreach (var c in tag) if (!char.IsLetterOrDigit(c)) return Dil.T("Etikette yalnızca harf ve rakam olabilir");
            foreach (var p in Prefix) if (string.Equals(name, p, StringComparison.OrdinalIgnoreCase)) return Dil.T("Bu ad kullanılıyor");
            return null;
        }

        /// <summary>İttifakı kurar (elmas ödendikten sonra çağrılır). Oyuncu lider olur; ilk başvurular hemen gelir.</summary>
        public static void Create(SaveData d, string name, string tag, string color, int rule)
        {
            if (d.allySeed == 0) d.allySeed = 1 + Math.Abs(name.GetHashCode()) % 99998;
            d.allyOwn = true; d.allyName = name.Trim(); d.allyTag = tag.Trim().ToUpperInvariant(); d.allyColor = color; d.allyRule = rule;
            d.allyRoster = new List<string>(); d.allyApps = new List<string>(); d.allyFlags = new List<string>();
            AllianceTech.Reset(d, true, 1, 0);
            d.allyCx = WorldMap.Mid; d.allyCy = WorldMap.Mid;   // karargâh, kurduğun yerdeki üssün
            d.allyId = 100000 + d.allySeed; d.allyJoinDay = DayNo(Now); d.allyXp = 0; d.allyBotDay = DayNo(Now); d.allyAppDay = DayNo(Now);
            d.allyMsgs = new List<string>();
            Say(d, Dil.T("Sistem"), Dil.F("[{0}] {1} kuruldu. Lider sensin!", d.allyTag, d.allyName));
            NewApplicants(d, 3, DayNo(Now));
        }

        /// <summary>İttifaktan ayrılır; kendi ittifakınsa dağıtır. Katkı puanın kalır.</summary>
        public static void Leave(SaveData d)
        {
            d.allyId = 0; d.allyOwn = false; d.allyRoster = new List<string>(); d.allyApps = new List<string>(); d.allyFlags = new List<string>();
            d.allyMsgs = new List<string>(); d.allyReqKind = -1;
        }

        public static void SetRule(SaveData d, int rule) { d.allyRule = rule; if (rule == 0) { var apps = new List<string>(d.allyApps); foreach (var a in apps) Accept(d, a); } }

        static string RosterName(string s) => s.Split('|')[0];
        static bool Taken(SaveData d, string nm)
        {
            foreach (var s in d.allyRoster) if (RosterName(s) == nm) return true;
            foreach (var s in d.allyApps) if (RosterName(s) == nm) return true;
            return false;
        }

        /// <summary>Gün başına 1–3 bot başvurur. Serbest katılımda hemen üye olurlar.</summary>
        static void NewApplicants(SaveData d, int count, int day)
        {
            var r = new Random(day * 389 + d.allySeed);
            for (int i = 0; i < count; i++)
            {
                if (d.allyRoster.Count >= Members - 1) return;
                string nm = Bots[r.Next(Bots.Length)]; if (Taken(d, nm)) continue;
                int pw = 45 + r.Next(110), act = 25 + r.Next(70);
                string app = $"{nm}|{pw}|{act}";
                if (d.allyRule == 0) Accept(d, app, true);
                else if (d.allyApps.Count < MaxApps) d.allyApps.Add(app);
            }
        }

        public static List<(string name, int power, float activity, string raw)> Applicants(SaveData d)
        {
            var list = new List<(string, int, float, string)>(); int my = Power(d);
            foreach (var a in d.allyApps) { var p = a.Split('|'); if (p.Length < 3) continue; list.Add((p[0], my * int.Parse(p[1]) / 100, int.Parse(p[2]) / 100f, a)); }
            return list;
        }

        public static bool Accept(SaveData d, string app, bool auto = false)
        {
            d.allyApps.Remove(app);
            if (d.allyRoster.Count >= Members - 1) return false;
            var p = app.Split('|'); if (p.Length < 3 || Taken(d, p[0])) return false;
            d.allyRoster.Add($"{p[0]}|0|{p[1]}|{p[2]}");
            Say(d, p[0], auto ? Dil.T("ittifaka katıldı. Merhaba!") : Dil.T("başvurusu kabul edildi. Teşekkürler lider!"), true);
            return true;
        }
        public static void Reject(SaveData d, string app) => d.allyApps.Remove(app);

        static int RosterIndex(SaveData d, string nm) { for (int i = 0; i < d.allyRoster.Count; i++) if (RosterName(d.allyRoster[i]) == nm) return i; return -1; }
        public static void Kick(SaveData d, string nm) { int i = RosterIndex(d, nm); if (i >= 0) { d.allyRoster.RemoveAt(i); Say(d, Dil.T("Sistem"), Dil.F("{0} ittifaktan çıkarıldı.", nm)); } }
        public static int Officers(SaveData d) { int n = 0; foreach (var s in d.allyRoster) if (s.Split('|')[1] == "1") n++; return n; }
        /// <summary>Üye ↔ subay. Subay sınırı 4.</summary>
        public static bool ToggleOfficer(SaveData d, string nm)
        {
            int i = RosterIndex(d, nm); if (i < 0) return false;
            var p = d.allyRoster[i].Split('|');
            if (p[1] == "0" && Officers(d) >= MaxOfficers) return false;
            p[1] = p[1] == "1" ? "0" : "1"; d.allyRoster[i] = string.Join("|", p);
            Say(d, Dil.T("Sistem"), p[1] == "1" ? Dil.F("{0} subay yapıldı.", nm) : Dil.F("{0} artık üye.", nm));
            return true;
        }

        public static List<Member> MembersOf(SaveData d)
        {
            if (d.allyOwn)
            {
                var own = new List<Member>(); int my = Power(d);
                foreach (var s in d.allyRoster)
                {
                    var p = s.Split('|'); if (p.Length < 4) continue;
                    own.Add(new Member { name = p[0], role = p[1] == "1" ? 1 : 0, power = Math.Max(50, my * int.Parse(p[2]) / 100), activity = int.Parse(p[3]) / 100f });
                }
                own.Add(new Member { name = Dil.T("Sen"), power = my, role = 2, activity = 1, me = true });
                own.Sort((x, y) => y.role != x.role ? y.role.CompareTo(x.role) : y.power.CompareTo(x.power));
                return own;
            }
            var info = Mine(d);
            var r = new Random(d.allyId * 131 + 7);
            var pool = new List<string>(Bots); var list = new List<Member>();
            int myPower = Power(d);
            for (int i = 0; i < info.members; i++)
            {
                int pi = r.Next(pool.Count); string nm = pool[pi]; pool.RemoveAt(pi);
                float act = Math.Max(.15f, Math.Min(1, info.activity + (float)(r.NextDouble() - .5) * .7f));
                int pw = (int)(myPower * (.45 + r.NextDouble() * 1.2));
                list.Add(new Member { name = nm, power = Math.Max(50, pw), role = i == 0 ? 2 : i < 3 ? 1 : 0, activity = act });
            }
            list.Add(new Member { name = Dil.T("Sen"), power = myPower, role = 0, activity = 1, me = true });
            list.Sort((x, y) => y.role != x.role ? y.role.CompareTo(x.role) : y.power.CompareTo(x.power));
            return list;
        }

        /// <summary>Oyuncunun gücü: ilerleme + kahraman seviyeleri + binalar (ittifak listesinde sıralama için).</summary>
        public static int Power(SaveData d)
        {
            int p = d.unlocked * 40 + Progress.TotalStars(d) * 10;
            if (d.heroLevels != null) foreach (var l in d.heroLevels) p += l * 25;
            if (d.buildings != null) foreach (var b in d.buildings) p += b * 15;
            return p;
        }

        /// <summary>Rastgele bir bot üye (oyuncunun kendisi hariç); ittifakta bot yoksa null.</summary>
        static Member AnyBot(List<Member> mem, Random r)
        {
            int bots = 0; foreach (var m in mem) if (!m.me) bots++;
            if (bots == 0) return null;
            int k = r.Next(bots); foreach (var m in mem) if (!m.me && k-- == 0) return m;
            return null;
        }

        public static void Join(SaveData d, int id)
        {
            d.allyId = id; d.allyOwn = false; d.allyRoster = new List<string>(); d.allyApps = new List<string>(); d.allyFlags = new List<string>(); AllianceTech.Reset(d, false, Describe(id).baseLevel, id); d.allyJoinDay = DayNo(Now); d.allyXp = 0; d.allyBotDay = DayNo(Now);
            d.allyMsgs = new List<string>();
            Say(d, Dil.T("Sistem"), Dil.T("İttifaka katıldın. Hoş geldin!"));
            var m = AnyBot(MembersOf(d), new Random(id)); if (m != null) Say(d, m.name, Dil.T("Hoş geldin! Günlük bağışları unutma, patronu hafta bitmeden düşürelim."));
        }

        // ---------------- Seviye ----------------
        public static int XpFor(int level) => (int)(1000 * Math.Pow(level, 1.3));   // level → level+1 için gereken
        public static int Level(SaveData d)
        {
            int lv = Mine(d).baseLevel; long xp = d.allyXp;
            while (lv < MaxLevel && xp >= XpFor(lv)) { xp -= XpFor(lv); lv++; }
            return lv;
        }
        public static (int cur, int need) LevelProgress(SaveData d)
        {
            int lv = Mine(d).baseLevel; long xp = d.allyXp;
            while (lv < MaxLevel && xp >= XpFor(lv)) { xp -= XpFor(lv); lv++; }
            return lv >= MaxLevel ? (1, 1) : ((int)xp, XpFor(lv));
        }
        /// <summary>İnşaat başına gelen yardım sayısı.</summary>
        public static int HelpsPerBuild(SaveData d) => Math.Min(4 + Level(d) / 2 + AllianceTech.Lv(d, AllianceTech.Helpers), Mine(d).members);
        /// <summary>Patron sandığı çarpanı.</summary>
        public static float BossBonus(SaveData d) => 1f + .05f * (Level(d) - 1);
        /// <summary>Mağaza indirimi (yüzde).</summary>
        public static int ShopDiscount(SaveData d) => Level(d) >= 8 ? 20 : Level(d) >= 5 ? 10 : 0;

        /// <summary>Botların günlük katkısı: katıldıktan sonra geçen her gün ittifak XP'si artar.</summary>
        public static void Tick(SaveData d)
        {
            if (!Joined(d)) return;
            int today = DayNo(Now);
            if (d.allyBotDay <= 0) d.allyBotDay = today;
            var info = Mine(d);
            while (d.allyBotDay < today)
            {
                d.allyBotDay++;
                d.allyXp += (int)(info.members * 60 * info.activity);
                AllianceTech.BotDay(d, info.members, info.activity);
                if (d.allyOwn) NewApplicants(d, 1 + new Random(d.allyBotDay * 17 + d.allySeed).Next(3), d.allyBotDay);
            }
            BossCheck(d);
            ApplyHelps(d);
        }

        // ---------------- Bağış ----------------
        public enum Res { Gold, Iron, Food }
        public static int DonateCost(SaveData d, Res r) { int b = r == Res.Gold ? 300 : r == Res.Iron ? 150 : 200; return (int)(b * (1 + Math.Min(100, d.unlocked) / 15f)); }
        public static int DonationsLeft(SaveData d) => d.allyDonDay == Today ? Math.Max(0, DonatePerDay - d.allyDonCount) : DonatePerDay;

        /// <summary>Kaynak ödendikten sonra çağrılır: katkı puanı ve ittifak XP'si verir.</summary>
        public static void Donated(SaveData d, Res r, int tech = -1)
        {
            AllianceTech.Add(d, tech >= 0 ? tech : AllianceTech.Recommended(d), AllianceTech.DonatePts);
            if (d.allyDonDay != Today) { d.allyDonDay = Today; d.allyDonCount = 0; }
            d.allyDonCount++; d.allyCoins += DonateCoins; d.allyXp += DonateXp;
            Say(d, Dil.T("Sen"), Dil.F("{0} {1} bağışladı.", DonateCost(d, r), (r == Res.Gold ? Dil.T("altın") : r == Res.Iron ? Dil.T("demir") : Dil.T("yiyecek"))), true);
        }

        // ---------------- Yardım: başkalarına ----------------
        public class Request { public string who, what; public int idx; }
        public static List<Request> OthersRequests(SaveData d)
        {
            var list = new List<Request>();
            if (!Joined(d)) return list;
            var mem = MembersOf(d); var r = new Random(DayNo(Now) * 53 + d.allyId);
            string[] b = { Dil.T("Kışla"), Dil.T("Çiftlik"), Dil.T("Altın Madeni"), Dil.T("Demir Ocağı"), Dil.T("Hastane"), Dil.T("Kale Duvarı"), Dil.T("Silahhane"), Dil.T("Karargâh") };
            for (int i = 0; i < HelpsOthersPerDay; i++)
            {
                var m = AnyBot(mem, r); if (m == null) break;
                list.Add(new Request { who = m.name, what = Dil.F("{0} Sv. {1}", b[r.Next(b.Length)], 3 + r.Next(10)), idx = i });
            }
            return list;
        }
        static int HelpMask(SaveData d) => d.allyHelpDay == Today ? d.allyHelpMask : 0;
        public static bool Helped(SaveData d, int i) => (HelpMask(d) & (1 << i)) != 0;
        public static int HelpsLeft(SaveData d) { int n = 0; for (int i = 0; i < HelpsOthersPerDay; i++) if (!Helped(d, i)) n++; return n; }
        public static int HelpOthers(SaveData d, int i)
        {
            if (Helped(d, i)) return 0;
            if (d.allyHelpDay != Today) { d.allyHelpDay = Today; d.allyHelpMask = 0; }
            d.allyHelpMask |= 1 << i; d.allyCoins += HelpCoins; d.allyXp += 5;
            return HelpCoins;
        }

        // ---------------- Yardım: kendi inşaatına ----------------
        /// <summary>Bu inşaat için yardım istenebilir mi (her inşaatta bir kez).</summary>
        public static bool CanAskHelp(SaveData d, BuildingKind k) =>
            Joined(d) && BaseLogic.Busy(d, k) && !(d.allyReqKind == (int)k && d.allyReqEnd == BuildTag(d, k));
        /// <summary>İnşaatın kimliği (bina + hedef seviye): her yükseltmede bir kez yardım istenir.</summary>
        static long BuildTag(SaveData d, BuildingKind k) { int s = BaseLogic.SlotOf(d, k); return s < 0 ? -1 : BaseLogic.SlotFrom(d, s) + 1; }
        public static bool Asking(SaveData d, BuildingKind k) => d.allyReqKind == (int)k && BaseLogic.Busy(d, k) && d.allyReqGot < d.allyReqMax;

        public static void AskHelp(SaveData d, BuildingKind k)
        {
            if (!CanAskHelp(d, k)) return;
            d.allyReqKind = (int)k; d.allyReqAt = BaseLogic.Now; d.allyReqGot = 0; d.allyReqMax = HelpsPerBuild(d);
            d.allyReqEnd = BuildTag(d, k);
            Say(d, Dil.T("Sen"), Dil.T("inşaatı için yardım istedi."), true);
        }

        /// <summary>Gelen yardımlar: her yardım kalan sürenin %1'ini (en az 60 sn) kısaltır. Yardımlar istekten sonra birkaç dakikaya yayılır.</summary>
        public static int ApplyHelps(SaveData d)
        {
            if (d.allyReqKind < 0 || d.allyReqGot >= d.allyReqMax) return 0;
            var k = (BuildingKind)d.allyReqKind;
            if (!BaseLogic.Busy(d, k)) { d.allyReqGot = d.allyReqMax; return 0; }
            double secs = (BaseLogic.Now - d.allyReqAt) / 1000.0;
            int due = Math.Min(d.allyReqMax, (int)(secs / 25) + 1); // ilk yardım hemen, sonra ~25 sn arayla
            int got = 0;
            while (d.allyReqGot < due && BaseLogic.Busy(d, k))
            {
                float rem = BaseLogic.Remaining(d, k);
                int cut = (int)Math.Max(60, rem * .01f);
                BaseLogic.Shorten(d, k, cut);
                d.allyReqGot++; got++;
            }
            if (got > 0)
            {
                var mem = MembersOf(d); var r = new Random(d.allyReqGot * 31 + (int)(d.allyReqAt % 10000));
                var who = AnyBot(mem, r); if (who != null) Say(d, who.name, got > 1 ? Dil.F("ve {0} kişi inşaatına yardım etti.", got - 1) : Dil.T("inşaatına yardım etti."), true);
            }
            return got;
        }

        // ---------------- Haftalık ittifak patronu ----------------
        public static int BossIndex(SaveData d) => (League.WeekKey(Now) + d.allyId) % Battle.BattleData.BossNames.Length;

        static void BossCheck(SaveData d)
        {
            int wk = League.WeekKey(Now);
            if (d.allyBossWeek == wk) return;
            d.allyBossWeek = wk; d.allyBossMine = 0; d.allyBossClaim = 0; d.allyBossTriesDay = ""; d.allyBossTries = 0;
        }

        /// <summary>Botların patrona verdiği toplam hasar (%) — hafta ilerledikçe artar; aktif ittifak haftayı %70-95 bitirir.</summary>
        public static float BotsPct(SaveData d)
        {
            var info = Mine(d);
            float frac = League.WeekFrac(Now);
            float fin = (60 + 38 * info.activity) * Math.Min(1f, info.members / 15f); // hafta sonunda botların toplamı (az üyeli ittifakta daha az)
            return (float)(fin * Math.Pow(frac, .85));
        }
        public static float MinePct(SaveData d) => d.allyBossMine / 100f;
        public static float TotalPct(SaveData d) => Math.Min(100, BotsPct(d) + MinePct(d));
        public static int BossTriesLeft(SaveData d) => d.allyBossTriesDay == Today ? Math.Max(0, BossTriesPerDay - d.allyBossTries) : BossTriesPerDay;
        public static void BossUseTry(SaveData d)
        {
            BossCheck(d);
            if (d.allyBossTriesDay != Today) { d.allyBossTriesDay = Today; d.allyBossTries = 0; }
            d.allyBossTries++;
        }
        /// <summary>Savaş sonucu: frac = o savaşta patronun canının ne kadarı indirildi (0-1). Patrona eklenen yüzdeyi döndürür.</summary>
        public static float BossHit(SaveData d, float frac)
        {
            BossCheck(d);
            float pct = Math.Max(0, Math.Min(1, frac)) * BossRunPct;
            pct = Math.Min(pct, 100 - TotalPct(d));
            d.allyBossMine += (int)Math.Round(pct * 100);
            d.allyCoins += (int)Math.Round(frac * 20);
            if (pct > 0) Say(d, Dil.T("Sen"), Dil.F("patrona %{0:0.0} hasar verdi.", pct), true);
            return pct;
        }
        public static bool MilestoneReady(SaveData d, int i) => (d.allyBossClaim & (1 << i)) == 0 && TotalPct(d) >= BossMilestones[i];
        public static bool MilestoneClaimed(SaveData d, int i) => (d.allyBossClaim & (1 << i)) != 0;
        /// <summary>Sandık: kaynak + elmas + katkı. Patrona hiç vurmayan oyuncu sandığın yarısını alır.</summary>
        public static LevelReward MilestoneReward(SaveData d, int i)
        {
            float m = BossBonus(d) * (1 + Math.Min(100, d.unlocked) / 20f) * (d.allyBossMine > 0 ? 1 : .5f);
            int[] gems = { 10, 15, 20, 30 };
            int g = (int)(400 * (i + 1) * m);
            return new LevelReward { gold = g, iron = g / 3, food = g / 2, gems = d.allyBossMine > 0 ? gems[i] : gems[i] / 2 };
        }
        public static void ClaimMilestone(SaveData d, int i) { d.allyBossClaim |= 1 << i; d.allyCoins += 15 * (i + 1); }

        /// <summary>Üyelerin bu haftaki patron hasarı sıralaması (botların payı aktivitelerine göre bölünür).</summary>
        public static List<(string name, float pct, bool me)> BossRanking(SaveData d)
        {
            var mem = MembersOf(d); float bots = BotsPct(d); float sum = 0;
            foreach (var m in mem) if (!m.me) sum += m.activity * (.5f + m.power / 1000f);
            var list = new List<(string, float, bool)>();
            foreach (var m in mem) list.Add(m.me ? (Dil.T("Sen"), MinePct(d), true) : (m.name, sum <= 0 ? 0 : bots * m.activity * (.5f + m.power / 1000f) / sum, false));
            list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            return list;
        }

        // ---------------- İttifak Mağazası (katkı puanıyla) ----------------
        public class ShopItem { public string id, name, desc; public int price, weekly; }
        public static readonly ShopItem[] Shop =
        {
            new ShopItem { id = "token", name = Dil.T("Hızlandırıcı"), desc = Dil.T("İnşaatı 1 saat kısaltır"), price = 60, weekly = 3 },
            new ShopItem { id = "shards", name = Dil.T("5 kahraman parçası"), desc = Dil.T("Kilitli kahramana"), price = 80, weekly = 4 },
            new ShopItem { id = "res", name = Dil.T("Kaynak sandığı"), desc = Dil.T("Altın, demir, yiyecek"), price = 30, weekly = 5 },
            new ShopItem { id = "gear", name = Dil.T("Nadir ekipman"), desc = Dil.T("Rastgele yuva"), price = 150, weekly = 1 },
            new ShopItem { id = "energy", name = Dil.T("+50 enerji"), desc = Dil.T("Harita: canavar ve bekçiler için"), price = 50, weekly = 2 },
            // name = "İttifak ışınlanması", desc = "Üssünü ittifak toprağına taşır", price = 100, weekly = 1 },
        };
        public static int PriceOf(SaveData d, ShopItem it) => (int)Math.Ceiling(it.price * (100 - ShopDiscount(d)) / 100f);
        public static int Bought(SaveData d, int i) => d.allyShopWeek == League.WeekKey(Now) && d.allyShopBuys != null && i < d.allyShopBuys.Length ? d.allyShopBuys[i] : 0;
        public static bool CanBuy(SaveData d, int i) => d.allyCoins >= PriceOf(d, Shop[i]) && Bought(d, i) < Shop[i].weekly;

        /// <summary>Satın alır; grant(kaynak, miktar) ile kaynak verir. Ekran metnini döndürür (null: alınamadı).</summary>
        public static string Buy(SaveData d, int i, Action<string, int> grant, Random rnd)
        {
            if (!CanBuy(d, i)) return null;
            int wk = League.WeekKey(Now);
            if (d.allyShopWeek != wk || d.allyShopBuys == null || d.allyShopBuys.Length < Shop.Length) { d.allyShopWeek = wk; d.allyShopBuys = new int[Shop.Length]; }
            d.allyCoins -= PriceOf(d, Shop[i]); d.allyShopBuys[i]++;
            float m = 1 + Math.Min(100, d.unlocked) / 20f;
            switch (Shop[i].id)
            {
                case "token": d.speedTokens++; return Dil.T("+1 hızlandırıcı");
                case "shards": { int h = HeroShards.Give(d, 5); if (h >= 0) return Dil.F("+5 {0} parçası", Progress.Heroes[h].name); int g = (int)(800 * m); grant("gold", g); return Dil.F("+{0} altın", g); }
                case "res": { int g = (int)(500 * m); grant("gold", g); grant("iron", g / 3); grant("food", g / 2); return Dil.F("+{0} altın, +{1} demir, +{2} yiyecek", g, g / 3, g / 2); }
                case "energy": WorldMap.AddEnergy(d, 50); return Dil.T("+50 enerji");
                case "gear": { var it = new GearItem { id = ++d.gearSeq, slot = rnd.Next(3), rarity = 1 }; Gear.AddToBag(d, it); return Dil.F("{0} (Nadir)", Gear.Name(it)); }
            }
            return "";
        }

        // ---------------- Sohbet / etkinlik akışı ----------------
        public static readonly string[] Quick = { Dil.T("Merhaba herkese!"), Dil.T("Yardım lazım!"), Dil.T("Teşekkürler!"), Dil.T("Patrona saldırıyorum!"), Dil.T("Bağışımı yaptım."), Dil.T("Harika iş çıkardınız!") };
        public static void Say(SaveData d, string who, string text, bool action = false)
        {
            if (d.allyMsgs == null) d.allyMsgs = new List<string>();
            d.allyMsgs.Add($"{Now:HH:mm}|{(action ? "*" : "")}{who}|{text}");
            while (d.allyMsgs.Count > 30) d.allyMsgs.RemoveAt(0);
        }

        /// <summary>Akış: oyuncunun kendi mesajları + botların bugünkü (saat ilerledikçe çoğalan) etkinlikleri, eskiden yeniye.</summary>
        public static List<(string time, string who, string text, bool action, bool me)> Feed(SaveData d)
        {
            var list = new List<(string, string, string, bool, bool, int)>();
            var now = Now; var mem = MembersOf(d); var r = new Random(DayNo(now) * 97 + d.allyId);
            string[] acts = { Dil.T("{0} altın bağışladı."), Dil.T("patrona %{1} hasar verdi."), Dil.T("{2} kişinin inşaatına yardım etti."), Dil.T("Kışla'yı Sv. {3} yaptı."), Dil.T("kahramanını yükseltti.") };
            string[] chat = { Dil.T("Günaydın ittifak!"), Dil.T("Patron bu hafta düşer bence"), Dil.T("Bağışları unutmayın"), Dil.T("Kim kulede kaçıncı katta?"), Dil.T("Hayatta kalmada 20. dalgayı geçtim!"), Dil.T("Yardımlar için teşekkürler"), Dil.T("İyi geceler herkese") };
            for (int i = 0; i < 24; i++)
            {
                int minute = r.Next(24 * 60); var m = AnyBot(mem, r); if (m == null) break;
                bool isChat = r.NextDouble() < .35;
                string tx = isChat ? chat[r.Next(chat.Length)] : string.Format(acts[r.Next(acts.Length)], 200 + r.Next(30) * 50, (1 + r.NextDouble() * 4).ToString("0.0"), 2 + r.Next(6), 4 + r.Next(10));
                if (minute <= now.Hour * 60 + now.Minute) list.Add(($"{minute / 60:00}:{minute % 60:00}", m.name, tx, !isChat, false, minute));
            }
            if (d.allyMsgs != null)
                foreach (var s in d.allyMsgs)
                {
                    var p = s.Split('|'); if (p.Length < 3) continue;
                    var hm = p[0].Split(':'); int min = hm.Length == 2 && int.TryParse(hm[0], out int h) && int.TryParse(hm[1], out int mi) ? h * 60 + mi : 0;
                    bool act = p[1].StartsWith("*"); string who = act ? p[1].Substring(1) : p[1];
                    list.Add((p[0], who, p[2], act, who == "Sen" || who == "You", min + 100000)); // l10n:skip · kendi mesajların en sonda (bugün)
                }
            list.Sort((a, b) => a.Item6.CompareTo(b.Item6));
            var outp = new List<(string, string, string, bool, bool)>();
            int start = Math.Max(0, list.Count - 25);
            for (int i = start; i < list.Count; i++) outp.Add((list[i].Item1, list[i].Item2, list[i].Item3, list[i].Item4, list[i].Item5));
            return outp;
        }

        /// <summary>Üs düğmesinde kırmızı nokta: yapılacak bir şey var.</summary>
        public static bool AnyTodo(SaveData d)
        {
            if (!Open(d)) return false;
            if (!Joined(d)) return true;
            Tick(d);
            if (d.allyOwn && d.allyApps.Count > 0) return true;
            if (AllianceWar.AnyChest(d) || AllianceWar.WeekClaimable(d) >= 0) return true;
            if (DonationsLeft(d) > 0 || HelpsLeft(d) > 0 || BossTriesLeft(d) > 0) return true;
            for (int i = 0; i < BossMilestones.Length; i++) if (MilestoneReady(d, i)) return true;
            return false;
        }
    }
}
