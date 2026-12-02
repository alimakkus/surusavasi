using System;
using SuruSavasi.Core;
using SuruSavasi.Core.Meta;

// Sezon bileti: hız (kaç günde kaçıncı kademe) ve ödül kontrolleri. Çalıştırma: Tools/season/run_season.ps1
static class P
{
    static int fail;
    static void Check(bool ok, string n) { if (!ok) { fail++; Console.WriteLine("HATA: " + n); } }

    static (int tier, int day30, int bonus) Simulate(string name, int clears, int stars3, int boss, int upg, int train, int gather, int gates, int quests, bool bonus, int tower)
    {
        var d = new SaveData { unlocked = 30 }; SaveSystem.Migrate(d);
        var start = new DateTime(2026, 11, 23, 10, 0, 0, DateTimeKind.Utc);
        int day30 = -1;
        for (int day = 0; day < Season.Days; day++)
        {
            var now = start.AddDays(day); Season.Clock = () => now;
            Season.OnEvent(d, "login");
            for (int i = 0; i < clears; i++) Season.OnEvent(d, "clear");
            Season.OnEvent(d, "stars3", stars3); Season.OnEvent(d, "boss", boss); Season.OnEvent(d, "upgrade", upg);
            Season.OnEvent(d, "train", train); Season.OnEvent(d, "gather", gather); Season.OnEvent(d, "gates", gates);
            Season.OnEvent(d, "tower_floor", tower);
            for (int q = 0; q < quests; q++) Season.OnEvent(d, "quest");
            if (bonus) Season.OnEvent(d, "quest_bonus");
            for (int i = 0; i < 3; i++) Season.ClaimWeekly(d, i);
            if (day30 < 0 && Season.Tier(d) >= Season.Tiers) day30 = day + 1;
        }
        Console.WriteLine($"{name,-10} kademe {Season.Tier(d),2}  ·  30. kademe: {(day30 < 0 ? "yok" : day30 + ". gün")}  ·  bonus sandık {Season.BonusEarned(d)}  ·  SP {d.seasonPts}");
        return (Season.Tier(d), day30, Season.BonusEarned(d));
    }

    static int Main()
    {
        var casual = Simulate("az oynayan", 4, 1, 1, 1, 1, 4, 6, 2, false, 0);
        var mid = Simulate("ortalama", 8, 2, 2, 2, 2, 8, 15, 4, true, 0);
        var hard = Simulate("çok oynayan", 20, 6, 6, 4, 5, 25, 40, 4, true, 12);
        Check(casual.tier >= 12 && casual.tier < 30, "az oynayan 12-29 arası");
        Check(mid.tier >= 25, "ortalama oyuncu 25+");
        Check(hard.day30 > 0 && hard.day30 >= 14, "çok oynayan 30'a ulaşır ama 2 haftadan önce değil");

        // Ödüller: tüm kademeleri al
        var d = new SaveData { unlocked = 40 }; SaveSystem.Migrate(d);
        var now = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc); Season.Clock = () => now;
        Season.Ensure(d); d.seasonPts = Season.Tiers * Season.TierPts; Season.UnlockPremium(d);
        int gems = 0, gold = 0; var rnd = new Random(1);
        Action<string, int> g = (k, n) => { if (k == "gems") gems += n; if (k == "gold") gold += n; };
        int claimed = 0;
        for (int t = 1; t <= 30; t++) { if (Season.ClaimFree(d, t, g, rnd) != null) claimed++; if (Season.ClaimPrem(d, t, g, rnd) != null) claimed++; }
        Check(claimed == 60 && Season.Claimable(d) == 0, "60 ödül alınır: " + claimed);
        Check(Season.ClaimFree(d, 1, g, rnd) == null, "aynı ödül iki kez alınmaz");
        Console.WriteLine($"Tüm yol: {gems} elmas, {gold} altın, {d.speedTokens} hızlandırıcı, {d.gear.Count} ekipman, görünüm {d.ownedSkins.Count}, unvan {string.Join(",", d.seasonTitles)}");
        Check(gems > 300 && gems < 1200, "sezon elması sunucu sınırının (1200) altında: " + gems);
        Check(d.seasonTitles.Contains("season1") && Season.TitleName("season1") == "Kış Uyanışı Gazisi", "unvan");
        d.title = "season1"; Check(Achievements.Title(d) == "Kış Uyanışı Gazisi", "unvan gösterimi");
        Check(d.ownedSkins.Count == 5 && Skins.Owned(d, 3, Skins.Ice), "Buz görünümü 5 kahramana verildi");
        Check(Skins.Current(d, Progress.HeroIndex(d.hero)) == Skins.Ice, "Buz kuşanıldı");
        var hp = Packs.HeroPackSkin(new SaveData { unlocked = 40 }); Check(!Skins.Exclusive(hp.skin), "kahraman paketi sezon görünümü vermez");

        // Kar Fırtınası
        var sat = new DateTime(2026, 11, 28, 13, 0, 0); var thu = new DateTime(2026, 11, 26, 13, 0, 0);
        var ev = new SaveData { unlocked = 20 }; SaveSystem.Migrate(ev);
        Check(SnowEvent.Open(ev, sat) && !SnowEvent.Open(ev, thu), "fırtına yalnızca hafta sonu");
        Check(SnowEvent.Until(thu) == new TimeSpan(1, 11, 0, 0), "cumartesiye kalan: " + SnowEvent.Until(thu));
        Check(SnowEvent.Until(sat) == new TimeSpan(1, 11, 0, 0), "pazar sonuna kalan: " + SnowEvent.Until(sat));
        for (int i = 0; i < 3; i++) SnowEvent.UseTry(ev, sat);
        Check(SnowEvent.TriesLeft(ev, sat) == 0 && SnowEvent.TriesLeft(ev, sat.AddDays(1)) == 3, "günde 3 hak");
        var er = SnowEvent.Reward(ev, 3, new SuruSavasi.Core.Battle.BattleMods());
        Check(er.gems == SnowEvent.WinGems && er.gold > 0, "fırtına ödülü");
        Check(!SnowEvent.Open(new SaveData(), sat), "4. bölümden önce kapalı");

        // Bilet yoksa ücretli yol kilitli
        var e = new SaveData { unlocked = 40 }; SaveSystem.Migrate(e); Season.Ensure(e); e.seasonPts = 500;
        Check(Season.ClaimPrem(e, 1, g, rnd) == null && Season.ClaimFree(e, 1, g, rnd) != null, "biletsiz ücretli yol kilitli");
        Check(Season.ClaimFree(e, 6, g, rnd) == null, "ulaşılmamış kademe alınmaz");

        // Yeni sezon sıfırlar
        now = new DateTime(2027, 1, 20, 10, 0, 0, DateTimeKind.Utc); Season.Ensure(e);
        Check(e.seasonId == 3 && e.seasonPts == 0 && !e.seasonPremium && e.seasonFree == 0, "yeni sezon sıfırlanır");

        // Erken oyuncu SP kazanmaz
        var f = new SaveData(); SaveSystem.Migrate(f); Check(Season.OnEvent(f, "clear") == 0, "4. bölümden önce kapalı");

        // Kademe atlama son haftada
        now = new DateTime(2027, 2, 13, 10, 0, 0, DateTimeKind.Utc); Season.Ensure(e);
        Check(Season.CanSkip(e), "son haftada atlanabilir");
        Season.Skip(e); Check(Season.Tier(e) == 1, "atlama 1 kademe");
        now = new DateTime(2027, 1, 20, 10, 0, 0, DateTimeKind.Utc);
        Check(!Season.CanSkip(e), "erken atlama yok");

        // Haftalık görevler sezon ve hafta içinde sabit
        var a = Season.WeeklyDef(e, 0).key; Check(a == Season.WeeklyDef(e, 0).key, "haftalık görev sabit");

        // ---------------- İttifak ----------------
        var al = new SaveData { unlocked = 12 }; SaveSystem.Migrate(al); al.allySeed = 77;
        var t0 = new DateTime(2026, 11, 23, 10, 0, 0); Alliance.Clock = () => t0;
        Check(Alliance.Open(al) && !Alliance.Joined(al) && Alliance.AnyTodo(al), "ittifak açık, katılım bekliyor");
        var sug = Alliance.Suggestions(al); Check(sug.Count == 3 && sug[0].id != sug[1].id, "3 öneri");
        Alliance.Join(al, sug[0].id); Check(Alliance.Joined(al) && Alliance.MembersOf(al).Count == sug[0].members + 1, "katıldı, üye sayısı");
        int lv0 = Alliance.Level(al);
        for (int i = 0; i < 6; i++) { Check(Alliance.DonationsLeft(al) == 5 - i || i == 5, "bağış hakkı"); if (Alliance.DonationsLeft(al) > 0) Alliance.Donated(al, Alliance.Res.Gold); }
        Check(Alliance.DonationsLeft(al) == 0 && al.allyCoins == 50, "günde 5 bağış: " + al.allyCoins);
        t0 = t0.AddDays(10); Alliance.Tick(al);
        Check(Alliance.Level(al) > lv0, "botlarla ittifak seviye atlar: " + lv0 + "→" + Alliance.Level(al));
        Check(Alliance.DonationsLeft(al) == 5, "ertesi gün bağış yenilenir");
        int hc = 0; foreach (var q in Alliance.OthersRequests(al)) hc += Alliance.HelpOthers(al, q.idx);
        Check(hc == Alliance.HelpsOthersPerDay * Alliance.HelpCoins && Alliance.HelpsLeft(al) == 0, "başkalarına yardım");
        // Patron: hafta başı düşük, hafta sonu yüksek
        var mon = new DateTime(2026, 11, 30, 9, 0, 0); var sun = new DateTime(2026, 12, 6, 22, 0, 0);
        Alliance.Clock = () => mon; Alliance.Tick(al); float pm = Alliance.BotsPct(al);
        Alliance.Clock = () => sun; float ps = Alliance.BotsPct(al);
        Check(pm < 10 && ps > 55 && ps < 99, $"botların patron payı: pzt %{pm:0}, paz %{ps:0}");
        Alliance.Clock = () => mon;
        float hit = Alliance.BossHit(al, 1f); Check(Math.Abs(hit - Alliance.BossRunPct) < .01f, "tam vuruş %5");
        Check(Alliance.BossTriesLeft(al) == 2, "patron hakkı 2");
        Alliance.Clock = () => sun;
        Check(Alliance.MilestoneReady(al, 0) && Alliance.MilestoneReady(al, 1), "hafta sonunda %25 ve %50 sandıkları hazır");
        var mr = Alliance.MilestoneReward(al, 0); Alliance.ClaimMilestone(al, 0);
        Check(!Alliance.MilestoneReady(al, 0) && mr.gems == 10, "sandık bir kez, 10 elmas");
        var nw = new DateTime(2026, 12, 8, 9, 0, 0); Alliance.Clock = () => nw; Alliance.Tick(al);
        Check(al.allyBossMine == 0 && al.allyBossClaim == 0, "yeni hafta patronu sıfırlar");
        // Mağaza
        al.allyCoins = 500; int tok = al.speedTokens;
        Check(Alliance.Buy(al, 0, (k, n) => { }, new Random(1)) != null && al.speedTokens == tok + 1, "mağazadan hızlandırıcı");
        for (int i = 0; i < 5; i++) Alliance.Buy(al, 0, (k, n) => { }, new Random(1));
        Check(Alliance.Bought(al, 0) == 3, "haftalık sınır 3");
        // İnşaat yardımı
        al.buildKind = (int)BuildingKind.Farm; al.buildFrom = 4; al.buildEnd = BaseLogic.Now + 2 * 3600 * 1000L;
        float r0 = BaseLogic.Remaining(al, BuildingKind.Farm);
        Check(Alliance.CanAskHelp(al, BuildingKind.Farm), "yardım istenebilir");
        Alliance.AskHelp(al, BuildingKind.Farm); int g1 = Alliance.ApplyHelps(al);
        float r1 = BaseLogic.Remaining(al, BuildingKind.Farm);
        Check(g1 == 1 && r0 - r1 >= 60, $"ilk yardım hemen geldi: {r0 - r1:0} sn");
        Check(!Alliance.CanAskHelp(al, BuildingKind.Farm), "aynı inşaat için ikinci kez istenmez");
        al.allyReqAt -= 1000L * 60 * 10; int g2 = Alliance.ApplyHelps(al);
        Check(al.allyReqGot == al.allyReqMax && g2 == al.allyReqMax - 1, "kalan yardımlar zamanla geldi");
        Check(Alliance.Feed(al).Count > 0, "akış dolu");

        // ---------------- Bildirim planı ----------------
        var nd = new SaveData { unlocked = 20 }; SaveSystem.Migrate(nd);
        var nnow = new DateTime(2026, 12, 17, 20, 0, 0); // perşembe akşamı, sezon 1'in son haftası
        Alliance.Clock = () => nnow; Season.Clock = () => nnow.ToUniversalTime();
        Alliance.Join(nd, 12345); Season.Ensure(nd); nd.seasonPts = 12 * Season.TierPts;
        nd.buildKind = (int)BuildingKind.Farm; nd.buildFrom = 3; nd.buildEnd = BaseLogic.Now + 40 * 60 * 1000L;
        var plan = NotificationPlan.Make(nd, nnow);
        Console.WriteLine("Bildirim planı (" + plan.Count + "):");
        foreach (var p in plan) Console.WriteLine($"  {p.when:ddd dd.MM HH:mm} [{p.cat}] {p.title}");
        bool quiet = true, perDay = true, gap = true;
        for (int i = 0; i < plan.Count; i++)
        {
            if (plan[i].when.Hour >= 22 || plan[i].when.Hour < 9) quiet = false;
            int same = 0; for (int j = 0; j < plan.Count; j++) if (plan[j].when.Date == plan[i].when.Date) same++;
            if (same > NotificationPlan.PerDay) perDay = false;
            if (i > 0 && (plan[i].when - plan[i - 1].when).TotalMinutes < 120) gap = false;
        }
        Check(plan.Count > 3 && quiet && perDay && gap, "bildirim kuralları: gece sessiz, günde en çok 2, 2 saat ara");
        Check(plan.Exists(p => p.title.StartsWith("Sezonun bitmesine")), "sezon bitiyor bildirimi");
        Check(plan.Exists(p => p.title == "Kar Fırtınası başladı!" && p.when.DayOfWeek == DayOfWeek.Saturday), "fırtına cumartesi bildirimi");
        Check(plan.Exists(p => p.cat == NoteCat.Alliance), "ittifak bildirimi");
        var noEv = NotificationPlan.Make(nd, nnow, c => c != NoteCat.Event);
        Check(!noEv.Exists(p => p.cat == NoteCat.Event), "tür kapatılınca o tür gelmez");
        // ---------------- İttifak 2: kendi ittifakını kur ----------------
        var t2 = new DateTime(2026, 11, 30, 10, 0, 0); Alliance.Clock = () => t2; // pazartesi
        var ow = new SaveData { unlocked = 30 }; SaveSystem.Migrate(ow);
        Check(Alliance.Validate("ab", "X") != null && Alliance.Validate("Kurt Ordusu", "KO") == null && Alliance.Validate("Kötü!", "KO") != null, "ad/etiket kuralı");
        Alliance.Create(ow, "Anadolu Kartalları", "ak", "#ffd23f", 1);
        var om = Alliance.MembersOf(ow);
        Check(Alliance.Joined(ow) && ow.allyOwn && Alliance.Mine(ow).tag == "AK" && om[0].me && om[0].role == 2, "kuruldu, lider sensin");
        Check(ow.allyApps.Count >= 1 && ow.allyRoster.Count == 0, "onaylı kuralda başvurular bekler: " + ow.allyApps.Count);
        var ap = Alliance.Applicants(ow); Check(Alliance.Accept(ow, ap[0].raw) && ow.allyRoster.Count == 1, "başvuru kabul");
        Alliance.SetRule(ow, 0); Check(ow.allyApps.Count == 0, "serbest kurala geçince bekleyenler katılır");
        t2 = t2.AddDays(5); Alliance.Tick(ow);
        Check(ow.allyRoster.Count >= 4 && ow.allyRoster.Count <= Alliance.Members - 1, "günler geçtikçe üye gelir: " + ow.allyRoster.Count);
        string bn = Alliance.MembersOf(ow).Find(m => !m.me).name;
        Check(Alliance.ToggleOfficer(ow, bn) && Alliance.Officers(ow) == 1, "subay yap");
        Alliance.Kick(ow, bn); Check(Alliance.MembersOf(ow).TrueForAll(m => m.name != bn), "üye çıkar");
        Check(Alliance.OthersRequests(ow).TrueForAll(q => q.who != "Sen"), "yardım isteyenler arasında sen yoksun");
        Check(Alliance.HelpsPerBuild(ow) <= Alliance.Mine(ow).members, "yardım sayısı üye sayısını geçmez");
        var lone = new SaveData { unlocked = 30 }; SaveSystem.Migrate(lone); Alliance.Create(lone, "Yalniz Kurt", "YK", "#ff6f91", 1);
        Check(Alliance.OthersRequests(lone).Count == 0 && Alliance.Feed(lone).Count >= 1 && Alliance.BotsPct(lone) < 1, "üyesiz ittifak çökmez");
        Alliance.Leave(ow); Check(!Alliance.Joined(ow) && !ow.allyOwn && ow.allyRoster.Count == 0, "ayrıl / dağıt");
        Alliance.Join(ow, 4242); Check(!ow.allyOwn && Alliance.MembersOf(ow).Count > 10, "başka ittifaka katıl");

        // ---------------- İttifak Düellosu ----------------
        var mon2 = new DateTime(2026, 11, 30, 12, 0, 0); var wnow = mon2; Alliance.Clock = () => wnow;
        var wd = new SaveData { unlocked = 30 }; SaveSystem.Migrate(wd);
        Check(AllianceWar.OnEvent(wd, "upgrade") == 0, "ittifak yokken düello puanı yok");
        Alliance.Join(wd, Alliance.Suggestions(wd)[0].id); wd.allyTechLv[AllianceTech.Duel] = 0; // puanları bonussuz say
        Check(AllianceWar.OnEvent(wd, "upgrade") == 1500 && AllianceWar.OnEvent(wd, "clear") == 0, "pazartesi: inşaat puan verir, savaş vermez");
        Daily.Add(wd, "upgrade", 2); Check(wd.warPts[0] == 4500, "Daily.Add düello puanı verir: " + wd.warPts[0]);
        Check(AllianceWar.ChestReady(wd, 0, 0) && AllianceWar.ChestReady(wd, 0, 1) && !AllianceWar.ChestReady(wd, 0, 2), "1. ve 2. sandık hazır");
        int tk = wd.speedTokens; Check(AllianceWar.ClaimChest(wd, 0, 1) && wd.speedTokens == tk + 1 && !AllianceWar.ClaimChest(wd, 0, 1), "sandık bir kez açılır");
        var s0 = AllianceWar.Score(wd, 0); Check(!s0.done && s0.us > s0.mine && s0.them > 0, $"canlı skor: biz {s0.us} - rakip {s0.them}");
        Check(AllianceWar.PtsFor(5, "upgrade") == 900 && AllianceWar.PtsFor(6, "upgrade") == 0, "cumartesi %60, pazar puan yok");
        for (int dd = 1; dd < 6; dd++) wd.warPts[dd] += 5000;
        wnow = mon2.AddDays(6).AddHours(2);
        var wr = AllianceWar.Week(wd);
        Check(wr.usWins + wr.themWins == 13 && wr.decided, $"hafta sonucu {wr.usWins}-{wr.themWins}");
        Check(AllianceWar.WeekClaimable(wd) == (wr.win ? 1 : 0), "pazar hafta ödülü alınabilir");
        AllianceWar.ClaimWeek(wd); Check(AllianceWar.WeekClaimable(wd) == -1, "hafta ödülü bir kez");
        var wd2 = new SaveData { unlocked = 30 }; SaveSystem.Migrate(wd2); wnow = mon2; Alliance.Join(wd2, 5555); AllianceWar.OnEvent(wd2, "upgrade");
        wnow = mon2.AddDays(9);
        Check(AllianceWar.WeekClaimable(wd2) >= 0 && wd2.warPendRes != 0 && wd2.warPts[0] == 0, "alınmayan hafta ödülü sonraki haftaya taşınır");
        AllianceWar.ClaimWeek(wd2); Check(AllianceWar.WeekClaimable(wd2) == -1, "taşınan ödül alındı");
        var od = new SaveData { unlocked = 30 }; SaveSystem.Migrate(od); wnow = mon2.AddDays(2); Alliance.Create(od, "Yeni Ittifak", "YI", "#8be39d", 0);
        wnow = mon2.AddDays(6).AddHours(1); var orr = AllianceWar.Week(od);
        Check(AllianceWar.Score(od, 0).skip && AllianceWar.Score(od, 1).skip && orr.usWins + orr.themWins == 10 && orr.decided, $"kurulmadan önceki günler sayılmaz: {orr.usWins}-{orr.themWins}");
        Check(Alliance.Validate("Anadolu Kartalları", "AK") == null && Alliance.Validate("Çok Uzun Bir İttifak Adı", "AK") != null, "ad en çok 20 karakter");
        // Kazanma oranı: 40 farklı ittifak, oyuncu hiç oynamazsa / günde 6000 puan toplarsa
        int w0 = 0, w6 = 0;
        for (int k = 0; k < 40; k++)
        {
            foreach (int pts in new[] { 0, 6000 })
            {
                var sd = new SaveData { unlocked = 40 }; SaveSystem.Migrate(sd); wnow = mon2; Alliance.Join(sd, 2000 + k * 1777);
                AllianceWar.WeekCheck(sd); for (int dd = 0; dd < 6; dd++) sd.warPts[dd] = pts;
                wnow = mon2.AddDays(6).AddHours(1);
                if (AllianceWar.Week(sd).win) { if (pts == 0) w0++; else w6++; }
            }
        }
        Console.WriteLine($"Düello kazanma oranı: hiç oynamayan %{w0 * 100 / 40}, günde 6000 puan toplayan %{w6 * 100 / 40}");
        Check(w6 > w0 && w6 >= 24 && w0 <= 24, "aktif oyuncu düelloyu daha çok kazanır");

        // ---------------- Dünya haritası ----------------
        long mnow = new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds(); WorldMap.Clock = () => mnow; wnow = mon2;
        var mp = new SaveData { unlocked = 30, allySeed = 777 }; SaveSystem.Migrate(mp);
        WorldMap.Ensure(mp); Check(mp.mapX > 0 && WorldMap.ZoneLevel(mp.mapX, mp.mapY) <= 4, "üs kolay bölgeye yerleşti: " + WorldMap.ZoneLevel(mp.mapX, mp.mapY));
        Check(WorldMap.ZoneLevel(100, 100) == 30 && WorldMap.ZoneLevel(1, 1) <= 2, "merkez zor, köşe kolay");
        var zs = WorldMap.ZombiesIn(mp, 0, 0, 199, 199); Check(zs.Count > 1000 && zs.Count <= 1400, "zombi sayısı: " + zs.Count);
        var zs2 = WorldMap.ZombiesIn(mp, 0, 0, 199, 199); Check(zs2[5].x == zs[5].x && zs2[5].lvl == zs[5].lvl, "aynı pencerede aynı zombiler");
        Check(WorldMap.MaxAttack(mp) == 11 && WorldMap.CampaignLevel(11) == 31, "saldırı sınırı ve savaş seviyesi");
        Check(WorldMap.Energy(mp) == 100 && WorldMap.UseEnergy(mp, WorldMap.CostZombie) && WorldMap.Energy(mp) == 92, "enerji harcanır");
        mnow += 3 * 300 * 1000L; Check(WorldMap.Energy(mp) == 95, "5 dakikada 1 enerji: " + mp.energy);
        int bc = 0; for (int i = 0; i < 3; i++) { WorldMap.KillZombie(mp, zs[i], out var nb); if (nb != null) bc++; }
        Check(WorldMap.ZombiesIn(mp, 0, 0, 199, 199).Count == zs.Count - 3, "kesilen zombi haritadan kalkar");
        Check(bc >= 1 && WorldMap.Bosses(mp).Count == bc, "patron ortaya çıktı: " + bc);
        mnow += WorldMap.WindowMs; WorldMap.ZombiesIn(mp, 0, 0, 10, 10);
        Check(mp.mapKilled.Count == 0 && WorldMap.Bosses(mp).Count == bc, "4 saatte zombiler yenilenir, patron 8 saat kalır");
        // Toplu saldırı
        Alliance.Join(mp, 4242); var bk = WorldMap.Bosses(mp)[0];
        Check(WorldMap.StartRally(mp, bk.key) && WorldMap.Rallying(mp) && WorldMap.RallyJoiners(mp).Count == 0, "toplu saldırı başladı");
        Check(!WorldMap.StartRally(mp, bk.key), "aynı anda tek toplu saldırı");
        mnow += 301 * 1000L;
        int tr = WorldMap.RallyTroops(mp); Check(WorldMap.RallyReady(mp) && WorldMap.RallyJoiners(mp).Count >= 3 && tr > 0, $"5 dk sonra katılanlar: {WorldMap.RallyJoiners(mp).Count}, +{tr} asker");
        var rr = WorldMap.RallyResult(mp, 1f, out bool killed);
        Check(killed && rr.gems >= 10 && !WorldMap.Rallying(mp) && WorldMap.Bosses(mp).Count == bc - 1, "patron devrildi, bulan ek elmas aldı: " + rr.gems);
        // İttifak üyelerinin toplu saldırısına katıl
        WorldMap.Ent ar = null; for (int s = 0; s < 30 && ar == null; s++) { foreach (var ra in WorldMap.AllyRallies(mp)) if (WorldMap.CanJoin(mp, ra)) ar = ra; if (ar == null) mnow += 10 * 60 * 1000L; }
        Check(ar != null, "ittifak üyesi toplu saldırı başlattı");
        if (ar != null)
        {
            int e0 = WorldMap.Energy(mp);
            Check(WorldMap.Join(mp, ar) && WorldMap.Energy(mp) == e0 - WorldMap.CostJoin && !WorldMap.CanJoin(mp, ar), "katıldın");
            Check(WorldMap.JoinResults(mp).Count == 0, "sonuç süre bitmeden gelmez");
            mnow = ar.until + 1000; Check(WorldMap.JoinResults(mp).Count == 1 && WorldMap.ClaimJoin(mp, ar.key) != null && WorldMap.ClaimJoin(mp, ar.key) == null, "katılım ödülü bir kez");
        }
        // Işınlanma ve toprak
        Check(WorldMap.TeleportToAlliance(mp) && WorldMap.HomeInTerritory(mp) && mp.tpFree, "ilk ışınlanma ücretsiz, ittifak toprağına");
        Check(!WorldMap.TeleportToAlliance(mp), "ikinci ittifak ışınlanması için eşya gerekir");
        mp.tpAlly = 1; Check(WorldMap.TeleportToAlliance(mp) && mp.tpAlly == 0, "ittifak ışınlanması eşyası");
        Check(!WorldMap.TeleportTo(mp, 50, 50, false), "ücretsiz hak bittiyse hedefli ışınlanma ücretli");
        Check(WorldMap.TeleportRandom(mp) && !WorldMap.TeleportRandom(mp), "günde 1 rastgele ışınlanma");
        Check(!WorldMap.IsFree(mp, mp.mapX + 1, mp.mapY, false), "üssün yanına kimse yerleşemez");
        WorldMap.TeleportTo(mp, WorldMap.Center(mp).x + 3, WorldMap.Center(mp).y + 3, true);
        Check(WorldMap.ProdMul(mp) >= 1.05f, "toprakta üretim bonusu: " + WorldMap.ProdMul(mp));
        Check(WorldMap.AddMark(mp, "Patron", 100, 100) && WorldMap.Marks(mp)[0].x == 100, "yer imi");
        WorldMap.AdWatched(mp); Check(WorldMap.AdsLeft(mp) == 2, "reklamla enerji");
        // Kendi ittifakı: bayrak ve Ar-Ge
        var fo = new SaveData { unlocked = 30, allySeed = 99 }; SaveSystem.Migrate(fo); Alliance.Create(fo, "Bayrak Ustalari", "BU", "#ffd23f", 0);
        Check(fo.allyCx == fo.mapX && WorldMap.HomeInTerritory(fo), "karargâh kurduğun yerde");
        Check(WorldMap.CanFlag(fo, fo.allyCx + 40, fo.allyCy) != null, "uzak bayrak reddedilir");
        int fx = fo.allyCx + 10 <= 197 ? fo.allyCx + 10 : fo.allyCx - 10;
        Check(WorldMap.PlaceFlag(fo, fx, fo.allyCy) && WorldMap.InMyTerritory(fo, fx + 4, fo.allyCy), "bayrak toprağı genişletir");
        Check(WorldMap.MaxFlags(fo) == 3, "bayrak sınırı 2 + seviye");
        Check(AllianceTech.Lv(fo, 0) == 0 && AllianceTech.Add(fo, 0, 100000) == 1 && AllianceTech.Capped(fo, 0), "Ar-Ge ittifak seviyesiyle sınırlı");
        Alliance.Donated(fo, Alliance.Res.Gold, AllianceTech.Rally); Check(AllianceTech.Pts(fo, AllianceTech.Rally) == AllianceTech.DonatePts, "bağış seçilen teknolojiye gider");
        var bt = new SaveData { unlocked = 30 }; SaveSystem.Migrate(bt); Alliance.Join(bt, 4242);
        int b0 = AllianceTech.Lv(bt, 0); Check(b0 <= Alliance.Describe(4242).baseLevel, "bot ittifak hazır teknolojiyle başlar");
        Check(AllianceWar.Weight[5] == 4 && AllianceWar.TotalWins == 13, "düello 1-2-2-2-2-4");
        // ---------------- Kaynak seferleri ----------------
        long enow = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds(); WorldMap.Clock = () => enow;
        var ex = new SaveData { unlocked = 30, allySeed = 555 }; SaveSystem.Migrate(ex); WorldMap.Ensure(ex);
        var nodes = Expedition.NodesIn(ex, 0, 0, 199, 199); Check(nodes.Count > 300 && nodes.Count <= 400, "maden sayısı: " + nodes.Count);
        Check(!WorldMap.ZombiesIn(ex, 0, 0, 199, 199).Exists(z => Expedition.NodeTile(z.x, z.y)), "zombi maden karesine konmaz");
        Check(Expedition.MaxMarches(ex) == 2, "sefer sınırı 2");
        Expedition.Node n0 = null; double best = 1e9;
        foreach (var n in nodes) { double dd = Math.Pow(n.x - ex.mapX, 2) + Math.Pow(n.y - ex.mapY, 2); if (dd < best) { best = dd; n0 = n; } }
        Check(Expedition.Send(ex, n0) == null && Expedition.NodeAt(ex, n0.x, n0.y) == null, "sefer gönderildi, maden kullanıldı");
        var mm = Expedition.Marches(ex)[0];
        Check(Expedition.StateOf(mm) == Expedition.State.Outbound && mm.travel >= Expedition.MinTravel, "yolda: " + mm.travel + " sn");
        enow += mm.travel * 1000L + 1000; Check(Expedition.StateOf(mm) == Expedition.State.Gathering, "topluyor");
        Check(Expedition.Send(ex, nodes[0] == n0 ? nodes[1] : nodes[0]) == null && Expedition.Send(ex, nodes[2]) != null, "aynı anda en çok 2 sefer");
        enow = Expedition.EndOf(mm) + 1000;
        var col = Expedition.Collect(ex, out int cc); int got = col.gold + col.iron + col.food;
        Check(cc == 1 && got == Expedition.Amount(ex, n0.lvl), $"sefer döndü: {got}");
        var m2 = Expedition.Marches(ex)[0]; enow = m2.start + (m2.travel + m2.gather / 2) * 1000L;
        Check(Expedition.Recall(ex, m2) && Expedition.StateOf(Expedition.Marches(ex)[0]) == Expedition.State.Returning, "geri çağır");
        enow += m2.travel * 1000L + 2000; col = Expedition.Collect(ex, out cc); got = col.gold + col.iron + col.food;
        Check(cc == 1 && got > 0 && got < m2.amount, $"yarım toplama: {got}/{m2.amount}");
        enow += 86400000L; Check(Expedition.NodesIn(ex, 0, 0, 199, 199).Count != nodes.Count || ex.nodeUsed.Count == 0, "madenler her gün yenilenir");
        // ---------------- Zombi İstilası ----------------
        long L(int y, int mo, int dd, int h) => new DateTimeOffset(new DateTime(y, mo, dd, h, 0, 0, DateTimeKind.Local)).ToUnixTimeMilliseconds();
        enow = L(2026, 12, 3, 12); Check(!Invasion.Active && Invasion.NextStart == new DateTime(2026, 12, 4), "istila cuma başlar");
        enow = L(2026, 12, 4, 12); Check(Invasion.Active && Invasion.End == new DateTime(2026, 12, 7), "istila cuma-pazar");
        var gz = WorldMap.ZombiesIn(ex, 0, 0, 199, 199).FindAll(z => z.gold); Check(gz.Count >= 200, "altın zombiler: " + gz.Count);
        WorldMap.KillZombie(ex, gz[0], out _); Check(Invasion.Medals(ex) == Invasion.ZombieMedals(gz[0].lvl), "altın zombi madalya verir");
        bool gb = false; for (int i = 1; i < gz.Count && !gb; i++) { WorldMap.KillZombie(ex, gz[i], out var nb); if (nb != null && nb.gold) gb = true; }
        Check(gb, "altın patron ortaya çıkar");
        Invasion.Add(ex, 500); Check(Invasion.MilestoneReady(ex, 0) && Invasion.MilestoneReady(ex, 1), "kademe sandıkları");
        int tk0 = ex.speedTokens; Check(Invasion.ClaimMilestone(ex, 1) != null && ex.speedTokens == tk0 + 1 && Invasion.ClaimMilestone(ex, 1) == null, "sandık bir kez");
        int md = Invasion.Medals(ex); Check(Invasion.Buy(ex, 1, new Random(1)) != null && Invasion.Medals(ex) == md - 40, "mağazadan alım");
        enow = L(2026, 12, 8, 12); Check(!Invasion.Active && Invasion.ShopOpen && Invasion.Add(ex, 10) == 0, "bitti, mağaza 2 gün açık");
        enow = L(2026, 12, 10, 12); Check(!Invasion.ShopOpen, "mağaza kapandı");
        enow = L(2026, 12, 11, 12); Check(!Invasion.Active, "ara hafta istila yok");
        enow = L(2026, 12, 18, 12); Check(Invasion.Active && Invasion.Medals(ex) == 0, "iki hafta sonra yeni istila, madalyalar sıfır");
        // Bildirimler
        Check(NotificationPlan.TargetOf(51) == "map" && NotificationPlan.TargetOf(52) == "map:event", "harita bildirim hedefleri");
        enow = L(2026, 12, 15, 11); Alliance.Join(ex, 4242); Expedition.Send(ex, Expedition.NodesIn(ex, 0, 0, 199, 199)[3]);
        var npl = NotificationPlan.Make(ex, new DateTime(2026, 12, 15, 11, 0, 0));
        Check(npl.Exists(p => p.id >= 50 && p.id <= 54), "harita bildirimi planlandı");
        WorldMap.Clock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        Season.Clock = () => DateTime.UtcNow; Alliance.Clock = () => DateTime.Now;

        Console.WriteLine(fail == 0 ? "Sezon testleri: hepsi geçti" : $"Sezon testleri: {fail} hata");
        return fail == 0 ? 0 : 1;
    }
}
