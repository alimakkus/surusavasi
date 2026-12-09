using System;
using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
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

        // ---------------- İttifak bölgesi (2. aşama) ----------------
        long L(int y, int mo, int dd, int h, int mi = 0) => new DateTimeOffset(new DateTime(y, mo, dd, h, mi, 0, DateTimeKind.Local)).ToUnixTimeMilliseconds();
        long mnow = L(2026, 11, 30, 9); WorldMap.Clock = () => mnow; wnow = mon2;
        var mp = new SaveData { unlocked = 30, allySeed = 777 }; SaveSystem.Migrate(mp);
        WorldMap.Ensure(mp); Check(WorldMap.InBounds(mp.mapX, mp.mapY) && WorldMap.Cheb(mp.mapX, mp.mapY, WorldMap.Mid, WorldMap.Mid) <= 7, $"üs bölge ortasına yerleşti: {mp.mapX},{mp.mapY}");
        Check(WorldMap.MemberBases(mp).Count == 0 && WorldMap.CurrentMonster(mp) == null, "ittifaksız: üye ve canavar yok");
        Check(WorldMap.MaxAttack(mp) == 11 && WorldMap.CampaignLevel(11) == 31, "saldırı sınırı ve savaş seviyesi");
        Check(WorldMap.Energy(mp) == 100 && WorldMap.UseEnergy(mp, WorldMap.CostZombie) && WorldMap.Energy(mp) == 92, "enerji harcanır");
        mnow += 3 * 300 * 1000L; Check(WorldMap.Energy(mp) == 95, "5 dakikada 1 enerji: " + mp.energy);
        WorldMap.AdWatched(mp); Check(WorldMap.AdsLeft(mp) == 2, "reklamla enerji");
        Alliance.Join(mp, 4242); WorldMap.Ensure(mp);
        var mems = WorldMap.MemberBases(mp);
        Check(mems.Count >= 5 && mems.TrueForAll(m => WorldMap.Cheb(m.x, m.y, mp.mapX, mp.mapY) >= 2), "üyeler bölgede: " + mems.Count);
        Check(WorldMap.HomeInTerritory(mp) && WorldMap.ProdMul(mp) >= 1.05f, "üs ittifak toprağında, üretim bonusu: " + WorldMap.ProdMul(mp));
        Check(!WorldMap.IsFree(mp, mp.mapX + 1, mp.mapY, false), "üssün yanına kimse yerleşemez");
        Check(WorldMap.MoveBase(mp, WorldMap.Mid + 25, WorldMap.Mid) != null, "toprak dışına taşınamaz");
        // İttifak canavarı: saatli çıkış, hasar tablosu, paylı ganimet
        mnow = L(2026, 11, 30, 12, 30); Check(WorldMap.CurrentMonster(mp) == null && WorldMap.NextMonster(WorldMap.LocalNow) == new DateTime(2026, 11, 30, 13, 0, 0), "canavar 13:00'te çıkar");
        mnow = L(2026, 11, 30, 13, 1); var mo = WorldMap.CurrentMonster(mp);
        Check(mo != null && WorldMap.Alive(mp, mo) && mo.hp > 900 && !mo.gold, "canavar çıktı: can " + mo?.hp);
        Check(WorldMap.Table(mp, mo).Count == 0, "başta hasar tablosu boş");
        Check(WorldMap.StartHit(mp, mo), "saldırı başladı (enerji)");
        int dm = WorldMap.Hit(mp, mo, .5f, WorldMap.HitCap(mp, mo)); Check(dm > 0 && WorldMap.MyDmg(mp, mo.key) == dm && WorldMap.MyHits(mp, mo.key) == 1, "hasar kaydedildi: " + dm);
        WorldMap.StartHit(mp, mo); WorldMap.Hit(mp, mo, .3f, WorldMap.HitCap(mp, mo)); WorldMap.StartHit(mp, mo); WorldMap.Hit(mp, mo, .3f, WorldMap.HitCap(mp, mo));
        Check(WorldMap.CanHit(mp, mo) != null, "canavara en çok 3 vuruş");
        Check(WorldMap.Ended(mp).Count == 0 && WorldMap.Claim(mp, mo.key, out _, out _, out _) == null, "canavar yaşarken ganimet yok");
        mnow = mo.end + 1000;
        var tb = WorldMap.Table(mp, mo); Check(tb.Count >= 3 && tb.Exists(t => t.me), "hasar tablosu: " + tb.Count + " kişi");
        Check(WorldMap.Ended(mp).Count == 1, "biten canavar ganimet bekliyor");
        var cl = WorldMap.Claim(mp, mo.key, out float sh, out bool kl, out int rk);
        Check(kl && cl.HasValue && sh > 0 && sh < 1 && cl.Value.gold > 0 && cl.Value.gems >= 2 && rk >= 1, $"ganimet hasar payıyla: pay %{sh * 100:0}, sıra {rk}, öldü {kl}");
        Check(WorldMap.Claim(mp, mo.key, out _, out _, out _) == null && WorldMap.Ended(mp).Count == 0, "ganimet bir kez");
        mnow = L(2026, 11, 30, 23, 30); Check(WorldMap.CurrentMonster(mp) != null, "22:00 canavarı gece yarısına kadar");
        // Kendi ittifakı ve Ar-Ge
        var fo = new SaveData { unlocked = 30, allySeed = 99 }; SaveSystem.Migrate(fo); Alliance.Create(fo, "Bayrak Ustalari", "BU", "#ffd23f", 0);
        WorldMap.Ensure(fo); Check(fo.allyCx == WorldMap.Mid && WorldMap.HomeInTerritory(fo), "kendi ittifakında üs karargâh toprağında");
        Check(AllianceTech.Lv(fo, 0) == 0 && AllianceTech.Add(fo, 0, 100000) == 1 && AllianceTech.Capped(fo, 0), "Ar-Ge ittifak seviyesiyle sınırlı");
        Alliance.Donated(fo, Alliance.Res.Gold, AllianceTech.Rally); Check(AllianceTech.Pts(fo, AllianceTech.Rally) == AllianceTech.DonatePts, "bağış seçilen teknolojiye gider");
        var bt = new SaveData { unlocked = 30 }; SaveSystem.Migrate(bt); Alliance.Join(bt, 4242);
        int b0 = AllianceTech.Lv(bt, 0); Check(b0 <= Alliance.Describe(4242).baseLevel, "bot ittifak hazır teknolojiyle başlar");
        Check(AllianceWar.Weight[5] == 4 && AllianceWar.TotalWins == 13, "düello 1-2-2-2-2-4");
        // ---------------- Değerli madenler (bekçili) ----------------
        long enow = L(2026, 12, 2, 10); WorldMap.Clock = () => enow;
        var ex = new SaveData { unlocked = 30, allySeed = 555 }; SaveSystem.Migrate(ex); WorldMap.Ensure(ex);
        var nodes = Expedition.NodesIn(ex, 0, 0, 59, 59); Check(nodes.Count >= 10 && nodes.Count <= Expedition.Count, "maden sayısı: " + nodes.Count);
        Check(nodes.TrueForAll(n => WorldMap.Cheb(n.x, n.y, WorldMap.Mid, WorldMap.Mid) >= 8 && n.lvl >= 1 && n.lvl <= 8), "madenler toprak dışında, Sv 1-8");
        Check(Expedition.MaxMarches(ex) == 2, "sefer sınırı 2");
        Expedition.Node n0 = null; double best = 1e9;
        foreach (var n in nodes) { double dd = Math.Pow(n.x - ex.mapX, 2) + Math.Pow(n.y - ex.mapY, 2); if (dd < best) { best = dd; n0 = n; } }
        Check(Expedition.Send(ex, n0) != null && !Expedition.Cleared(ex, n0), "bekçi yenilmeden sefer yok");
        int g0 = Expedition.GuardLevel(ex, n0); Check(g0 >= 1 && g0 <= WorldMap.MaxAttack(ex), "bekçi seviyesi: " + g0);
        int en0 = WorldMap.Energy(ex);
        Check(Expedition.StartGuard(ex, n0) == null && WorldMap.Energy(ex) == en0 - WorldMap.CostZombie, "bekçiye saldırı enerji harcar");
        var grw = Expedition.ClearGuard(ex, n0); Check(grw.gold > 0 && Expedition.Cleared(ex, n0) && Expedition.StartGuard(ex, n0) != null, "bekçi yenildi");
        Check(Expedition.Send(ex, n0) == null && Expedition.NodeAt(ex, n0.x, n0.y) == null, "sefer gönderildi, maden kullanıldı");
        var mm = Expedition.Marches(ex)[0];
        Check(Expedition.StateOf(mm) == Expedition.State.Outbound && mm.travel >= Expedition.MinTravel, "yolda: " + mm.travel + " sn");
        enow += mm.travel * 1000L + 1000; Check(Expedition.StateOf(mm) == Expedition.State.Gathering, "topluyor");
        var n1 = nodes[0] == n0 ? nodes[1] : nodes[0]; var n2 = nodes[2] == n0 ? nodes[3] : nodes[2];
        Expedition.ClearGuard(ex, n1); Expedition.ClearGuard(ex, n2);
        Check(Expedition.Send(ex, n1) == null && Expedition.Send(ex, n2) != null, "aynı anda en çok 2 sefer");
        enow = Expedition.EndOf(mm) + 1000;
        var col = Expedition.Collect(ex, out int cc); int got = col.gold + col.iron + col.food;
        Check(cc == 1 && got == Expedition.Amount(ex, n0.lvl), $"sefer döndü: {got}");
        var m2 = Expedition.Marches(ex)[0]; enow = m2.start + (m2.travel + m2.gather / 2) * 1000L;
        Check(Expedition.Recall(ex, m2) && Expedition.StateOf(Expedition.Marches(ex)[0]) == Expedition.State.Returning, "geri çağır");
        enow += m2.travel * 1000L + 2000; col = Expedition.Collect(ex, out cc); got = col.gold + col.iron + col.food;
        Check(cc == 1 && got > 0 && got < m2.amount, $"yarım toplama: {got}/{m2.amount}");
        enow += WorldMap.WindowMs; var nodes2 = Expedition.NodesIn(ex, 0, 0, 59, 59);
        Check(ex.nodeUsed.Count == 0 && ex.mapKilled.Count == 0 && nodes2.Exists(a => !nodes.Exists(b => b.x == a.x && b.y == a.y)), "madenler 4 saatte yenilenir");
        // ---------------- Zombi İstilası ----------------
        enow = L(2026, 12, 3, 12); Check(!Invasion.Active && Invasion.NextStart == new DateTime(2026, 12, 4), "istila cuma başlar");
        enow = L(2026, 12, 4, 12); Check(Invasion.Active && Invasion.End == new DateTime(2026, 12, 7), "istila cuma-pazar");
        var gn = Expedition.NodesIn(ex, 0, 0, 59, 59)[0];
        Check(Expedition.GuardName(ex, gn).StartsWith("Altın"), "istilada bekçiler altın");
        Expedition.ClearGuard(ex, gn); Check(Invasion.Medals(ex) == Invasion.ZombieMedals(Expedition.GuardLevel(ex, gn)), "altın bekçi madalya verir");
        Alliance.Join(ex, 4242); WorldMap.Ensure(ex); enow = L(2026, 12, 4, 19, 10);
        var gm = WorldMap.CurrentMonster(ex); Check(gm != null && gm.gold && gm.name.StartsWith("Altın"), "istilada altın canavar");
        Invasion.Add(ex, 500); Check(Invasion.MilestoneReady(ex, 0) && Invasion.MilestoneReady(ex, 1), "kademe sandıkları");
        int tk0 = ex.speedTokens; Check(Invasion.ClaimMilestone(ex, 1) != null && ex.speedTokens == tk0 + 1 && Invasion.ClaimMilestone(ex, 1) == null, "sandık bir kez");
        int md = Invasion.Medals(ex); Check(Invasion.Buy(ex, 1, new Random(1)) != null && Invasion.Medals(ex) == md - 40, "mağazadan alım");
        enow = L(2026, 12, 8, 12); Check(!Invasion.Active && Invasion.ShopOpen && Invasion.Add(ex, 10) == 0, "bitti, mağaza 2 gün açık");
        enow = L(2026, 12, 10, 12); Check(!Invasion.ShopOpen, "mağaza kapandı");
        enow = L(2026, 12, 11, 12); Check(!Invasion.Active, "ara hafta istila yok");
        enow = L(2026, 12, 18, 12); Check(Invasion.Active && Invasion.Medals(ex) == 0, "iki hafta sonra yeni istila, madalyalar sıfır");
        // Bildirimler
        Check(NotificationPlan.TargetOf(51) == "map" && NotificationPlan.TargetOf(52) == "map:event" && NotificationPlan.TargetOf(50) == "map", "harita bildirim hedefleri");
        enow = L(2026, 12, 15, 11); var nd3 = Expedition.NodesIn(ex, 0, 0, 59, 59)[3]; Expedition.ClearGuard(ex, nd3); Expedition.Send(ex, nd3);
        var npl = NotificationPlan.Make(ex, new DateTime(2026, 12, 15, 11, 0, 0));
        Check(npl.Exists(p => p.id == 51 || p.id == 50), "harita bildirimi planlandı");
        var monL = NotificationPlan.Make(ex, new DateTime(2026, 12, 15, 21, 30, 0)).FindAll(p => p.id == 50);
        Check(monL.Count == 0 || monL[0].when.Hour == 13, "gece canavarı sabaha kaymaz");
        WorldMap.Clock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // ---------------- Köy yağması ----------------
        long rnow = L(2026, 12, 6, 10); Raid.Clock = () => rnow; WorldMap.Clock = () => rnow;
        var rd = new SaveData { unlocked = 30, raidSeed = 4321 }; SaveSystem.Migrate(rd);
        rd.buildings[(int)BuildingKind.Barracks] = 4; rd.buildings[(int)BuildingKind.Headquarters] = 3; rd.buildings[(int)BuildingKind.Mine] = 5;
        Check(Raid.Open(rd) && !Raid.Open(new SaveData { unlocked = 5 }), "yağma 10. bölümde açılır");
        Check(Raid.CanAttack(rd) != null, "askersiz saldırı yok");
        rd.troops = Troops.Capacity(rd); Check(Raid.CanAttack(rd) == null, "ordu hazır: " + rd.troops);
        var ops = Raid.Opponents(rd); var ops2 = Raid.Opponents(rd);
        Check(ops.Count == 3 && ops[0].name == ops2[0].name && ops[0].gold == ops2[0].gold, "3 rakip, aynı tohum aynı köy");
        Check(ops.TrueForAll(o => o.LootGold > 0 && o.hard >= .85f && o.hard <= 1.17f && o.power > 0), "rakip gücü ve ganimeti makul");
        Raid.NextOpponents(rd); Check(Raid.Opponents(rd)[0].seed != ops[0].seed, "yeni rakipler");
        ops = Raid.Opponents(rd); var v0 = ops[1];
        var res = Raid.Finish(rd, v0, 1f, 3);
        Check(res.trophies > 0 && rd.raidTrophies == res.trophies && res.loot.gold == v0.LootGold + Raid.WinBonus(rd) && res.loot.iron == v0.LootIron, $"3 yıldız: +{res.trophies} kupa, {res.loot.gold} altın");
        Check(Raid.Opponents(rd)[1].seed != v0.seed && Raid.Opponents(rd)[0].seed == ops[0].seed, "saldırılan köy yenilenir, diğerleri kalır");
        var res2 = Raid.Finish(rd, Raid.Opponents(rd)[0], .3f, 0);
        Check(res2.trophies < 0 && res2.loot.gold > 0 && res2.bonus == 0, $"yenilgi: {res2.trophies} kupa, yine de yıkım kadar ganimet");
        Check(Raid.Arena(0) == 0 && Raid.Arena(450) == 1 && Raid.Arena(5000) == 5, "arenalar");
        // Savunma: ilk yağmadan sonra botlar saldırır
        Check(rd.raidDefAt > rnow, "ilk saldırı planlandı");
        rd.gold = 200000; rd.iron = 1000; rd.food = 90000; int g0r = rd.gold;
        rnow += 3 * 86400000L; int ndef = Raid.Tick(rd); var lg = Raid.Log(rd);
        Check(ndef >= 1 && ndef <= 3 && lg.Count == ndef, "bot saldırıları işlendi: " + ndef);
        Check(rd.iron == 1000, "korunan miktarın altındaki kaynak gitmez");
        bool anyLost = lg.Exists(e => !e.held);
        Check(!anyLost || (rd.gold < g0r && rd.shieldUntil > 0), "yağmalanınca kaynak gider, kalkan gelir");
        Check(Raid.Unseen(rd) == ndef, "görülmemiş kayıtlar"); Raid.MarkSeen(rd); Check(Raid.Unseen(rd) == 0, "görüldü");
        var lost = lg.Find(e => !e.held);
        if (lost != null)
        {
            var rv = Raid.Revenge(rd, lost);
            Check(rv != null && rv.revenge && rv.LootGold > (int)(rv.gold * Raid.LootShare), "intikam: +%50 ganimet");
            Raid.Finish(rd, rv, 1f, 2); Check(Raid.Revenge(rd, Raid.Log(rd).Find(e => e.idx == lost.idx)) == null && rd.shieldUntil == 0, "intikam bir kez, saldırınca kalkan düşer");
        }
        var shd = new SaveData { unlocked = 30, raidCount = 1 }; SaveSystem.Migrate(shd); shd.raidDefAt = rnow - 1000; shd.shieldUntil = rnow + 3600000L;
        Check(Raid.Tick(shd) == 0 && shd.raidDefAt > shd.shieldUntil, "kalkanlıyken saldırı gelmez");
        Raid.Clock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); WorldMap.Clock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // Patron rozetleri ve ganimetleri
        {
            var bd = new SaveData { unlocked = 25 };
            Check(BossRelics.BossOfLevel(10) == 0 && BossRelics.BossOfLevel(100) == 9 && BossRelics.BossOfLevel(15) == -1, "patron bölümü sırası");
            var rg = BossRelics.OnBossWin(bd, 0);
            Check(rg != null && rg.relic == 1 && rg.slot == 0 && rg.rarity == 2, "ilk zafer ganimet verir");
            Check(BossRelics.OnBossWin(bd, 0) == null && BossRelics.Badges(bd) == 1, "tekrar zafer ganimet vermez");
            Check(Gear.Equipped(bd, 0) == rg, "ganimet boş yuvaya kuşanılır");
            var bm = Progress.BuildMods(bd);
            Check((bm.relics & 1) != 0, "kuşanılan ganimet savaşa geçer");
            Gear.Dismantle(bd, rg); bd.equipped[0] = 0; Gear.Dismantle(bd, rg);
            Check(bd.gear.Contains(rg), "ganimet parçalanamaz");
            bd.stars[19] = 3; BossRelics.Sync(bd);
            Check(BossRelics.Has(bd, 1) && BossRelics.CanClaim(bd, 1) && BossRelics.AnyClaim(bd), "eski kayıtta rozet, ganimet alınabilir");
            var r2 = BossRelics.Claim(bd, 1);
            Check(r2 != null && r2.slot == 1 && !BossRelics.CanClaim(bd, 1), "ganimet bir kez alınır");
            for (int i = 0; i < 30; i++) Gear.AddToBag(bd, new GearItem { id = ++bd.gearSeq, slot = i % 3 });
            Check(bd.gear.Contains(rg) && bd.gear.Contains(r2), "çanta dolunca ganimet parçalanmaz");
            var wm = new BattleMods { relics = 1 << 8 };
            var ws = new BattleSim(50, wm, 0, 1); var wo = new BattleObj { kind = ObjKind.Enemy, type = BattleData.Types["wraith"], abT = 3.5f, init = true };
            var ws2 = new BattleSim(50, new BattleMods(), 0, 1);
            Check(!ws.Untouchable(wo) && ws2.Untouchable(wo), "Gölge Pelerini görünmez hayaleti vurdurur");

            // Kâbus
            Check(Nightmare.Open(bd, 0) && !Nightmare.Open(bd, 5), "Kâbus rozetle açılır");
            Check(Nightmare.Level(0) == 10 && Nightmare.Level(9) == 100, "Kâbus seviyesi");
            Check(Nightmare.OnWin(bd, 0) == Nightmare.WinGems && rg.rarity == 3 && Nightmare.OnWin(bd, 0) == 0, "Kâbus zaferi ganimeti Efsanevi yapar, bir kez ödül");
            bd.bossBadges |= 1 << 4; bd.nightmareWins |= 1 << 4; var r4 = BossRelics.Claim(bd, 4);
            Check(r4 != null && r4.rarity == 3, "Kâbus sonrası alınan ganimet Efsanevi");
        }
        // Oyun saati: internet saatine göre düzelir, geriye gitmez
        {
            var dev = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
            GameClock.ResetForTests(); GameClock.DeviceUtc = () => dev;
            Check(Math.Abs((GameClock.UtcNow - dev).TotalSeconds) < 1, "eşitlenmeden cihaz saati");
            GameClock.SetTrusted(dev.AddHours(-5));   // cihaz 5 saat ileri alınmış
            Check(Math.Abs((GameClock.UtcNow - dev.AddHours(-5)).TotalSeconds) < 1 && GameClock.DeviceAhead > 17000, "ileri alınan cihaz saati düzeltilir");
            long seen = GameClock.UnixMs; dev = dev.AddHours(-24);   // saat geri alındı
            Check(GameClock.UnixMs >= seen, "oyun saati geriye gitmez");
            GameClock.ResetForTests(); GameClock.Restore(-3600, 0); dev = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc); GameClock.DeviceUtc = () => dev;
            Check(Math.Abs((GameClock.UtcNow - dev.AddHours(-1)).TotalSeconds) < 1, "kayıttaki düzeltme çevrimdışı da geçerli");
            GameClock.ResetForTests();
        }
        // Bestiyer
        {
            var bs = new SaveData { unlocked = 30 }; Bestiary.Ensure(bs);
            var sim = new BattleSim(5, new BattleMods(), 0, 1);
            sim.killsByType[0] = 35; sim.seenMask = 1 | 4;
            Bestiary.Record(bs, sim);
            Check(Bestiary.Seen(bs, 0) && Bestiary.Seen(bs, 2) && !Bestiary.Seen(bs, 1) && Bestiary.SeenCount(bs) == 2, "görülen türler kaydolur");
            Check(Bestiary.Mastery(bs, 0) == 1 && Bestiary.PendingGems(bs, 0) == Bestiary.FindGems + Bestiary.TierGems[0] && Bestiary.PendingGems(bs, 2) == Bestiary.FindGems, "keşif ve ustalık ödülü");
            Check(Bestiary.ClaimAll(bs) == 2 * Bestiary.FindGems + Bestiary.TierGems[0] && !Bestiary.AnyClaim(bs), "ödüller bir kez alınır");
            sim.killsByType[0] = 120; sim.seenMask = 0; Bestiary.Record(bs, sim);
            Check(Bestiary.Mastery(bs, 0) == 2 && Bestiary.PendingGems(bs) == Bestiary.TierGems[1], "yeni kademe yeni ödül");
            var bm2 = Progress.BuildMods(bs);
            Check(bm2.typeDmg != null && Math.Abs(bm2.typeDmg[0] - (1 + 2 * Bestiary.TierDmg)) < 1e-4 && bm2.typeDmg[1] == 1, "ustalık hasarı hemen geçerli");
            Check(Bestiary.FirstLevel(8) == 26 && Bestiary.FirstLevel(3) == 10, "türün ilk bölümü");
        }

        // Haftalık meydan okuma
        {
            var wk_mon = new DateTime(2026, 12, 7, 0, 0, 1, DateTimeKind.Utc);   // pazartesi
            Check(WeeklyChallenge.Week(wk_mon) == WeeklyChallenge.Week(wk_mon.AddDays(6.9)) && WeeklyChallenge.Week(wk_mon) + 1 == WeeklyChallenge.Week(wk_mon.AddDays(7)), "hafta pazartesi değişir");
            Check(WeeklyChallenge.Current(wk_mon).id != WeeklyChallenge.Current(wk_mon.AddDays(7)).id, "her hafta yeni kural");
            Check(Math.Abs(WeeklyChallenge.Left(wk_mon.AddDays(2)).TotalDays - 5) < .01, "kalan süre");
            var wk_wd = new SaveData { unlocked = 20 };
            var wk_g1 = WeeklyChallenge.Submit(wk_wd, 700, wk_mon);
            Check(wk_g1.Count == 1 && wk_g1[0] == 0 && wk_wd.weeklyBest == 700, "Bronz kademesi");
            var wk_g2 = WeeklyChallenge.Submit(wk_wd, 500, wk_mon.AddDays(1));
            Check(wk_g2.Count == 0 && wk_wd.weeklyBest == 700, "düşük puan rekoru bozmaz, ödül tekrarlanmaz");
            var wk_g3 = WeeklyChallenge.Submit(wk_wd, 2000, wk_mon.AddDays(2));
            Check(wk_g3.Count == 2 && WeeklyChallenge.TierReached(wk_wd) == 3, "tek koşuda iki kademe");
            var wk_g4 = WeeklyChallenge.Submit(wk_wd, 650, wk_mon.AddDays(7));
            Check(wk_g4.Count == 1 && wk_wd.weeklyBest == 650 && wk_wd.weeklyRuns == 1, "yeni haftada sıfırdan");
            Check(WeeklyChallenge.Score(1, 50, true, 3, 120) == 600 + 200 + 500 + 450 + 120 && WeeklyChallenge.Score(.5f, 10, false, 3, 99) == 340, "puan formülü");
        }
        // Dil (çeviri)
        {
            Dil.Load("# yorum\nBölüm {0} tamam\tLevel {0} complete\nSatır\\nİki\tLine\\nTwo\n<size=10>Küçük</size>\t<size=10>Small</size>\n");
            Check(Dil.T("Bölüm {0} tamam") == "Bölüm {0} tamam" && Dil.F("Bölüm {0} tamam", 3) == "Bölüm 3 tamam", "Türkçede metin aynen kalır");
            Dil.Set(Dil.Lang.En);
            Check(Dil.F("Bölüm {0} tamam", 3) == "Level 3 complete" && Dil.T("Satır\nİki") == "Line\nTwo", "İngilizce çeviri ve satır sonu");
            Check(Dil.T("Tabloda yok") == "Tabloda yok", "çevirisi olmayan Türkçe kalır");
            Dil.SizeScale = 1.2f;
            Check(Dil.T("<size=10>Küçük</size>") == "<size=12>Small</size>" && Dil.F("{0}", Dil.T("<size=10>Küçük</size>")) == "<size=12>Small</size>", "büyük yazı etiketleri bir kez büyütür");
            Dil.SizeScale = 1f; Dil.Set(Dil.Lang.Tr); Dil.Load(null);
        }
        // Sen yokken (Away)
        {
            var dev = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
            GameClock.ResetForTests(); GameClock.DeviceUtc = () => dev;
            long tnow = GameClock.UnixMs;
            var ad = new SaveData { unlocked = 10 };
            Check(Away.Build(ad, tnow - 10 * 60000L, tnow) == null, "kısa arada pencere çıkmaz");
            ad.buildKind = (int)BuildingKind.Farm; ad.buildFrom = 2; ad.buildEnd = tnow - 1000; ad.build2Kind = -1;
            var ar = Away.Build(ad, tnow - 3600000L, tnow);
            Check(ar != null && ar.builds.Count == 1 && ar.builds[0].level == 3 && !ar.HasGift, "biten inşaat özette, kısa yoklukta hediye yok");
            var ar2 = Away.Build(ad, tnow - 4L * 24 * 3600000, tnow);
            Check(ar2 != null && ar2.giftGems == Away.GiftGems && ar2.giftGold > 0, "3 gün sonra hoş geldin hediyesi");
            Away.MarkGift(ad, tnow);
            var ar3 = Away.Build(ad, tnow - 4L * 24 * 3600000, tnow + 3600000);
            Check(ar3 != null && !ar3.HasGift, "hediye haftada bir");
            var low = new SaveData { unlocked = 1, buildKind = -1, build2Kind = -1 };
            Check(Away.Build(low, tnow - 5L * 24 * 3600000, tnow) == null, "yeni oyuncuya hediye yok, gösterilecek bir şey yoksa pencere yok");
            Check(Away.Duration(26L * 3600000) == "1 gün 2 saat" && Away.Duration(45 * 60000L) == "45 dakika" && Away.Duration(3 * 3600000L) == "3 saat", "süre metni");
            GameClock.ResetForTests();
        }

        Season.Clock = () => DateTime.UtcNow; Alliance.Clock = () => DateTime.Now;

        Console.WriteLine(fail == 0 ? "Sezon testleri: hepsi geçti" : $"Sezon testleri: {fail} hata");
        return fail == 0 ? 0 : 1;
    }
}
