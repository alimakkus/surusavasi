using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Modlar ekranı: kampanya dışındaki oyun stilleri + haftalık lig girişi.
    /// Her kart: görsel, açıklama, günlük haklar ve başlat düğmesi.</summary>
    public static class ModesScreen
    {
        static SaveData D => GameServices.Save.Data;
        static Wallet Wl => GameServices.Wallet;
        const float CH = 186, ART_W = 96, ART_H = 128;

        public static void Draw(GameFlow flow, float x0, float w)
        {
            if (GUI.Button(new Rect(x0, 48, 90, 40), Dil.T("‹ Geri"), UiSkin.Button)) { flow.Show(GameScreen.Base); return; }
            GUI.Label(new Rect(x0 + 100, 48, w - 250, 40), Dil.T("<b>Oyun Modları</b>"), UiSkin.Label);
            // Lig düğmesi: lig rengi + sonuç bekliyorsa kırmızı nokta
            var d = D; League.Check(d);
            var lr = new Rect(x0 + w - 146, 46, 146, 44);
            if (GUI.Button(lr, Dil.F("Lig: {0}\n<size=11>{1} puan</size>", League.TierNames[d.leagueTier], d.leaguePts), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(14), richText = true }))
            { SoundFx.Play("click"); flow.Show(GameScreen.League); return; }
            if (d.leagueResPending) Dot(lr);
            // İçerik ekrana sığmazsa kaydırılır (fırtına + haftalık meydan okuma + 3 mod)
            float contentH = (SnowEvent.Unlocked(d) ? 92 : 0) + (WeeklyChallenge.Open(d) ? 112 : 0) + 3 * (CH + 8);
            scroll = GUI.BeginScrollView(new Rect(x0, 96, w + 16, 800 - 100), scroll, new Rect(0, 0, w, contentH));
            float y = 0, cx = 0;   // kaydırma alanının içinde yerel koordinat
            y = Weekly(flow, cx, y, w);
            y = Storm(flow, cx, y, w);
            Tower(flow, cx, y, w); y += CH + 8;
            Hunt(flow, cx, y, w); y += CH + 8;
            Survival(flow, cx, y, w);
            GUI.EndScrollView();
        }
        static Vector2 scroll;

        // ---------------- Haftalık meydan okuma ----------------
        static float Weekly(GameFlow flow, float x0, float y, float w)
        {
            var d = D; if (!WeeklyChallenge.Open(d)) return y;
            var now = GameClock.UtcNow; WeeklyChallenge.Ensure(d, now);
            var tw = WeeklyChallenge.Current(now);
            var r = new Rect(x0, y, w, 104);
            float pu = .5f + .5f * Mathf.Sin(Time.time * 2.2f);
            GUI.DrawTexture(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(.7f, .5f, 1f, .15f + .15f * pu), 0, 14);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C("#2e2150"), 0, 12);
            var left = WeeklyChallenge.Left(now);
            GUI.Label(new Rect(r.x + 14, r.y + 6, r.width - 180, 24), Dil.T("<b><color=#d7b8ff>HAFTALIK MEYDAN OKUMA</color></b>"), new GUIStyle(UiSkin.Label) { richText = true, fontSize = Access.Fs(15), wordWrap = false, clipping = TextClipping.Clip });
            GUI.Label(new Rect(r.x + 14, r.y + 30, r.width - 180, 44), $"<b>{tw.name}</b>: <size=12>{tw.desc}</size>", new GUIStyle(UiSkin.Small) { richText = true, wordWrap = true, fontSize = Access.Fs(13) });
            // kademeler
            string tiers = "";
            for (int t = 0; t < 3; t++) tiers += d.weeklyBest >= WeeklyChallenge.TierScore[t] ? "<color=#ffd23f>★</color>" : "<color=#7d8696>☆</color>";
            GUI.Label(new Rect(r.x + 14, r.y + 76, r.width - 180, 24), Dil.F("<size=12>En iyin <b>{0}</b>  {1}  · bitişe {2}g {3}sa</size>", d.weeklyBest, tiers, (int)left.TotalDays, left.Hours), new GUIStyle(UiSkin.Small) { richText = true, wordWrap = false, clipping = TextClipping.Clip });
            var br = new Rect(r.xMax - 156, r.y + 12, 146, 50);
            if (GUI.Button(br, Dil.T("MEYDAN OKU"), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(15) }))
            { SoundFx.Play("click"); flow.PlayMode(new ChallengeMode()); }
            if (PlayGames.Available && GUI.Button(new Rect(r.xMax - 156, r.y + 66, 146, 30), Dil.T("Haftalık sıralama ›"), new GUIStyle(UiSkin.Button) { fontSize = Access.Fs(12) }))
            { SoundFx.Play("click"); PlayLeaderboards.Show("weekly", flow.ShowToast, weekly: true); }
            return r.yMax + 8;
        }

        static void Dot(Rect r)
        {
            float pu = 1 + .15f * Mathf.Sin(Time.time * 6);
            GUI.DrawTexture(new Rect(r.xMax - 10 - 6 * pu, r.y - 4 - 6 * pu, 14 * pu, 14 * pu), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(.88f, .27f, .23f), 0, 7 * pu);
        }

        static void Header(Rect r, string title, string sub)
        {
            var rib = new Rect(r.x + ART_W + 20, r.y + 8, r.width - ART_W - 30, 32);
            GUI.Box(rib, "", UiSkin.Ribbon);
            GUI.Label(rib, $"<b>{title}</b>", ModeUi.Center);
            GUI.Label(new Rect(rib.x + 2, r.y + 42, rib.width - 4, 52), sub, new GUIStyle(UiSkin.Small) { wordWrap = true, richText = true, fontSize = Access.Fs(12) });
        }

        static void Locked(Rect r, int need)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .55f), 0, 14);
            GUI.Label(r, Dil.F("<b>KİLİTLİ</b>\n<size=13>{0}. bölümü geç</size>", need - 1), ModeUi.CenterBig);
        }

        static Rect ArtBox(Rect r, string bg)
        {
            var art = new Rect(r.x + 10, r.y + 10, ART_W, ART_H);
            GUI.DrawTexture(art, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C(bg), 0, 10);
            return art;
        }

        /// <summary>Rekor yazısı; Play Games açıksa dokununca o modun dünya sıralaması açılır.</summary>
        static void RecordCaption(Rect art, string main, string lb)
        {
            bool pgs = PlayGames.Available;
            Caption(art, pgs ? Dil.T("Rekor · Sıralama ›") : Dil.T("Rekor"), main);
            if (pgs && GUI.Button(new Rect(art.x - 6, art.yMax + 2, art.width + 12, 44), "", GUIStyle.none)) { SoundFx.Play("click"); PlayLeaderboards.Show(lb, null); }
        }

        static void Caption(Rect art, string top, string main) =>
            GUI.Label(new Rect(art.x - 6, art.yMax + 2, art.width + 12, 44), $"<size=11>{top}</size>\n<b>{main}</b>", ModeUi.Small);

        static GUIStyle info;
        static GUIStyle Info => info ??= new GUIStyle(UiSkin.Small) { richText = true, wordWrap = true, fontSize = Access.Fs(12) };

        // ---------------- Kar Fırtınası (hafta sonu etkinliği) ----------------
        static float Storm(GameFlow flow, float x0, float y, float w)
        {
            var d = D; var now = SnowEvent.Now;
            if (!SnowEvent.Unlocked(d)) return y;
            bool open = SnowEvent.Active(now);
            var r = new Rect(x0, y, w, 84);
            float pu = .5f + .5f * Mathf.Sin(Time.time * 2.5f);
            if (open) GUI.DrawTexture(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(.6f, .88f, 1f, .2f + .2f * pu), 0, 14);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C(open ? "#1d4f78" : "#1c2738"), 0, 12);
            // Kar taneleri
            for (int i = 0; i < 14; i++)
            {
                float fx = r.x + Mathf.Repeat(i * 61f + Time.time * 12, r.width - 6), fy = r.y + Mathf.Repeat(i * 23f + Time.time * (18 + i % 4 * 5), r.height - 6);
                GUI.DrawTexture(new Rect(fx, fy, 3, 3), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, 1, 1, open ? .7f : .25f), 0, 1.5f);
            }
            var tl = SnowEvent.Until(now);
            string when = open ? Dil.F("bitişe {0}sa {1}dk", (int)tl.TotalHours, tl.Minutes) : Dil.F("cumartesi açılır · {0}g {1}sa", (int)tl.TotalDays, tl.Hours);
            GUI.Label(new Rect(r.x + 14, r.y + 6, r.width - 180, 26), Dil.T("<b><color=#bff4ff>KAR FIRTINASI</color></b>  <size=11>hafta sonu etkinliği</size>"), new GUIStyle(UiSkin.Label) { richText = true, fontSize = Access.Fs(16) });
            GUI.Label(new Rect(r.x + 14, r.y + 32, r.width - 180, 48), Dil.F("<size=12>Düşmanlar yavaş ama dayanıklı, kapılar güçlü. Zafer: +{0} SP, {1} elmas · {2}</size>", SnowEvent.WinSP, SnowEvent.WinGems, when), new GUIStyle(UiSkin.Small) { richText = true, wordWrap = true });
            var br = new Rect(r.xMax - 156, r.y + 14, 146, 56);
            int left = SnowEvent.TriesLeft(d, now);
            GUI.enabled = open && left > 0;
            if (GUI.Button(br, open ? (left > 0 ? Dil.F("FIRTINAYA GİR\n<size=12>{0}/{1} hak</size>", left, SnowEvent.TriesPerDay) : Dil.T("Haklar bitti")) : Dil.T("Kapalı"), new GUIStyle(open ? UiSkin.ButtonGold : UiSkin.ButtonGray) { fontSize = Access.Fs(14), richText = true }))
            { SoundFx.Play("click"); SnowEvent.UseTry(d, now); GameServices.Save.Save(); flow.PlayMode(new EventMode()); }
            GUI.enabled = true;
            return r.yMax + 8;
        }

        // ---------------- Kule Tırmanışı ----------------
        static void Tower(GameFlow flow, float x0, float y, float w)
        {
            var d = D; var r = new Rect(x0, y, w, CH);
            GUI.Box(r, "", UiSkin.CardDark);
            var art = ArtBox(r, "#3b2f6b");
            float t = Time.time;
            for (int i = 0; i < 5; i++)
            {
                float fw = 62 - i * 7, fy = art.yMax - 20 - i * 21;
                bool lit = i < Mathf.Min(5, d.towerBest / 3 + 1);
                GUI.DrawTexture(new Rect(art.center.x - fw / 2, fy, fw, 18), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, lit ? ModeUi.C("#8f7bd9") : ModeUi.C("#55497f"), 0, 3);
                GUI.DrawTexture(new Rect(art.center.x - 4, fy + 5, 8, 9), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, lit ? new Color(1, .85f, .4f, .7f + .3f * Mathf.Sin(t * 3 + i)) : new Color(.15f, .12f, .25f), 0, 2);
            }
            GUI.DrawTexture(new Rect(art.center.x - 2, art.y + 6, 3, 14), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.white, 0, 0);
            GUI.DrawTexture(new Rect(art.center.x + 1, art.y + 6 + Mathf.Sin(t * 4), 15, 8), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C("#ff5a4d"), 0, 2);
            RecordCaption(art, Dil.F("Kat {0}", d.towerBest), "tower");

            Header(r, Dil.T("KULE TIRMANIŞI"), Dil.T("Tek can, sonsuz kat. Her kattan sonra 3 güçlendirmeden birini seç. 5, 10, 20. katlarda ekipman sandığı!"));
            if (!Modes.TowerOpen(d)) { Locked(r, Modes.TowerUnlock); return; }

            float bx = r.x + ART_W + 20, bw = r.width - ART_W - 30, by = r.y + 96;
            if (Modes.TowerInRun(d))
            {
                GUI.Label(new Rect(bx, by, bw, 22), Dil.F("Devam eden koşu: <b>Kat {0}</b> · {1} güçlendirme", d.towerFloor, d.towerBoons.Count), Info);
                if (GUI.Button(new Rect(bx, by + 26, bw - 72, 58), Dil.F("DEVAM ET  <size=13>Kat {0}</size>", d.towerFloor), UiSkin.ButtonGreen))
                { SoundFx.Play("click"); flow.PlayMode(new TowerMode(d.towerFloor)); }
                if (GUI.Button(new Rect(bx + bw - 66, by + 26, 66, 58), Dil.T("<size=12>Bırak</size>"), UiSkin.ButtonGray)) { Modes.TowerEnd(d); GameServices.Save.Save(); }
                return;
            }
            int free = Modes.TowerFreeLeft(d);
            GUI.Label(new Rect(bx, by, bw, 22), Dil.F("Bugünkü ücretsiz koşu: <b>{0}/{1}</b>", free, Modes.TowerFreePerDay), Info);
            if (free > 0)
            {
                if (GUI.Button(new Rect(bx, by + 26, bw, 58), Dil.T("TIRMANIŞA BAŞLA"), UiSkin.ButtonGold))
                { SoundFx.Play("click"); Modes.TowerStart(d, "free"); GameServices.Save.Save(); flow.PlayMode(new TowerMode(1)); }
            }
            else
            {
                float hw = (bw - 8) / 2;
                GUI.enabled = Modes.TowerAdLeft(d) > 0;
                if (GUI.Button(new Rect(bx, by + 26, hw, 58), Dil.T("▶ Reklamla\nyeni koşu"), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(13) }))
                    Shop.WatchAd(AdPlacement.PowerBoost, () => { Modes.TowerStart(d, "ad"); GameServices.Save.Save(); flow.PlayMode(new TowerMode(1)); });
                GUI.enabled = true;
                if (GUI.Button(new Rect(bx + hw + 8, by + 26, hw, 58), Dil.F("{0} elmas\nyeni koşu", Modes.TowerGemCost), new GUIStyle(UiSkin.Button) { fontSize = Access.Fs(13) }))
                {
                    if (Wl.Spend(Currency.Diamonds, Modes.TowerGemCost, "tower_run")) { Modes.TowerStart(d, "gem"); GameServices.Save.Save(); flow.PlayMode(new TowerMode(1)); }
                    else flow.Toast(Dil.T("Yeterli elmas yok"));
                }
            }
        }

        // ---------------- Patron Avı ----------------
        static void Hunt(GameFlow flow, float x0, float y, float w)
        {
            var d = D; var r = new Rect(x0, y, w, CH);
            GUI.Box(r, "", UiSkin.CardDark);
            int bi = Modes.HuntBoss(d);
            var art = ArtBox(r, "#5a1f24");
            var sp = Art.Boss(bi, (int)(Time.time * 2.5f));
            if (sp != null) DialogBox.DrawSprite(new Rect(art.x - 36, art.y - 18, art.width + 72, art.height + 14), sp);
            Caption(art, Dil.T("Bugünün patronu"), BattleData.BossNames[bi]);

            Header(r, Dil.T("PATRON AVI"), Dil.F("Koşu yok, ordun hazır! {0:0} saniyede patrona en çok hasarı ver. Canı 10 kat, kademe ödülleri her gün yenilenir.", Modes.HuntTime));
            if (!Modes.HuntOpen(d)) { Locked(r, Modes.HuntUnlock); return; }

            float bx = r.x + ART_W + 20, bw = r.width - ART_W - 30, by = r.y + 92;
            HuntMode.TierBar(new Rect(bx + 10, by - 4, bw - 20, 34), d.huntBest / 1000f, d.huntTiers);
            int left = Modes.HuntTriesLeft(d);
            if (left > 0)
            {
                if (GUI.Button(new Rect(bx, by + 36, bw, 54), Dil.F("AVA ÇIK  <size=13>({0} hak · en iyi %{1:0})</size>", left, d.huntBest / 10f), UiSkin.ButtonRed))
                { SoundFx.Play("click"); Modes.HuntUseTry(d); GameServices.Save.Save(); flow.PlayMode(new HuntMode()); }
            }
            else
            {
                GUI.enabled = Modes.HuntAdLeft(d) > 0;
                if (GUI.Button(new Rect(bx, by + 36, bw, 54), GUI.enabled ? Dil.T("▶ Reklam izle: +1 deneme") : Dil.T("Haklar bitti, yarın yeni patron"), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(14) }))
                    Shop.WatchAd(AdPlacement.SecondChance, () => { Modes.HuntAddAdTry(d); GameServices.Save.Save(); });
                GUI.enabled = true;
            }
        }

        // ---------------- Hayatta Kalma ----------------
        static void Survival(GameFlow flow, float x0, float y, float w)
        {
            var d = D; var r = new Rect(x0, y, w, CH);
            GUI.Box(r, "", UiSkin.CardDark);
            var art = ArtBox(r, "#24452e");
            var tw = Art.WallTower(4);
            if (tw != null) DialogBox.DrawSprite(new Rect(art.x + 8, art.y + 6, art.width - 16, art.height - 10), tw);
            // Kulenin önünde yürüyen zombiler
            var z = Art.Enemy(0, "walker", (int)(Time.time * 4));
            if (z != null)
                for (int i = 0; i < 2; i++)
                {
                    float zx = art.x + Mathf.Repeat(Time.time * 14 + i * 48, art.width - 20);
                    DialogBox.DrawSprite(new Rect(zx - 8, art.yMax - 46, 36, 44), z);
                }
            RecordCaption(art, Dil.F("Dalga {0}", d.survBest), "surv");

            Header(r, Dil.T("HAYATTA KALMA"), Dil.T("Dalga dalga zombi! Her öldürme para verir. Dalga arasında asker, hasar, şifa ve yol kenarına savunma kulesi al."));
            if (!Modes.SurvOpen(d)) { Locked(r, Modes.SurvUnlock); return; }

            float bx = r.x + ART_W + 20, bw = r.width - ART_W - 30, by = r.y + 96;
            int free = Modes.SurvFreeLeft(d);
            GUI.Label(new Rect(bx, by, bw, 22), Dil.F("Bugünkü ücretsiz koşu: <b>{0}/{1}</b>   Lig: +{2}/dalga", free, Modes.SurvFreePerDay, League.PtsSurvWave), Info);
            if (free > 0)
            {
                if (GUI.Button(new Rect(bx, by + 26, bw, 58), Dil.T("SAVUNMAYA GEÇ"), UiSkin.ButtonGreen))
                { SoundFx.Play("click"); Modes.SurvStart(d, "free"); GameServices.Save.Save(); flow.PlayMode(new SurvivalMode()); }
            }
            else
            {
                GUI.enabled = Modes.SurvAdLeft(d) > 0;
                if (GUI.Button(new Rect(bx, by + 26, bw, 58), GUI.enabled ? Dil.T("▶ Reklam izle: yeni koşu") : Dil.T("Haklar bitti, yarın tekrar"), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(14) }))
                    Shop.WatchAd(AdPlacement.PowerBoost, () => { Modes.SurvStart(d, "ad"); GameServices.Save.Save(); flow.PlayMode(new SurvivalMode()); });
                GUI.enabled = true;
            }
        }
    }
}
