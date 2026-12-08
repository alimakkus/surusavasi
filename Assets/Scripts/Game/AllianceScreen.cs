using System;
using SuruSavasi.Core;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>İttifak ekranı. Katılmadıysan 3 öneri; katıldıysan ittifak kartı (seviye, avantajlar, katkı puanı) ve
    /// sekmeler: Akış (sohbet + hazır mesajlar), Bağış (bağış + başkalarına yardım), Patron (haftalık ortak patron),
    /// Üyeler, Mağaza (katkı puanıyla).</summary>
    public static class AllianceScreen
    {
        static SaveData D => GameServices.Save.Data;
        static Wallet Wl => GameServices.Wallet;
        static int tab; static Vector2 scroll;
        // Sekme kimlikleri sabit (bildirimler "alliance:2" = Patron); Düello (5) görsel olarak 3. sırada.
        static readonly string[] Tabs = { "Akış", "Bağış", "Patron", "Üyeler", "Mağaza", "Düello", "Ar-Ge" };
        static readonly int[] Order = { 0, 1, 5, 6, 2, 3, 4 };
        static readonly System.Random rnd = new System.Random();

        static GUIStyle sm, lb;
        static GUIStyle Sm => sm ??= new GUIStyle(UiSkin.Small) { richText = true, wordWrap = true, fontSize = 13 };
        static GUIStyle Lb => lb ??= new GUIStyle(UiSkin.Label) { richText = true, wordWrap = true };

        public static void Open(GameFlow flow, int t = -1) { if (t >= 0) tab = t; scroll = Vector2.zero; confirmLeave = false; flow.Show(GameScreen.Alliance); }
        public static void OpenCreate(GameFlow flow, string name = "", string tag = "") { creating = true; cName = name; cTag = tag; cErr = null; flow.Show(GameScreen.Alliance); }

        static void Grant(string kind, int n)
        {
            if (n <= 0 || Wl == null) return;
            var c = kind == "gold" ? Currency.Gold : kind == "iron" ? Currency.Iron : kind == "food" ? Currency.Food : Currency.Diamonds;
            Wl.Add(c, n, "alliance");
        }

        static void Dot(Rect r)
        {
            float pu = 1 + .15f * Mathf.Sin(Time.time * 6);
            GUI.DrawTexture(new Rect(r.xMax - 10 - 6 * pu, r.y - 4 - 6 * pu, 14 * pu, 14 * pu), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(.88f, .27f, .23f), 0, 7 * pu);
        }

        static void Emblem(Rect r, Alliance.Info info)
        {
            var c = ModeUi.C(info.color);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c * new Color(.45f, .45f, .45f, 1), 0, 14);
            var inn = new Rect(r.x + 5, r.y + 5, r.width - 10, r.height - 10);
            GUI.DrawTexture(inn, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 11);
            GUI.Label(inn, $"<b>{info.tag}</b>", new GUIStyle(ModeUi.Center) { fontSize = (int)(r.width * .3f), normal = { textColor = new Color(.08f, .1f, .16f) } });
        }

        public static void Draw(GameFlow flow, float x0, float w)
        {
            var d = D; Alliance.Tick(d);
            if (GUI.Button(new Rect(x0, 48, 90, 40), "‹ Geri", UiSkin.Button)) { flow.Show(GameScreen.Base); return; }
            GUI.Label(new Rect(x0 + 100, 48, w - 100, 40), "<b>İttifak</b>", UiSkin.Label);
            if (!Alliance.Joined(d)) { if (creating) CreateForm(flow, x0, w, d); else Choose(flow, x0, w, d); return; }

            var info = Alliance.Mine(d);
            int lv = Alliance.Level(d); var (cur, need) = Alliance.LevelProgress(d);
            var top = new Rect(x0, 96, w, 112);
            GUI.Box(top, "", UiSkin.CardGold);
            Emblem(new Rect(top.x + 12, top.y + 14, 84, 84), info);
            float tx = top.x + 108, tw = top.width - 120;
            GUI.Label(new Rect(tx, top.y + 6, tw, 28), $"<b><color={info.color}>[{info.tag}] {info.name}</color></b>", new GUIStyle(UiSkin.Big) { richText = true, fontSize = 19 });
            GUI.Label(new Rect(tx, top.y + 34, tw, 20), $"Seviye <b>{lv}</b> · {info.members + 1}/{Alliance.Members} üye · katkı puanın: <color=#ffd23f><b>{d.allyCoins}</b></color>", Sm);
            var bar = new Rect(tx, top.y + 58, tw, 12);
            GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .55f), 0, 6);
            GUI.DrawTexture(new Rect(bar.x, bar.y, Mathf.Max(8, bar.width * cur / (float)need), bar.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C(info.color), 0, 6);
            GUI.Label(new Rect(tx, top.y + 74, tw, 34), $"<size=11>Yardım: {Alliance.HelpsPerBuild(d)}/inşaat · patron sandığı +%{(Alliance.BossBonus(d) - 1) * 100:0}" + (Alliance.ShopDiscount(d) > 0 ? $" · mağaza %{Alliance.ShopDiscount(d)} indirim" : "") + "</size>", Sm);

            // Sekmeler
            float tbw = (w - 6 * 4) / 7, ty = 216;
            for (int oi = 0; oi < Order.Length; oi++)
            {
                int i = Order[oi];
                var r = new Rect(x0 + oi * (tbw + 4), ty, tbw, 38);
                if (GUI.Button(r, Tabs[i], new GUIStyle(i == tab ? UiSkin.ButtonGold : UiSkin.Button) { fontSize = 12 })) { tab = i; scroll = Vector2.zero; confirmLeave = false; SoundFx.Play("click"); }
                bool todo = i == 1 ? Alliance.DonationsLeft(d) > 0 || Alliance.HelpsLeft(d) > 0 : i == 2 ? Alliance.BossTriesLeft(d) > 0 && Alliance.TotalPct(d) < 100 || MilestoneAny(d) : i == 5 ? AllianceWar.AnyChest(d) || AllianceWar.WeekClaimable(d) >= 0 : i == 3 ? d.allyOwn && d.allyApps.Count > 0 : false;
                if (todo) Dot(r);
            }
            var area = new Rect(x0, ty + 46, w, 800 - ty - 54);
            switch (tab)
            {
                case 0: Feed(area, d); break;
                case 1: Donate(flow, area, d); break;
                case 2: Boss(flow, area, d); break;
                case 3: MembersTab(flow, area, d); break;
                case 4: ShopTab(flow, area, d); break;
                case 5: WarTab(flow, area, d); break;
                case 6: TechTab(flow, area, d); break;
            }
        }

        static bool MilestoneAny(SaveData d) { for (int i = 0; i < Alliance.BossMilestones.Length; i++) if (Alliance.MilestoneReady(d, i)) return true; return false; }

        // ---------------- Katıl ----------------
        static void Choose(GameFlow flow, float x0, float w, SaveData d)
        {
            if (d.allySeed == 0) { d.allySeed = UnityEngine.Random.Range(1, 99999); GameServices.Save.Save(); }
            GUI.Label(new Rect(x0, 100, w, 60), "İttifaka katıl: üyeler inşaatına yardım eder, birlikte haftalık patronu devirir, bağışlarla ittifakı büyütürsünüz.", Lb);
            float y = 170;
            foreach (var info in Alliance.Suggestions(d))
            {
                var r = new Rect(x0, y, w, 150);
                GUI.Box(r, "", UiSkin.Card);
                Emblem(new Rect(r.x + 14, r.y + 16, 76, 76), info);
                GUI.Label(new Rect(r.x + 104, r.y + 10, r.width - 116, 28), $"<b><color={info.color}>[{info.tag}] {info.name}</color></b>", new GUIStyle(UiSkin.Big) { richText = true, fontSize = 18 });
                string act = info.activity > .78f ? "<color=#8be39d>Çok aktif</color>" : info.activity > .65f ? "<color=#ffd23f>Aktif</color>" : "<color=#c9d3e0>Sakin</color>";
                GUI.Label(new Rect(r.x + 104, r.y + 40, r.width - 116, 44), $"Seviye {info.baseLevel} · {info.members}/{Alliance.Members} üye · {act}\n<size=11>Dil: Türkçe · katılım serbest</size>", Sm);
                if (GUI.Button(new Rect(r.x + 104, r.y + 90, r.width - 118, 48), "KATIL", UiSkin.ButtonGold))
                {
                    Alliance.Join(d, info.id); GameServices.Save.Save(); SoundFx.Play("promote"); tab = 0;
                    flow.ShowToast($"[{info.tag}] {info.name} ittifakına katıldın!");
                }
                y += 160;
            }
            if (GUI.Button(new Rect(x0, y + 2, w, 54), $"KENDİ İTTİFAKINI KUR  <size=13>({Alliance.CreateGems} elmas)</size>", new GUIStyle(UiSkin.ButtonGreen) { richText = true }))
            { creating = true; cErr = null; SoundFx.Play("click"); }
        }

        // ---------------- Akış ----------------
        static void Feed(Rect area, SaveData d)
        {
            var feed = Alliance.Feed(d);
            float qh = 2 * 46 + 6;
            var box = new Rect(area.x, area.y, area.width, area.height - qh - 8);
            GUI.Box(box, "", UiSkin.CardDark);
            float rowH = 46;
            var inner = new Rect(box.x + 6, box.y + 6, box.width - 12, box.height - 12);
            var view = new Rect(0, 0, inner.width - 18, Mathf.Max(inner.height, feed.Count * rowH));
            if (scroll.y == 0 && view.height > inner.height) scroll.y = view.height; // en yeniler altta
            scroll = GUI.BeginScrollView(inner, scroll, view);
            for (int i = 0; i < feed.Count; i++)
            {
                var f = feed[i]; var r = new Rect(0, i * rowH, view.width, rowH - 4);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, f.me ? new Color(1, .82f, .25f, .15f) : new Color(1, 1, 1, .04f), 0, 8);
                string who = f.me ? "<color=#ffe27a>Sen</color>" : f.who == "Sistem" ? "<color=#8be39d>Sistem</color>" : $"<color=#9fd0ff>{f.who}</color>";
                string body = f.action ? $"<i>{f.text}</i>" : $"\"{f.text}\"";
                GUI.Label(new Rect(r.x + 8, r.y + 2, r.width - 60, r.height - 4), $"<b>{who}</b> {body}", Sm);
                GUI.Label(new Rect(r.xMax - 50, r.y + 2, 46, 20), $"<size=10><color=#7d8696>{f.time}</color></size>", Sm);
            }
            GUI.EndScrollView();
            float qw = (area.width - 12) / 3, qy = box.yMax + 8;
            for (int i = 0; i < Alliance.Quick.Length; i++)
            {
                var r = new Rect(area.x + (i % 3) * (qw + 6), qy + (i / 3) * 52, qw, 46);
                if (GUI.Button(r, Alliance.Quick[i], new GUIStyle(UiSkin.Button) { fontSize = 12, wordWrap = true }))
                { Alliance.Say(d, "Sen", Alliance.Quick[i]); GameServices.Save.Save(); SoundFx.Play("click"); scroll.y = 1e6f; }
            }
        }

        // ---------------- Bağış + yardım ----------------
        static void Donate(GameFlow flow, Rect area, SaveData d)
        {
            int left = Alliance.DonationsLeft(d);
            GUI.Label(new Rect(area.x, area.y, area.width, 24), $"<b>Bağış</b>  <size=12>bugün kalan {left}/{Alliance.DonatePerDay} · her bağış +{Alliance.DonateCoins} katkı, +{Alliance.DonateXp} ittifak XP</size>", Lb);
            float bw = (area.width - 12) / 3, by = area.y + 30;
            string[] nm = { "Altın", "Demir", "Yiyecek" }; Currency[] cur = { Currency.Gold, Currency.Iron, Currency.Food };
            for (int i = 0; i < 3; i++)
            {
                var res = (Alliance.Res)i; int cost = Alliance.DonateCost(d, res);
                GUI.enabled = left > 0;
                if (GUI.Button(new Rect(area.x + i * (bw + 6), by, bw, 60), $"{nm[i]}\n<size=12>{UiSkin.Short(cost)}</size>", new GUIStyle(UiSkin.ButtonGreen) { fontSize = 15, richText = true }))
                {
                    if (Wl.Spend(cur[i], cost, "alliance_donate")) { Alliance.Donated(d, res); Daily.Add(d, "donate"); GameServices.Save.Save(); SoundFx.Play("coin"); flow.ShowToast($"+{Alliance.DonateCoins} katkı puanı"); }
                    else flow.ShowToast($"Yeterli {nm[i].ToLowerInvariant()} yok");
                }
                GUI.enabled = true;
            }

            float y = by + 74;
            var reqs = Alliance.OthersRequests(d);
            int hl = Alliance.HelpsLeft(d);
            GUI.Label(new Rect(area.x, y - 4, area.width - 170, 22), "<b>Yardım bekleyenler</b>", Lb);
            GUI.Label(new Rect(area.x, y + 16, area.width - 170, 18), $"<size=11>her yardım +{Alliance.HelpCoins} katkı</size>", Sm);
            GUI.enabled = hl > 0;
            if (GUI.Button(new Rect(area.xMax - 164, y - 4, 164, 34), $"Hepsine yardım ({hl})", new GUIStyle(UiSkin.ButtonGold) { fontSize = 13 }))
            {
                int c = 0; foreach (var q in reqs) c += Alliance.HelpOthers(d, q.idx);
                Daily.Add(d, "ally_help", hl); GameServices.Save.Save(); SoundFx.Play("power"); flow.ShowToast($"{hl} kişiye yardım ettin: +{c} katkı");
            }
            GUI.enabled = true;
            y += 36;
            var inner = new Rect(area.x, y, area.width, area.yMax - y);
            float rowH = 50;
            scroll = GUI.BeginScrollView(inner, scroll, new Rect(0, 0, inner.width - 18, reqs.Count * rowH));
            foreach (var q in reqs)
            {
                var r = new Rect(0, q.idx * rowH, inner.width - 18, rowH - 6);
                bool done = Alliance.Helped(d, q.idx);
                GUI.Box(r, "", UiSkin.Card);
                GUI.Label(new Rect(r.x + 12, r.y + 4, r.width - 140, r.height - 8), $"<b>{q.who}</b>  <size=12>{q.what}</size>", Sm);
                GUI.enabled = !done;
                if (GUI.Button(new Rect(r.xMax - 118, r.y + 5, 110, r.height - 10), done ? "Yardım edildi" : "Yardım et", new GUIStyle(done ? UiSkin.ButtonGray : UiSkin.Button) { fontSize = 13 }))
                { Alliance.HelpOthers(d, q.idx); Daily.Add(d, "ally_help"); GameServices.Save.Save(); SoundFx.Play("click"); }
                GUI.enabled = true;
            }
            GUI.EndScrollView();
        }

        // ---------------- Patron ----------------
        static void Boss(GameFlow flow, Rect area, SaveData d)
        {
            int bi = Alliance.BossIndex(d);
            var top = new Rect(area.x, area.y, area.width, 150);
            GUI.Box(top, "", UiSkin.CardDark);
            var art = new Rect(top.x + 8, top.y + 8, 110, 134);
            GUI.DrawTexture(art, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C("#3a1a24"), 0, 10);
            var sp = Art.Boss(bi, (int)(Time.time * 2.5f));
            if (sp != null) DialogBox.DrawSprite(new Rect(art.x - 30, art.y - 14, art.width + 60, art.height + 14), sp);
            float tx = top.x + 130, tw = top.width - 142;
            var lw = League.Left(SuruSavasi.Core.GameClock.Now);
            GUI.Label(new Rect(tx, top.y + 6, tw, 26), $"<b>Haftanın patronu: {Core.Battle.BattleData.BossNames[bi]}</b>", Lb);
            GUI.Label(new Rect(tx, top.y + 32, tw, 20), $"<size=12>Bitişe {(int)lw.TotalDays}g {lw.Hours}sa · senin payın %{Alliance.MinePct(d):0.0}</size>", Sm);
            float total = Alliance.TotalPct(d);
            var bar = new Rect(tx, top.y + 60, tw, 20);
            GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .55f), 0, 10);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * total / 100f, bar.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C("#ff5a4d"), 0, 10);
            GUI.Label(bar, $"<b>%{total:0} indirildi</b>", new GUIStyle(ModeUi.Small) { fontSize = 12 });
            int left = Alliance.BossTriesLeft(d);
            GUI.enabled = left > 0 && total < 100;
            if (GUI.Button(new Rect(tx, top.y + 90, tw, 50), total >= 100 ? "Patron devrildi!" : left > 0 ? $"SALDIR  <size=13>({left}/{Alliance.BossTriesPerDay} hak)</size>" : "Bugünkü haklar bitti", new GUIStyle(UiSkin.ButtonRed) { richText = true }))
            { SoundFx.Play("click"); Alliance.BossUseTry(d); GameServices.Save.Save(); flow.PlayMode(new AllianceBossMode()); }
            GUI.enabled = true;

            // Sandıklar
            float y = top.yMax + 10, cw = (area.width - 18) / 4;
            for (int i = 0; i < Alliance.BossMilestones.Length; i++)
            {
                var r = new Rect(area.x + i * (cw + 6), y, cw, 84);
                bool ready = Alliance.MilestoneReady(d, i), got = Alliance.MilestoneClaimed(d, i);
                GUI.Box(r, "", ready ? UiSkin.CardGold : UiSkin.Card);
                var rw = Alliance.MilestoneReward(d, i);
                GUI.Label(new Rect(r.x, r.y + 4, r.width, 22), $"<b>%{Alliance.BossMilestones[i]}</b>", ModeUi.Center);
                GUI.Label(new Rect(r.x + 2, r.y + 26, r.width - 4, 30), $"<size=11><color=#9fe8ff>{rw.gems} elmas</color>\n{UiSkin.Short(rw.gold)} altın</size>", ModeUi.Small);
                if (got) GUI.Label(new Rect(r.x, r.yMax - 26, r.width, 22), "<size=12><color=#8be39d>Alındı</color></size>", ModeUi.Small);
                else if (ready && GUI.Button(new Rect(r.x + 6, r.yMax - 30, r.width - 12, 26), "AL", new GUIStyle(UiSkin.ButtonGold) { fontSize = 13 }))
                {
                    Alliance.ClaimMilestone(d, i); ModeUi.Grant(rw, "alliance"); GameServices.Save.Save(); SoundFx.Play("chest");
                    flow.ShowToast($"%{Alliance.BossMilestones[i]} sandığı: " + ModeUi.RewardLine(rw).Replace("<color=#9fe8ff>", "").Replace("</color>", ""));
                }
                else if (!ready) GUI.Label(new Rect(r.x, r.yMax - 26, r.width, 22), "<size=11><color=#7d8696>Kilitli</color></size>", ModeUi.Small);
                if (ready) Dot(r);
            }
            if (d.allyBossMine == 0) GUI.Label(new Rect(area.x, y + 88, area.width, 20), "<size=11><color=#ffb02e>Patrona hiç vurmazsan sandıkların yarısını alırsın.</color></size>", Sm);

            // Sıralama
            float ly = y + 112;
            GUI.Label(new Rect(area.x, ly, area.width, 24), "<b>Bu haftaki hasar sıralaması</b>", Lb);
            var rank = Alliance.BossRanking(d);
            var inner = new Rect(area.x, ly + 28, area.width, area.yMax - ly - 28);
            float rowH = 32;
            scroll = GUI.BeginScrollView(inner, scroll, new Rect(0, 0, inner.width - 18, rank.Count * rowH));
            for (int i = 0; i < rank.Count; i++)
            {
                var e = rank[i]; var r = new Rect(0, i * rowH, inner.width - 18, rowH - 3);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, e.me ? new Color(1, .82f, .25f, .3f) : new Color(1, 1, 1, .05f), 0, 6);
                GUI.Label(new Rect(r.x + 8, r.y, r.width - 100, r.height), $"<b>{i + 1}.</b> {(e.me ? "<color=#ffe27a>Sen</color>" : e.name)}", Sm);
                GUI.Label(new Rect(r.xMax - 90, r.y, 84, r.height), $"<b>%{e.pct:0.0}</b>", new GUIStyle(Sm) { alignment = TextAnchor.MiddleRight });
            }
            GUI.EndScrollView();
        }

        // ---------------- Üyeler (+ kendi ittifakında yönetim) ----------------
        static bool confirmLeave;
        static void MembersTab(GameFlow flow, Rect area, SaveData d)
        {
            var mem = Alliance.MembersOf(d);
            bool own = d.allyOwn;
            var apps = own ? Alliance.Applicants(d) : new System.Collections.Generic.List<(string name, int power, float activity, string raw)>();
            float rowH = 50, topH = own ? 46 : 0, appH = apps.Count > 0 ? 28 + apps.Count * rowH : 0;
            var list = new Rect(area.x, area.y, area.width, area.height - 54);
            if (own)
            {
                GUI.Label(new Rect(area.x, area.y + 6, area.width - 200, 30), $"<b>Katılım:</b> {(d.allyRule == 0 ? Alliance.RuleFree : Alliance.RuleApprove)}", Sm);
                if (GUI.Button(new Rect(area.xMax - 190, area.y + 2, 190, 36), d.allyRule == 0 ? "Onaylıya çevir" : "Serbest yap", new GUIStyle(UiSkin.Button) { fontSize = 13 }))
                { Alliance.SetRule(d, d.allyRule == 0 ? 1 : 0); GameServices.Save.Save(); SoundFx.Play("click"); }
                list = new Rect(area.x, area.y + topH, area.width, area.height - 54 - topH);
            }
            scroll = GUI.BeginScrollView(list, scroll, new Rect(0, 0, list.width - 18, appH + mem.Count * rowH));
            float y = 0, rw = list.width - 18;
            if (apps.Count > 0)
            {
                GUI.Label(new Rect(0, 0, rw, 26), $"<b>Başvurular ({apps.Count})</b>", Lb); y = 28;
                foreach (var a in apps)
                {
                    var r = new Rect(0, y, rw, rowH - 6);
                    GUI.Box(r, "", UiSkin.CardGold);
                    string act = a.activity > .7f ? "<color=#8be39d>çok aktif</color>" : a.activity > .45f ? "<color=#ffd23f>aktif</color>" : "<color=#c9d3e0>az aktif</color>";
                    GUI.Label(new Rect(r.x + 10, r.y + 3, r.width - 190, r.height - 6), $"<b>{a.name}</b>  <size=11>güç {a.power:N0} · {act}</size>", Sm);
                    if (GUI.Button(new Rect(r.xMax - 176, r.y + 5, 84, r.height - 10), "Kabul", new GUIStyle(UiSkin.ButtonGreen) { fontSize = 13 }))
                    { Alliance.Accept(d, a.raw); GameServices.Save.Save(); SoundFx.Play("promote"); }
                    if (GUI.Button(new Rect(r.xMax - 88, r.y + 5, 80, r.height - 10), "Red", new GUIStyle(UiSkin.ButtonGray) { fontSize = 13 }))
                    { Alliance.Reject(d, a.raw); GameServices.Save.Save(); SoundFx.Play("click"); }
                    y += rowH;
                }
            }
            string[] roles = { "Üye", "Subay", "Lider" }; string[] rc = { "#c9d3e0", "#9fd0ff", "#ffd23f" };
            for (int i = 0; i < mem.Count; i++)
            {
                var m = mem[i]; var r = new Rect(0, y, rw, rowH - 6); y += rowH;
                GUI.Box(r, "", m.me ? UiSkin.CardGold : UiSkin.Card);
                string on = m.me ? "<color=#8be39d>çevrimiçi</color>" : m.activity > .8f ? "<color=#8be39d>çevrimiçi</color>" : m.activity > .5f ? $"<color=#7d8696>{1 + (int)((1 - m.activity) * 10)} sa önce</color>" : "<color=#7d8696>dün</color>";
                bool manage = own && !m.me;
                GUI.Label(new Rect(r.x + 12, r.y + 3, r.width - (manage ? 250 : 150), r.height - 6), $"<b>{(m.me ? "Sen" : m.name)}</b>  <size=11><color={rc[m.role]}>{roles[m.role]}</color> · {on}</size>", Sm);
                GUI.Label(new Rect(r.xMax - (manage ? 236 : 140), r.y + 3, 128, r.height - 6), $"<size=12>Güç</size> <b>{m.power:N0}</b>", new GUIStyle(Sm) { alignment = TextAnchor.MiddleRight });
                if (manage)
                {
                    if (GUI.Button(new Rect(r.xMax - 102, r.y + 5, 50, r.height - 10), m.role == 1 ? "▼" : "▲", new GUIStyle(UiSkin.Button) { fontSize = 14 }))
                    {
                        if (Alliance.ToggleOfficer(d, m.name)) { GameServices.Save.Save(); SoundFx.Play("click"); }
                        else flow.ShowToast($"En çok {Alliance.MaxOfficers} subay olabilir");
                    }
                    if (GUI.Button(new Rect(r.xMax - 48, r.y + 5, 42, r.height - 10), "✕", new GUIStyle(UiSkin.ButtonRed) { fontSize = 14 }))
                    { Alliance.Kick(d, m.name); GameServices.Save.Save(); SoundFx.Play("click"); flow.ShowToast($"{m.name} çıkarıldı"); }
                }
            }
            GUI.EndScrollView();

            var lb = new Rect(area.x, area.yMax - 48, area.width, 46);
            string lt = confirmLeave ? (own ? "Emin misin? İttifak dağılır — tekrar dokun" : "Emin misin? Tekrar dokun") : own ? "İttifakı dağıt" : "İttifaktan ayrıl";
            if (GUI.Button(lb, lt, new GUIStyle(confirmLeave ? UiSkin.ButtonRed : UiSkin.ButtonGray) { fontSize = 14 }))
            {
                if (!confirmLeave) { confirmLeave = true; SoundFx.Play("click"); }
                else { confirmLeave = false; Alliance.Leave(d); GameServices.Save.Save(); SoundFx.Play("click"); flow.ShowToast(own ? "İttifak dağıtıldı" : "İttifaktan ayrıldın"); tab = 0; }
            }
        }

        // ---------------- İttifak kur ----------------
        static bool creating; static string cName = "", cTag = "", cErr; static int cColor, cRule;
        static void CreateForm(GameFlow flow, float x0, float w, SaveData d)
        {
            var fs = new GUIStyle(GUI.skin.textField) { fontSize = 18, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 4, 4) };
            float y = 100;
            GUI.Label(new Rect(x0, y, w, 26), "<b>Kendi ittifakını kur</b>  <size=12>lider sen olursun</size>", Lb); y += 34;
            GUI.Label(new Rect(x0, y, w, 22), "İttifak adı (3–20 harf)", Sm); y += 24;
            cName = GUI.TextField(new Rect(x0, y, w, 44), cName, 20, fs); y += 56;
            GUI.Label(new Rect(x0, y, w, 22), "Etiket (2–4 harf, adının yanında görünür)", Sm); y += 24;
            cTag = GUI.TextField(new Rect(x0, y, 120, 44), cTag, 4, fs).ToUpperInvariant();
            var col = Alliance.ColorChoices[cColor];
            Emblem(new Rect(x0 + w - 76, y - 20, 76, 76), new Alliance.Info { tag = cTag.Length > 0 ? cTag : "?", color = col });
            y += 62;
            GUI.Label(new Rect(x0, y, w, 22), "Renk", Sm); y += 24;
            float cw = (w - 7 * 6) / 8;
            for (int i = 0; i < Alliance.ColorChoices.Length; i++)
            {
                var r = new Rect(x0 + i * (cw + 6), y, cw, cw);
                if (i == cColor) GUI.DrawTexture(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.white, 0, 10);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C(Alliance.ColorChoices[i]), 0, 8);
                if (GUI.Button(r, "", GUIStyle.none)) { cColor = i; SoundFx.Play("click"); }
            }
            y += cw + 14;
            GUI.Label(new Rect(x0, y, w, 22), "Katılım", Sm); y += 24;
            float hw = (w - 6) / 2;
            if (GUI.Button(new Rect(x0, y, hw, 44), Alliance.RuleFree, new GUIStyle(cRule == 0 ? UiSkin.ButtonGold : UiSkin.Button) { fontSize = 14 })) cRule = 0;
            if (GUI.Button(new Rect(x0 + hw + 6, y, hw, 44), Alliance.RuleApprove, new GUIStyle(cRule == 1 ? UiSkin.ButtonGold : UiSkin.Button) { fontSize = 14 })) cRule = 1;
            y += 50;
            GUI.Label(new Rect(x0, y, w, 40), cRule == 0 ? "<size=12>Başvuran herkes hemen katılır.</size>" : "<size=12>Başvuruları sen onaylarsın (Üyeler sekmesi).</size>", Sm); y += 44;
            if (!string.IsNullOrEmpty(cErr)) GUI.Label(new Rect(x0, y, w, 24), $"<color=#ff8a65>{cErr}</color>", Sm);
            y += 28;
            if (GUI.Button(new Rect(x0, y, w, 56), $"KUR  <size=14>({Alliance.CreateGems} elmas)</size>", new GUIStyle(UiSkin.ButtonGold) { richText = true }))
            {
                cErr = Alliance.Validate(cName, cTag);
                if (cErr == null)
                {
                    if (Wl != null && Wl.Spend(Currency.Diamonds, Alliance.CreateGems, "alliance_create"))
                    {
                        Alliance.Create(d, cName, cTag, col, cRule); GameServices.Save.Save(); SoundFx.Play("promote");
                        creating = false; tab = 3; scroll = Vector2.zero;
                        flow.ShowToast($"[{d.allyTag}] {d.allyName} kuruldu!");
                    }
                    else cErr = "Yeterli elmas yok";
                }
            }
            y += 64;
            if (GUI.Button(new Rect(x0, y, w, 44), "Vazgeç", UiSkin.ButtonGray)) { creating = false; SoundFx.Play("click"); }
        }

        // ---------------- Ar-Ge ----------------
        static void TechTab(GameFlow flow, Rect area, SaveData d)
        {
            int left = Alliance.DonationsLeft(d), rec = AllianceTech.Recommended(d), cost = Alliance.DonateCost(d, Alliance.Res.Gold);
            GUI.Label(new Rect(area.x, area.y, area.width, 24), $"<b>Ar-Ge</b>  <size=12>bugün {left}/{Alliance.DonatePerDay} bağış · her bağış +{AllianceTech.DonatePts} puan</size>", Lb);
            GUI.Label(new Rect(area.x, area.y + 24, area.width, 20), $"<size=11>Teknoloji en çok ittifak seviyesi ({Alliance.Level(d)}) kadar yükselir · üyeler önerilene katkı verir</size>", Sm);
            float y = area.y + 50, rowH = 76;
            for (int i = 0; i < AllianceTech.Defs.Length; i++)
            {
                var def = AllianceTech.Defs[i]; int lv = AllianceTech.Lv(d, i);
                bool maxed = AllianceTech.Maxed(d, i), capped = AllianceTech.Capped(d, i);
                var r = new Rect(area.x, y, area.width, rowH - 6);
                GUI.Box(r, "", i == rec ? UiSkin.CardGold : UiSkin.Card);
                GUI.Label(new Rect(r.x + 12, r.y + 4, r.width - 160, 24), $"<b>{def.icon} {def.name}</b> <size=11>Sv. {lv}/{def.max}{(i == rec ? " · <color=#ffd23f>önerilen</color>" : "")}</size>", Sm);
                GUI.Label(new Rect(r.x + 12, r.y + 26, r.width - 160, 20), $"<size=11>{def.effect}: {AllianceTech.Effect(i, lv)}{(maxed ? "" : $" → {AllianceTech.Effect(i, lv + 1)}")}</size>", Sm);
                var bar = new Rect(r.x + 12, r.y + 50, r.width - 172, 10);
                GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .55f), 0, 5);
                float p = maxed ? 1 : Mathf.Clamp01(AllianceTech.Pts(d, i) / (float)AllianceTech.Need(lv));
                GUI.DrawTexture(new Rect(bar.x, bar.y, Mathf.Max(6, bar.width * p), bar.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C(maxed ? "#8be39d" : "#7fd6ff"), 0, 5);
                var br = new Rect(r.xMax - 140, r.y + 10, 128, r.height - 20);
                if (maxed) GUI.Label(br, "<color=#8be39d>En üst seviye</color>", ModeUi.Small);
                else if (capped) GUI.Label(br, $"<size=11><color=#ffb02e>İttifak Sv. {lv + 1} gerekli</color></size>", ModeUi.Small);
                else
                {
                    GUI.enabled = left > 0;
                    if (GUI.Button(br, $"Bağış\n<size=11>{UiSkin.Short(cost)} altın</size>", new GUIStyle(UiSkin.ButtonGreen) { fontSize = 14, richText = true }))
                    {
                        if (Wl.Spend(Currency.Gold, cost, "alliance_donate")) { Alliance.Donated(d, Alliance.Res.Gold, i); Daily.Add(d, "donate"); GameServices.Save.Save(); SoundFx.Play("coin"); flow.ShowToast($"{def.name} +{AllianceTech.DonatePts} puan · +{Alliance.DonateCoins} katkı"); }
                        else flow.ShowToast("Yeterli altın yok");
                    }
                    GUI.enabled = true;
                }
                y += rowH;
            }
        }

        // ---------------- Düello ----------------
        static readonly System.Collections.Generic.Dictionary<string, string> KeyName = new System.Collections.Generic.Dictionary<string, string>
        {
            { "upgrade", "Bina yükselt" }, { "gather", "Üretim topla" }, { "ally_help", "Yardım et" }, { "clear", "Bölüm geç" }, { "stars3", "3 yıldız" },
            { "boss", "Patron" }, { "gates", "Kapı" }, { "train", "Asker eğit" }, { "talent", "Yetenek aç" }, { "donate", "Bağış" },
            { "tower_floor", "Kule katı" }, { "surv_wave", "Dalga" }, { "hunt_tier", "Av kademesi" }, { "ally_boss", "İttifak patronu" }, { "quest", "Günlük görev" },
        };

        static void WarTab(GameFlow flow, Rect area, SaveData d)
        {
            var me = Alliance.Mine(d); var opp = Alliance.Describe(AllianceWar.Opponent(d));
            var wk = AllianceWar.Week(d); int today = AllianceWar.Today;

            // Skor kartı
            var top = new Rect(area.x, area.y, area.width, 96);
            GUI.Box(top, "", UiSkin.CardDark);
            Emblem(new Rect(top.x + 10, top.y + 10, 60, 60), me);
            Emblem(new Rect(top.xMax - 70, top.y + 10, 60, 60), opp);
            GUI.Label(new Rect(top.x + 4, top.y + 72, 140, 20), $"<size=11><color={me.color}>[{me.tag}]</color> biz</size>", Sm);
            GUI.Label(new Rect(top.xMax - 144, top.y + 72, 140, 20), $"<size=11><color={opp.color}>[{opp.tag}]</color> {opp.name}</size>", new GUIStyle(Sm) { alignment = TextAnchor.UpperRight });
            GUI.Label(new Rect(top.x + 80, top.y + 8, top.width - 160, 44), $"<b>{wk.usWins}  –  {wk.themWins}</b>", new GUIStyle(ModeUi.CenterBig) { fontSize = 30 });
            string sub = wk.decided ? (wk.win ? "<color=#8be39d>Düelloyu kazandık!</color>" : "<color=#ff8a65>Düelloyu kaybettik</color>") : $"<size=11>{AllianceWar.WinTarget} galibiyet puanı kazandırır · Cmt ×4</size>";
            GUI.Label(new Rect(top.x + 80, top.y + 52, top.width - 160, 34), sub, ModeUi.Small);

            // Gün şeridi
            float y = top.yMax + 8, dw = (area.width - 5 * 5) / 6;
            for (int i = 0; i < AllianceWar.Days; i++)
            {
                var r = new Rect(area.x + i * (dw + 5), y, dw, 46);
                var s = AllianceWar.Score(d, i);
                Color c = s.skip ? new Color(.16f, .18f, .22f) : s.done ? (s.won ? new Color(.25f, .6f, .32f) : new Color(.62f, .24f, .22f)) : i == today ? new Color(.85f, .65f, .15f) : new Color(.2f, .23f, .3f);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 8);
                string mark = s.skip ? "–" : s.done ? (s.won ? "✦" : "■") : i == today ? "◎" : AllianceWar.Themes[i].icon;
                GUI.Label(r, $"<b>{AllianceWar.DayShort[i]}</b><size=10>×{AllianceWar.Weight[i]}</size>\n<size=12>{mark}</size>", new GUIStyle(ModeUi.Small) { fontSize = 12 });
                if (AllianceWar.ChestReady(d, i, 0) || AllianceWar.ChestReady(d, i, 1) || AllianceWar.ChestReady(d, i, 2)) Dot(r);
            }
            y += 54;

            // Hafta ödülü (pazar ya da geçen haftadan kalan)
            int wc = AllianceWar.WeekClaimable(d);
            if (wc >= 0)
            {
                var rw = AllianceWar.WeekReward(d, wc == 1);
                var r = new Rect(area.x, y, area.width, 116);
                GUI.Box(r, "", UiSkin.CardGold);
                GUI.Label(new Rect(r.x + 12, r.y + 6, r.width - 24, 26), wc == 1 ? "<b>Zafer sandığı</b>" : "<b>Teselli sandığı</b>", Lb);
                GUI.Label(new Rect(r.x + 12, r.y + 32, r.width - 24, 24), "<size=12>" + ModeUi.RewardLine(rw) + $"  +{(wc == 1 ? 150 : 60)} katkı · +{(wc == 1 ? 2 : 1)} hızlandırıcı</size>", Sm);
                if (GUI.Button(new Rect(r.x + 12, r.y + 62, r.width - 24, 46), "AL", UiSkin.ButtonGold))
                {
                    AllianceWar.ClaimWeek(d); ModeUi.Grant(rw, "alliance"); GameServices.Save.Save(); SoundFx.Play("chest");
                    flow.ShowToast((wc == 1 ? "Zafer sandığı: " : "Teselli sandığı: ") + ModeUi.RewardLine(rw).Replace("<color=#9fe8ff>", "").Replace("</color>", ""));
                }
                y += 124;
            }

            if (today >= AllianceWar.Days)
            {
                GUI.Label(new Rect(area.x, y, area.width, 60), "<b>Pazar: sonuç günü.</b> <size=12>Yeni düello pazartesi başlar; yeni rakip ve yeni temalar gelir.</size>", Lb);
                y += 64;
            }
            else
            {
                // Bugünün teması + canlı skor
                var th = AllianceWar.Themes[today]; var s = AllianceWar.Score(d, today);
                var left = SuruSavasi.Core.GameClock.Now.Date.AddDays(1) - SuruSavasi.Core.GameClock.Now;
                var card = new Rect(area.x, y, area.width, 118);
                GUI.Box(card, "", UiSkin.Card);
                GUI.Label(new Rect(card.x + 12, card.y + 6, card.width - 24, 24), $"<b>{th.icon} {th.name}</b>  <size=11>bitişe {left.Hours}sa {left.Minutes}dk</size>", Lb);
                string keys;
                if (th.pts == null) keys = th.hint;
                else { var parts = new System.Collections.Generic.List<string>(); foreach (var kv in th.pts) parts.Add($"{(KeyName.TryGetValue(kv.Key, out var n) ? n : kv.Key)} <color=#ffd23f>{kv.Value}</color>"); keys = string.Join(" · ", parts); }
                GUI.Label(new Rect(card.x + 12, card.y + 30, card.width - 24, 36), $"<size=11>{keys}</size>", Sm);
                float tot = Mathf.Max(1, s.us + s.them);
                var bar = new Rect(card.x + 12, card.y + 70, card.width - 24, 18);
                GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C(opp.color) * new Color(.8f, .8f, .8f, 1), 0, 9);
                GUI.DrawTexture(new Rect(bar.x, bar.y, Mathf.Max(10, bar.width * s.us / tot), bar.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C(me.color), 0, 9);
                GUI.Label(new Rect(card.x + 12, card.y + 90, card.width / 2, 22), $"<size=12><b>{s.us:N0}</b> biz</size>", Sm);
                GUI.Label(new Rect(card.center.x, card.y + 90, card.width / 2 - 12, 22), $"<size=12>rakip <b>{s.them:N0}</b></size>", new GUIStyle(Sm) { alignment = TextAnchor.UpperRight });
                y += 126;

                // Kişisel sandıklar
                GUI.Label(new Rect(area.x, y, area.width, 22), $"<b>Senin puanın bugün: <color=#ffd23f>{d.warPts[today]:N0}</color></b>", Lb);
                y += 26;
                float cw = (area.width - 12) / 3;
                for (int i = 0; i < 3; i++)
                {
                    var r = new Rect(area.x + i * (cw + 6), y, cw, 74);
                    bool ready = AllianceWar.ChestReady(d, today, i), got = AllianceWar.ChestClaimed(d, today, i);
                    GUI.Box(r, "", ready ? UiSkin.CardGold : UiSkin.Card);
                    var rw = AllianceWar.ChestReward(d, i);
                    GUI.Label(new Rect(r.x, r.y + 2, r.width, 20), $"<b>{AllianceWar.Chest[i]:N0}</b>", ModeUi.Center);
                    GUI.Label(new Rect(r.x + 2, r.y + 20, r.width - 4, 24), $"<size=10>{UiSkin.Short(rw.gold)} altın" + (i >= 1 ? " +hız" : "") + (rw.gems > 0 ? $" <color=#9fe8ff>+{rw.gems}♦</color>" : "") + "</size>", ModeUi.Small);
                    if (got) GUI.Label(new Rect(r.x, r.yMax - 24, r.width, 20), "<size=11><color=#8be39d>Alındı</color></size>", ModeUi.Small);
                    else if (ready && GUI.Button(new Rect(r.x + 6, r.yMax - 28, r.width - 12, 24), "AL", new GUIStyle(UiSkin.ButtonGold) { fontSize = 12 }))
                    { if (AllianceWar.ClaimChest(d, today, i)) { ModeUi.Grant(rw, "alliance"); GameServices.Save.Save(); SoundFx.Play("chest"); flow.ShowToast("Düello sandığı: " + ModeUi.RewardLine(rw).Replace("<color=#9fe8ff>", "").Replace("</color>", "")); } }
                    else if (!ready) { float p = Mathf.Clamp01(d.warPts[today] / (float)AllianceWar.Chest[i]); var pb = new Rect(r.x + 8, r.yMax - 18, r.width - 16, 8); GUI.DrawTexture(pb, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .5f), 0, 4); GUI.DrawTexture(new Rect(pb.x, pb.y, pb.width * p, pb.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C("#ffd23f"), 0, 4); }
                    if (ready) Dot(r);
                }
                y += 82;
            }

            // Önceki günlerden açılmamış sandıklar
            bool old = false; for (int dd = 0; dd < AllianceWar.Days; dd++) if (dd != today) for (int i = 0; i < 3; i++) if (AllianceWar.ChestReady(d, dd, i)) old = true;
            if (old && GUI.Button(new Rect(area.x, y, area.width, 40), "Önceki günlerin sandıklarını al", new GUIStyle(UiSkin.ButtonGreen) { fontSize = 14 }))
            {
                var sum = new LevelReward();
                for (int dd = 0; dd < AllianceWar.Days; dd++) if (dd != today) for (int i = 0; i < 3; i++)
                    if (AllianceWar.ClaimChest(d, dd, i)) { var rw = AllianceWar.ChestReward(d, i); sum.gold += rw.gold; sum.iron += rw.iron; sum.food += rw.food; sum.gems += rw.gems; }
                ModeUi.Grant(sum, "alliance"); GameServices.Save.Save(); SoundFx.Play("chest");
                flow.ShowToast(ModeUi.RewardLine(sum).Replace("<color=#9fe8ff>", "").Replace("</color>", ""));
            }
            if (old) y += 46;

            // Bugünkü katkı sıralaması
            if (today < AllianceWar.Days && y < area.yMax - 60)
            {
                GUI.Label(new Rect(area.x, y, area.width, 22), "<b>Bugün en çok katkı verenler</b>", Lb);
                var rank = AllianceWar.Ranking(d, today);
                var inner = new Rect(area.x, y + 24, area.width, area.yMax - y - 24);
                float rowH = 28;
                scroll = GUI.BeginScrollView(inner, scroll, new Rect(0, 0, inner.width - 18, rank.Count * rowH));
                for (int i = 0; i < rank.Count; i++)
                {
                    var e = rank[i]; var r = new Rect(0, i * rowH, inner.width - 18, rowH - 3);
                    GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, e.me ? new Color(1, .82f, .25f, .3f) : new Color(1, 1, 1, .05f), 0, 6);
                    GUI.Label(new Rect(r.x + 8, r.y, r.width - 110, r.height), $"<b>{i + 1}.</b> {(e.me ? "<color=#ffe27a>Sen</color>" : e.name)}", Sm);
                    GUI.Label(new Rect(r.xMax - 100, r.y, 94, r.height), $"<b>{e.pts:N0}</b>", new GUIStyle(Sm) { alignment = TextAnchor.MiddleRight });
                }
                GUI.EndScrollView();
            }
        }

        // ---------------- Mağaza ----------------
        static void ShopTab(GameFlow flow, Rect area, SaveData d)
        {
            GUI.Label(new Rect(area.x, area.y, area.width, 24), $"<b>Katkı puanın: <color=#ffd23f>{d.allyCoins}</color></b>", Lb);
            GUI.Label(new Rect(area.x, area.y + 24, area.width, 20), "<size=11>Bağış, yardım ve patrondan kazanılır · haftalık sınırlar pazartesi yenilenir</size>", Sm);
            float y = area.y + 50;
            for (int i = 0; i < Alliance.Shop.Length; i++)
            {
                var it = Alliance.Shop[i]; var r = new Rect(area.x, y, area.width, 78);
                GUI.Box(r, "", UiSkin.Card);
                int price = Alliance.PriceOf(d, it), bought = Alliance.Bought(d, i);
                GUI.Label(new Rect(r.x + 14, r.y + 8, r.width - 170, 26), $"<b>{it.name}</b>", Lb);
                GUI.Label(new Rect(r.x + 14, r.y + 36, r.width - 170, 36), $"{it.desc} · bu hafta {bought}/{it.weekly}", Sm);
                GUI.enabled = Alliance.CanBuy(d, i);
                if (GUI.Button(new Rect(r.xMax - 150, r.y + 14, 136, 50), bought >= it.weekly ? "Tükendi" : $"{price} katkı", new GUIStyle(UiSkin.ButtonGold) { fontSize = 15 }))
                {
                    var s = Alliance.Buy(d, i, Grant, rnd);
                    if (s != null) { GameServices.Save.Save(); SoundFx.Play("chest"); flow.ShowToast(s); }
                }
                GUI.enabled = true;
                y += 86;
            }
        }
    }
}
