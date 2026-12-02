using System.Collections.Generic;
using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Dünya haritası ekranı: sürükleyerek gezilir, +/− ile yakınlaşır. Kareye dokununca alt panelde ne olduğu ve yapılabilecekler çıkar:
    /// zombiye saldır, patrona toplu saldırı başlat, ittifak saldırısına katıl, ışınlan, bayrak dik, yer imi ekle.</summary>
    public static class WorldMapScreen
    {
        static SaveData D => GameServices.Save.Data;
        static Wallet Wl => GameServices.Wallet;
        static readonly float[] Zooms = { 22, 32, 46 };
        static int zoom = 1;
        static float camX = -1, camY;
        static int selX = -1, selY = -1;
        static bool dragging; static float moved;
        static int popup; // 1 arama/yer imleri, 2 enerji, 3 ücretli ışınlanma onayı
        static string sx = "", sy = "", markName = "";
        const float VY = 96, PanelH = 176;

        static GUIStyle sm, lb, tiny, center;
        static GUIStyle Sm => sm ??= new GUIStyle(UiSkin.Small) { richText = true, wordWrap = true, fontSize = 13 };
        static GUIStyle Lb => lb ??= new GUIStyle(UiSkin.Label) { richText = true, wordWrap = true };
        static GUIStyle Tiny => tiny ??= new GUIStyle(UiSkin.Small) { richText = true, alignment = TextAnchor.MiddleCenter, fontSize = 10, normal = { textColor = Color.white } };
        static GUIStyle Center => center ??= new GUIStyle(UiSkin.Small) { richText = true, alignment = TextAnchor.MiddleCenter, fontSize = 12, normal = { textColor = Color.white } };

        /// <summary>Haritayı açar; x,y verilirse oraya odaklanır ve o kareyi seçer.</summary>
        public static void Open(GameFlow flow, int x = -1, int y = -1)
        {
            var d = D; WorldMap.Ensure(d);
            if (x < 0) { x = d.mapX; y = d.mapY; selX = -1; } else { selX = x; selY = y; }
            camX = x; camY = y; popup = 0;
            flow.Show(GameScreen.WorldMap);
        }

        // ---------------- Çizim yardımcıları ----------------
        static void Fill(Rect r, Color c, float rad = 0) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, rad);
        static Color ZoneColor(int lvl) { float t = (lvl - 1) / 29f; return Color.Lerp(new Color(.20f, .30f, .17f), new Color(.33f, .14f, .17f), t); }

        // Kare listeleri saniyede bir yenilenir (her karede tüm üyeleri hesaplamamak için)
        static float cacheT = -10; static List<WorldMap.Ent> members, rivals, bosses, allyR;
        static List<WorldMap.Flag> myFlags; static List<(int id, string color, List<WorldMap.Flag> flags)> rivalFlags;
        static void Refresh(SaveData d)
        {
            if (Time.unscaledTime - cacheT < 1f && members != null) return;
            cacheT = Time.unscaledTime;
            members = WorldMap.MemberBases(d); rivals = WorldMap.RivalBases(d); bosses = WorldMap.Bosses(d); allyR = WorldMap.AllyRallies(d);
            myFlags = Alliance.Joined(d) ? WorldMap.FlagsOf(d, d.allyId, true) : new List<WorldMap.Flag>();
            rivalFlags = new List<(int, string, List<WorldMap.Flag>)>();
            foreach (int id in WorldMap.Rivals(d)) rivalFlags.Add((id, Alliance.Describe(id).color, WorldMap.FlagsOf(d, id, false)));
        }
        public static void Invalidate() => cacheT = -10;
        static bool Cov(List<WorldMap.Flag> fl, int x, int y)
        {
            foreach (var f in fl) if (Mathf.Max(Mathf.Abs(f.x - x), Mathf.Abs(f.y - y)) <= (f.hq ? WorldMap.HqRadius : WorldMap.FlagRadius)) return true;
            return false;
        }

        public static void Draw(GameFlow flow, float x0, float w)
        {
            var d = D; WorldMap.Ensure(d); Refresh(d);
            float VW = Screen.width / (Screen.height / 800f);
            if (camX < 0) { camX = d.mapX; camY = d.mapY; }
            float ts = Zooms[zoom], vh = 800 - VY - PanelH;
            var view = new Rect(0, VY, VW, vh);

            // --- Harita ---
            GUI.BeginGroup(view);
            int hx = (int)(VW / 2 / ts) + 2, hy = (int)(vh / 2 / ts) + 2;
            int ax0 = Mathf.Max(0, (int)camX - hx), ax1 = Mathf.Min(WorldMap.Size - 1, (int)camX + hx);
            int ay0 = Mathf.Max(0, (int)camY - hy), ay1 = Mathf.Min(WorldMap.Size - 1, (int)camY + hy);
            Fill(new Rect(0, 0, VW, vh), new Color(.05f, .06f, .09f));
            Rect T(int x, int y) => new Rect(VW / 2 + (x - camX) * ts - ts / 2, vh / 2 + (y - camY) * ts - ts / 2, ts, ts);
            Color mineC = Alliance.Joined(d) ? ModeUi.C(Alliance.Mine(d).color) : Color.white;
            for (int x = ax0; x <= ax1; x++)
                for (int y = ay0; y <= ay1; y++)
                {
                    var r = T(x, y);
                    Fill(new Rect(r.x + .5f, r.y + .5f, r.width - 1, r.height - 1), ZoneColor(WorldMap.ZoneLevel(x, y)));
                    if (Cov(myFlags, x, y)) Fill(r, new Color(mineC.r, mineC.g, mineC.b, .28f));
                    else foreach (var rf in rivalFlags) if (Cov(rf.flags, x, y)) { var c = ModeUi.C(rf.color); Fill(r, new Color(c.r, c.g, c.b, .2f)); break; }
                    if (x % WorldMap.Zone == 0) Fill(new Rect(r.x, r.y, 1.5f, r.height), new Color(0, 0, 0, .45f));
                    if (y % WorldMap.Zone == 0) Fill(new Rect(r.x, r.y, r.width, 1.5f), new Color(0, 0, 0, .45f));
                }
            // Bayraklar
            foreach (var rf in rivalFlags) foreach (var f in rf.flags) if (In(f.x, f.y, ax0, ax1, ay0, ay1)) GUI.Label(T(f.x, f.y), $"<color={rf.color}>{(f.hq ? "♛" : "▲")}</color>", new GUIStyle(Center) { fontSize = (int)(ts * .55f) });
            foreach (var f in myFlags) if (In(f.x, f.y, ax0, ax1, ay0, ay1)) GUI.Label(T(f.x, f.y), $"<color={Alliance.Mine(d).color}><b>{(f.hq ? "♛" : "▲")}</b></color>", new GUIStyle(Center) { fontSize = (int)(ts * .6f) });
            // Zombiler
            int maxA = WorldMap.MaxAttack(d);
            foreach (var z in WorldMap.ZombiesIn(d, ax0, ay0, ax1, ay1))
            {
                var r = T(z.x, z.y); var c = z.gold ? new Color(.95f, .75f, .2f) : z.lvl <= maxA ? new Color(.45f, .62f, .38f) : new Color(.55f, .35f, .35f);
                if (z.gold) Fill(new Rect(r.x + ts * .08f, r.y + ts * .08f, ts * .84f, ts * .84f), new Color(1, .85f, .3f, .35f + .2f * Mathf.Sin(Time.time * 4)), ts * .42f);
                Fill(new Rect(r.x + ts * .15f, r.y + ts * .15f, ts * .7f, ts * .7f), c, ts * .35f);
                GUI.Label(r, $"<b>{z.lvl}</b>", new GUIStyle(Tiny) { fontSize = Mathf.Max(9, (int)(ts * .36f)) });
            }
            // Madenler
            foreach (var n in Expedition.NodesIn(d, ax0, ay0, ax1, ay1))
            {
                var r = T(n.x, n.y); var c = ModeUi.C(Expedition.KindColors[n.kind]);
                Fill(new Rect(r.x + ts * .12f, r.y + ts * .12f, ts * .76f, ts * .76f), new Color(.08f, .09f, .12f, .8f), 6);
                GUI.Label(new Rect(r.x, r.y - ts * .08f, r.width, r.height), $"<color={Expedition.KindColors[n.kind]}>{Expedition.KindIcons[n.kind]}</color>", new GUIStyle(Center) { fontSize = (int)(ts * .45f) });
                GUI.Label(new Rect(r.x, r.yMax - 13, r.width, 12), $"<b>{n.lvl}</b>", new GUIStyle(Tiny) { fontSize = 9 });
            }
            // Seferler: yol çizgisi + yürüyen birlik
            foreach (var m in Expedition.Marches(d))
            {
                var st = Expedition.StateOf(m); if (st == Expedition.State.Back) continue;
                var c = ModeUi.C(Expedition.KindColors[m.kind]);
                float len = Mathf.Sqrt((m.x - d.mapX) * (m.x - d.mapX) + (m.y - d.mapY) * (m.y - d.mapY));
                for (float k = 0; k <= len; k += .5f)
                {
                    float fx = d.mapX + (m.x - d.mapX) * k / Mathf.Max(.01f, len), fy = d.mapY + (m.y - d.mapY) * k / Mathf.Max(.01f, len);
                    var pr = T(0, 0); float px = pr.center.x + fx * ts, py = pr.center.y + fy * ts;
                    Fill(new Rect(px - 1.5f, py - 1.5f, 3, 3), new Color(c.r, c.g, c.b, .55f), 1.5f);
                }
                var (mx, my) = Expedition.Pos(d, m); var o = T(0, 0);
                float ux = o.center.x + mx * ts, uy = o.center.y + my * ts;
                Fill(new Rect(ux - 7, uy - 7, 14, 14), Color.white, 7); Fill(new Rect(ux - 5, uy - 5, 10, 10), c, 5);
                if (st == Expedition.State.Gathering) GUI.Label(new Rect(ux - 30, uy - 22, 60, 14), "<b>topluyor</b>", new GUIStyle(Tiny) { fontSize = 9 });
            }
            // Patronlar (senin bulduğun + ittifak saldırıları)
            int frame = (int)(Time.time * 2.5f);
            foreach (var b in bosses) if (In(b.x, b.y, ax0, ax1, ay0, ay1)) BossIcon(T(b.x, b.y), b, frame, ts, WorldMap.Rallying(d) && d.rallyKey == b.key);
            foreach (var b in allyR) if (In(b.x, b.y, ax0, ax1, ay0, ay1)) BossIcon(T(b.x, b.y), b, frame, ts, true);
            // Üsler
            foreach (var m in rivals) if (In(m.x, m.y, ax0, ax1, ay0, ay1)) BaseIcon(T(m.x, m.y), m.color, m.tag, false, ts);
            foreach (var m in members) if (In(m.x, m.y, ax0, ax1, ay0, ay1)) BaseIcon(T(m.x, m.y), m.color, m.tag, false, ts);
            BaseIcon(T(d.mapX, d.mapY), Alliance.Joined(d) ? Alliance.Mine(d).color : "#ffd23f", "SEN", true, ts);
            if (selX >= 0)
            {
                var r = T(selX, selY); float p = 1 + .08f * Mathf.Sin(Time.time * 6);
                var c = new Color(1, .86f, .3f, .9f); float k = 2;
                var o = new Rect(r.center.x - r.width * p / 2, r.center.y - r.height * p / 2, r.width * p, r.height * p);
                Fill(new Rect(o.x, o.y, o.width, k), c); Fill(new Rect(o.x, o.yMax - k, o.width, k), c); Fill(new Rect(o.x, o.y, k, o.height), c); Fill(new Rect(o.xMax - k, o.y, k, o.height), c);
            }
            GUI.EndGroup();

            // --- Üst satır ---
            if (GUI.Button(new Rect(x0, 48, 90, 40), "‹ Geri", UiSkin.Button)) { popup = 0; flow.Show(GameScreen.Base); return; }
            int cxI = Mathf.RoundToInt(camX), cyI = Mathf.RoundToInt(camY);
            GUI.Label(new Rect(x0 + 98, 46, w - 250, 22), "<b>Dünya</b>", Lb);
            GUI.Label(new Rect(x0 + 98, 68, w - 250, 20), $"<size=11>X:{cxI} Y:{cyI} · bölge Sv. {WorldMap.ZoneLevel(cxI, cyI)}</size>", Sm);
            int en = WorldMap.Energy(d), emax = WorldMap.EnergyMax(d);
            var er = new Rect(x0 + w - 146, 50, 146, 36);
            Fill(er, new Color(0, 0, 0, .55f), 18);
            Fill(new Rect(er.x + 4, er.y + 4, (er.width - 44) * Mathf.Clamp01(en / (float)emax), er.height - 8), ModeUi.C("#ffb02e"), 14);
            GUI.Label(new Rect(er.x, er.y, er.width - 36, er.height), $"<b>♥ {en}/{emax}</b>", Center);
            if (GUI.Button(new Rect(er.xMax - 36, er.y + 2, 32, 32), "+", new GUIStyle(UiSkin.ButtonGreen) { fontSize = 18 })) { popup = 2; SoundFx.Play("click"); }

            // --- Harita üstü düğmeler ---
            float bx = VW - 54, by = VY + 8;
            if (GUI.Button(new Rect(bx, by, 46, 40), "+", UiSkin.Button) && zoom < Zooms.Length - 1) zoom++;
            if (GUI.Button(new Rect(bx, by + 46, 46, 40), "−", UiSkin.Button) && zoom > 0) zoom--;
            if (GUI.Button(new Rect(bx, by + 92, 46, 40), "◎", UiSkin.Button)) { camX = d.mapX; camY = d.mapY; selX = d.mapX; selY = d.mapY; }
            if (GUI.Button(new Rect(bx, by + 138, 46, 40), "★", UiSkin.Button)) { popup = 1; sx = cxI.ToString(); sy = cyI.ToString(); markName = ""; }
            if (Alliance.Joined(d) && GUI.Button(new Rect(bx, by + 184, 46, 40), "♛", UiSkin.Button)) { var c = WorldMap.Center(d); camX = c.x; camY = c.y; }
            if (GUI.Button(new Rect(bx, by + 230, 46, 40), "Bul", new GUIStyle(UiSkin.Button) { fontSize = 12 })) popup = 5;
            var evr = new Rect(bx, by + 276, 46, 40);
            if (GUI.Button(evr, "İstila", new GUIStyle(Invasion.Active ? UiSkin.ButtonGold : UiSkin.Button) { fontSize = 10 })) popup = 4;
            if (Invasion.AnyMilestone(d) || Invasion.Active && Invasion.Total(d) == 0) { float pu = 1 + .15f * Mathf.Sin(Time.time * 6); Fill(new Rect(evr.xMax - 8 - 5 * pu, evr.y - 4 - 5 * pu, 12 * pu, 12 * pu), new Color(.88f, .27f, .23f), 6 * pu); }

            // --- Toplu saldırı / katılım sonucu şeridi ---
            float stripY = VY + 6;
            if (WorldMap.Rallying(d)) { RallyStrip(flow, new Rect(8, stripY, VW - 74, 58), d); stripY += 64; }
            int backN = Expedition.BackCount(d);
            if (backN > 0)
            {
                var r = new Rect(8, stripY, VW - 74, 46);
                GUI.Box(r, "", UiSkin.CardGold);
                GUI.Label(new Rect(r.x + 10, r.y, r.width - 100, r.height), $"<b>{backN} sefer döndü</b> <size=11>kaynaklar kapıda</size>", Sm);
                if (GUI.Button(new Rect(r.xMax - 84, r.y + 6, 76, r.height - 12), "TOPLA", new GUIStyle(UiSkin.ButtonGold) { fontSize = 13 }))
                {
                    var rw = Expedition.Collect(d, out int cnt); ModeUi.Grant(rw, "map_gather"); Daily.Add(d, "map_gather", cnt); Daily.Add(d, "gather", cnt);
                    GameServices.Save.Save(); SoundFx.Play("coin"); flow.ShowToast(ModeUi.RewardLine(rw).Replace("<color=#9fe8ff>", "").Replace("</color>", ""));
                }
                stripY += 52;
            }
            var jr = WorldMap.JoinResults(d);
            if (jr.Count > 0)
            {
                var r = new Rect(8, stripY, VW - 74, 46); var j = jr[0];
                GUI.Box(r, "", UiSkin.CardGold);
                GUI.Label(new Rect(r.x + 10, r.y, r.width - 100, r.height), j.win ? $"<b>Toplu saldırı kazanıldı!</b> <size=11>{WorldMap.BossName(j.lvl)}</size>" : $"<b>Toplu saldırı başarısız</b> <size=11>teselli ödülü</size>", Sm);
                if (GUI.Button(new Rect(r.xMax - 84, r.y + 6, 76, r.height - 12), "AL", new GUIStyle(UiSkin.ButtonGold) { fontSize = 14 }))
                {
                    var rw = WorldMap.ClaimJoin(d, j.key);
                    if (rw.HasValue) { ModeUi.Grant(rw.Value, "alliance"); Daily.Add(d, "map_rally"); GameServices.Save.Save(); SoundFx.Play("chest"); flow.ShowToast(ModeUi.RewardLine(rw.Value).Replace("<color=#9fe8ff>", "").Replace("</color>", "")); }
                }
            }

            // --- Alt panel ---
            var panel = new Rect(x0, 800 - PanelH + 4, w, PanelH - 12);
            GUI.Box(panel, "", UiSkin.CardDark);
            Panel(flow, panel, d);

            if (popup != 0) { Popups(flow, VW, d); return; }

            // --- Dokunma / sürükleme (düğmeler olayı aldıysa buraya gelmez) ---
            var e = Event.current;
            if (e.type == EventType.MouseDown && view.Contains(e.mousePosition)) { dragging = true; moved = 0; e.Use(); }
            else if (e.type == EventType.MouseDrag && dragging) { camX -= e.delta.x / ts; camY -= e.delta.y / ts; moved += e.delta.magnitude; e.Use(); }
            else if (e.type == EventType.MouseUp && dragging)
            {
                dragging = false;
                if (moved < 10)
                {
                    var p = e.mousePosition - new Vector2(0, VY);
                    selX = Mathf.RoundToInt(camX + (p.x - VW / 2) / ts); selY = Mathf.RoundToInt(camY + (p.y - vh / 2) / ts);
                    if (!WorldMap.InBounds(selX, selY)) selX = -1; else SoundFx.Play("click");
                }
                e.Use();
            }
            camX = Mathf.Clamp(camX, 0, WorldMap.Size - 1); camY = Mathf.Clamp(camY, 0, WorldMap.Size - 1);
        }

        static bool In(int x, int y, int ax0, int ax1, int ay0, int ay1) => x >= ax0 && x <= ax1 && y >= ay0 && y <= ay1;

        static void BaseIcon(Rect r, string color, string tag, bool me, float ts)
        {
            var c = ModeUi.C(color);
            var o = new Rect(r.x + ts * .06f, r.y + ts * .06f, ts * .88f, ts * .88f);
            if (me) Fill(new Rect(o.x - 3, o.y - 3, o.width + 6, o.height + 6), new Color(1, .86f, .3f), 8);
            Fill(o, c * new Color(.5f, .5f, .5f, 1), 6);
            Fill(new Rect(o.x + 2, o.y + 2, o.width - 4, o.height * .55f), c, 5);
            GUI.Label(o, $"<b><color=#141a28>{tag}</color></b>", new GUIStyle(Tiny) { fontSize = Mathf.Max(8, (int)(ts * (tag.Length > 3 ? .24f : .3f))) });
        }

        static void BossIcon(Rect r, WorldMap.Ent b, int frame, float ts, bool ring)
        {
            if (ring) { float p = .5f + .5f * Mathf.Sin(Time.time * 5); Fill(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), new Color(1, .3f, .25f, .25f + .3f * p), ts); }
            var sp = Art.Boss(BossArt(b.lvl), frame);
            if (sp != null) DialogBox.DrawSprite(new Rect(r.x - ts * .35f, r.y - ts * .55f, ts * 1.7f, ts * 1.7f), sp);
            else Fill(r, new Color(.8f, .2f, .2f), ts / 2);
            GUI.Label(new Rect(r.x - 10, r.yMax - 4, r.width + 20, 14), $"<b>{b.lvl}</b>", Tiny);
        }
        static int BossArt(int lvl) => Mathf.Clamp((lvl - 1) / 3, 0, BattleData.BossNames.Length - 1);

        // ---------------- Toplu saldırı şeridi ----------------
        static void RallyStrip(GameFlow flow, Rect r, SaveData d)
        {
            var b = WorldMap.BossByKey(d, d.rallyKey); if (b == null) return;
            GUI.Box(r, "", UiSkin.CardGold);
            var j = WorldMap.RallyJoiners(d); int tr = WorldMap.RallyTroops(d); float left = WorldMap.RallyLeft(d);
            GUI.Label(new Rect(r.x + 10, r.y + 4, r.width - 180, 24), $"<b>Toplu saldırı: {b.name}</b>", Sm);
            GUI.Label(new Rect(r.x + 10, r.y + 28, r.width - 180, 24), $"<size=11>{j.Count}/{WorldMap.RallyMax} üye · +{tr} asker · " + (left > 0 ? $"{(int)left / 60}:{(int)left % 60:00}" : "hazır") + "</size>", Sm);
            if (GUI.Button(new Rect(r.xMax - 168, r.y + 8, 104, r.height - 16), left > 0 ? "Hemen\nsaldır" : "SALDIR", new GUIStyle(left > 0 ? UiSkin.Button : UiSkin.ButtonRed) { fontSize = 13 }))
            { SoundFx.Play("click"); GameServices.Save.Save(); flow.PlayMode(new MapRallyMode(b, tr)); }
            if (GUI.Button(new Rect(r.xMax - 58, r.y + 8, 50, r.height - 16), "✕", new GUIStyle(UiSkin.ButtonGray) { fontSize = 14 }))
            { WorldMap.CancelRally(d); GameServices.Save.Save(); }
        }

        // ---------------- Alt panel ----------------
        static void Panel(GameFlow flow, Rect p, SaveData d)
        {
            float x = p.x + 12, y = p.y + 8, w = p.width - 24, bw = (w - 8) / 2, bh = 48, by = p.yMax - bh - 10;
            if (selX < 0)
            {
                GUI.Label(new Rect(x, y, w, 26), $"<b>Üssün: X:{d.mapX} Y:{d.mapY}</b>  <size=12>bölge Sv. {WorldMap.ZoneLevel(d.mapX, d.mapY)}</size>", Lb);
                GUI.Label(new Rect(x, y + 28, w, 60), $"Saldırabileceğin en yüksek zombi: <b>Sv. {WorldMap.MaxAttack(d)}</b>. Zombiye dokun, kes; bazen patron çıkar. " + (Alliance.Joined(d) ? (WorldMap.HomeInTerritory(d) ? "<color=#8be39d>Üssün ittifak toprağında (+%5 üretim, +%10 toplu saldırı).</color>" : "<color=#ffb02e>Üssün ittifak toprağı dışında.</color>") : "İttifaka katılırsan toplu saldırı yapabilirsin."), Sm);
                if (Alliance.Joined(d)) TeleportAllyButton(flow, new Rect(x, by, bw, bh), d);
                if (GUI.Button(new Rect(x + bw + 8, by, bw, bh), WorldMap.RandomFreeToday(d) ? "Rastgele ışınlan\n<size=11>bugün ücretsiz</size>" : "Rastgele ışınlan\n<size=11>yarın</size>", new GUIStyle(UiSkin.Button) { fontSize = 13, richText = true }))
                {
                    if (WorldMap.TeleportRandom(d)) { GameServices.Save.Save(); Invalidate(); camX = d.mapX; camY = d.mapY; SoundFx.Play("power"); flow.ShowToast($"Üssün X:{d.mapX} Y:{d.mapY} noktasına taşındı"); }
                    else flow.ShowToast("Rastgele ışınlanma günde bir kez");
                }
                return;
            }
            int sxI = selX, syI = selY;
            // Benim üssüm
            if (sxI == d.mapX && syI == d.mapY)
            {
                GUI.Label(new Rect(x, y, w, 26), $"<b>Üssün</b>  <size=12>X:{sxI} Y:{syI}</size>", Lb);
                GUI.Label(new Rect(x, y + 28, w, 40), $"<size=12>Güç {Alliance.Power(d):N0} · ittifak ışınlanması: {d.tpAlly}{(WorldMap.HasFreeTeleport(d) ? " · ilk ışınlanma ücretsiz" : "")}</size>", Sm);
                if (GUI.Button(new Rect(x, by, bw, bh), "Üsse gir", UiSkin.ButtonGold)) { flow.Show(GameScreen.Base); return; }
                if (Alliance.Joined(d)) TeleportAllyButton(flow, new Rect(x + bw + 8, by, bw, bh), d);
                return;
            }
            // Patron (senin bulduğun)
            var boss = bosses?.Find(b => b.x == sxI && b.y == syI);
            if (boss != null)
            {
                var left = System.TimeSpan.FromMilliseconds(System.Math.Max(0, boss.until - WorldMap.Clock()));
                GUI.Label(new Rect(x, y, w, 26), $"<b><color=#ff8a65>{boss.name}</color> Sv. {boss.lvl}</b>  <size=12>X:{sxI} Y:{syI} · {left.Hours}sa {left.Minutes}dk kaldı</size>", Lb);
                var bar = new Rect(x, y + 32, w, 14); Fill(bar, new Color(0, 0, 0, .55f), 7); Fill(new Rect(bar.x, bar.y, bar.width * boss.hp / 1000f, bar.height), ModeUi.C("#ff5a4d"), 7);
                GUI.Label(new Rect(x, y + 50, w, 40), $"<size=12>{(boss.mine ? "Sen buldun: devrilince +5 elmas ek ödül. " : "")}Toplu saldırı 5 dk sürer; katılan her üye savaşa asker getirir.</size>", Sm);
                if (!Alliance.Joined(d)) { GUI.Label(new Rect(x, by, w, bh), "<color=#ffb02e>Toplu saldırı için bir ittifaka katıl.</color>", Sm); return; }
                if (WorldMap.Rallying(d)) { GUI.Label(new Rect(x, by, w, bh), "Toplu saldırın sürüyor (üstteki şerit).", Sm); return; }
                if (GUI.Button(new Rect(x, by, w, bh), $"TOPLU SALDIRI BAŞLAT  <size=13>({WorldMap.CostRally} ♥)</size>", new GUIStyle(UiSkin.ButtonRed) { richText = true }))
                {
                    if (WorldMap.StartRally(d, boss.key)) { GameServices.Save.Save(); SoundFx.Play("promote"); flow.ShowToast("Toplu saldırı başladı! Üyeler katılıyor..."); }
                    else { popup = 2; flow.ShowToast("Yeterli enerji yok"); }
                }
                return;
            }
            // İttifak üyesinin toplu saldırısı
            var ar = allyR?.Find(b => b.x == sxI && b.y == syI);
            if (ar != null)
            {
                var left = System.TimeSpan.FromMilliseconds(System.Math.Max(0, ar.until - WorldMap.Clock()));
                GUI.Label(new Rect(x, y, w, 26), $"<b><color=#ff8a65>{ar.name}</color> Sv. {ar.lvl}</b>  <size=12>X:{sxI} Y:{syI}</size>", Lb);
                GUI.Label(new Rect(x, y + 28, w, 50), $"<b>{ar.tag}</b> toplu saldırı başlattı. " + (left.TotalSeconds > 0 ? $"Katılmak için {left.Minutes}dk {left.Seconds}sn." : "Süre doldu.") + " Katılırsan sonuç ve ödül süre bitince gelir.", Sm);
                bool joined = WorldMap.HasJoined(d, ar.key);
                GUI.enabled = WorldMap.CanJoin(d, ar);
                if (GUI.Button(new Rect(x, by, w, bh), joined ? "Katıldın — sonucu bekle" : $"KATIL  <size=13>({WorldMap.CostJoin} ♥)</size>", new GUIStyle(UiSkin.ButtonGold) { richText = true }))
                {
                    if (WorldMap.Join(d, ar)) { GameServices.Save.Save(); SoundFx.Play("promote"); flow.ShowToast("Toplu saldırıya katıldın!"); }
                    else { popup = 2; flow.ShowToast("Yeterli enerji yok"); }
                }
                GUI.enabled = true;
                return;
            }
            // Sefer (bu madende askerin var)
            var mh = Expedition.At(d, sxI, syI);
            if (mh != null)
            {
                var st = Expedition.StateOf(mh); int sl = Expedition.SecondsLeft(mh);
                string sn = st == Expedition.State.Outbound ? "yolda" : st == Expedition.State.Gathering ? "topluyor" : "dönüyor";
                GUI.Label(new Rect(x, y, w, 26), $"<b><color={Expedition.KindColors[mh.kind]}>{Expedition.KindNames[mh.kind]} madeni</color> Sv. {mh.lvl}</b>  <size=12>X:{sxI} Y:{syI}</size>", Lb);
                GUI.Label(new Rect(x, y + 28, w, 50), $"<size=12>Seferin {sn} · eve dönüşe {sl / 3600}sa {sl / 60 % 60}dk {sl % 60}sn\nGetireceği: {mh.amount:N0} {Expedition.KindNames[mh.kind].ToLowerInvariant()}</size>", Sm);
                GUI.enabled = st == Expedition.State.Outbound || st == Expedition.State.Gathering;
                if (GUI.Button(new Rect(x, by, w, bh), "Geri çağır  <size=12>(o ana kadar toplananla döner)</size>", new GUIStyle(UiSkin.ButtonGray) { richText = true }))
                { Expedition.Recall(d, mh); GameServices.Save.Save(); SoundFx.Play("click"); }
                GUI.enabled = true;
                return;
            }
            // Maden
            var node = Expedition.NodeAt(d, sxI, syI);
            if (node != null)
            {
                int tr = Expedition.TravelSec(d, node.x, node.y), gs = Expedition.GatherSec(d, node), am = Expedition.Amount(d, node.lvl);
                bool terr = WorldMap.InMyTerritory(d, node.x, node.y);
                GUI.Label(new Rect(x, y, w, 26), $"<b><color={Expedition.KindColors[node.kind]}>{Expedition.KindNames[node.kind]} madeni</color> Sv. {node.lvl}</b>  <size=12>X:{sxI} Y:{syI}</size>", Lb);
                GUI.Label(new Rect(x, y + 28, w, 60), $"<size=12>Kapasite <b>{am:N0}</b> · yol {tr / 60}dk {tr % 60}sn · toplama {gs / 60}dk{(terr ? " <color=#8be39d>(ittifak toprağı: %20 hızlı)</color>" : "")}\nSeferler: {Expedition.Active(d)}/{Expedition.MaxMarches(d)} · maden gün sonunda yenilenir</size>", Sm);
                if (GUI.Button(new Rect(x, by, w, bh), "SEFER GÖNDER", UiSkin.ButtonGreen))
                {
                    string err = Expedition.Send(d, node);
                    if (err == null) { GameServices.Save.Save(); Invalidate(); SoundFx.Play("board"); flow.ShowToast($"Sefer yola çıktı: {(2 * tr + gs) / 60} dk sonra döner"); }
                    else flow.ShowToast(err);
                }
                return;
            }
            // Zombi
            var z = WorldMap.ZombieAt(d, sxI, syI);
            if (z != null)
            {
                int maxA = WorldMap.MaxAttack(d); var rw = WorldMap.ZombieReward(z.lvl);
                GUI.Label(new Rect(x, y, w, 26), $"<b>{z.name}</b> Sv. {z.lvl}  <size=12>X:{sxI} Y:{syI}</size>", Lb);
                GUI.Label(new Rect(x, y + 28, w, 50), z.gold ? $"<size=12>Ödül: {ModeUi.RewardLine(rw)} <color=#ffd23f>+{Invasion.ZombieMedals(z.lvl)} madalya</color>\n{Invasion.GoldBossOneIn}'de 1 ihtimalle altın patron çıkar.</size>" : $"<size=12>Ödül: {ModeUi.RewardLine(rw)}\nKesince %{WorldMap.BossChance} ihtimalle yakında patron ortaya çıkar.</size>", Sm);
                if (z.lvl > maxA) { GUI.Label(new Rect(x, by, w, bh), $"<color=#ffb02e>Çok güçlü. Şu an en çok Sv. {maxA} zombiye saldırabilirsin (bölüm geçtikçe artar).</color>", Sm); return; }
                if (GUI.Button(new Rect(x, by, w, bh), $"SALDIR  <size=13>({WorldMap.CostZombie} ♥)</size>", new GUIStyle(UiSkin.ButtonRed) { richText = true }))
                {
                    if (WorldMap.UseEnergy(d, WorldMap.CostZombie)) { GameServices.Save.Save(); SoundFx.Play("click"); flow.PlayMode(new MapZombieMode(z)); }
                    else { popup = 2; flow.ShowToast("Yeterli enerji yok"); }
                }
                return;
            }
            // Üs (üye ya da rakip)
            var mb = members?.Find(m => m.x == sxI && m.y == syI) ?? rivals?.Find(m => m.x == sxI && m.y == syI);
            if (mb != null)
            {
                bool ally = mb.kind == WorldMap.Kind.Member;
                GUI.Label(new Rect(x, y, w, 26), $"<b><color={mb.color}>[{mb.tag}]</color> {mb.name}</b>  <size=12>X:{sxI} Y:{syI}</size>", Lb);
                GUI.Label(new Rect(x, y + 28, w, 50), ally ? "<size=12>İttifak üyen. Yanına taşınmak için boş bir kareye dokunup ışınlan.</size>" : "<size=12>Rakip ittifak üssü. Üslere saldırı (PvP) gerçek oyuncularla gelecek.</size>", Sm);
                return;
            }
            // Boş kare
            bool mineT = Alliance.Joined(d) && Cov(myFlags, sxI, syI); int rival = 0;
            foreach (var rf in rivalFlags) if (Cov(rf.flags, sxI, syI)) { rival = rf.id; break; }
            var ownFlag = d.allyOwn ? myFlags.Find(f => !f.hq && f.x == sxI && f.y == syI) : null;
            GUI.Label(new Rect(x, y, w, 26), $"<b>X:{sxI} Y:{syI}</b>  <size=12>bölge Sv. {WorldMap.ZoneLevel(sxI, syI)}</size>", Lb);
            string where = mineT ? "<color=#8be39d>İttifak toprağın</color>" : rival != 0 ? $"<color=#ff8a65>[{Alliance.Describe(rival).tag}] toprağı</color>" : "Sahipsiz arazi";
            GUI.Label(new Rect(x, y + 28, w, 22), $"<size=12>{where}</size>", Sm);
            float tw = (w - 16) / 3;
            bool free = WorldMap.IsFree(d, sxI, syI, false);
            GUI.enabled = free;
            if (GUI.Button(new Rect(x, by, tw, bh), WorldMap.HasFreeTeleport(d) ? "Işınlan\n<size=11>ücretsiz</size>" : $"Işınlan\n<size=11>{WorldMap.TeleportGems} elmas</size>", new GUIStyle(UiSkin.Button) { fontSize = 13, richText = true }))
            {
                if (WorldMap.HasFreeTeleport(d)) { if (WorldMap.TeleportTo(d, sxI, syI, false)) Moved(flow, d); }
                else popup = 3;
            }
            GUI.enabled = true;
            if (ownFlag != null)
            {
                if (GUI.Button(new Rect(x + tw + 8, by, tw, bh), "Bayrağı\nkaldır", new GUIStyle(UiSkin.ButtonGray) { fontSize = 13 }))
                { WorldMap.RemoveFlag(d, sxI, syI); GameServices.Save.Save(); Invalidate(); }
            }
            else if (d.allyOwn)
            {
                string err = WorldMap.CanFlag(d, sxI, syI); int cost = WorldMap.FlagCost(d);
                if (GUI.Button(new Rect(x + tw + 8, by, tw, bh), $"Bayrak dik\n<size=11>{UiSkin.Short(cost)} altın</size>", new GUIStyle(UiSkin.ButtonGreen) { fontSize = 13, richText = true }))
                {
                    if (err != null) flow.ShowToast(err);
                    else if (Wl.Spend(Currency.Gold, cost, "alliance_flag")) { WorldMap.PlaceFlag(d, sxI, syI); GameServices.Save.Save(); Invalidate(); SoundFx.Play("promote"); flow.ShowToast($"Bayrak dikildi ({d.allyFlags.Count}/{WorldMap.MaxFlags(d)})"); }
                    else flow.ShowToast("Yeterli altın yok");
                }
            }
            else GUI.Label(new Rect(x + tw + 8, by, tw, bh), "<size=11>Bayrağı ittifak lideri diker</size>", Center);
            if (GUI.Button(new Rect(x + 2 * (tw + 8), by, tw, bh), "Yer imi", new GUIStyle(UiSkin.Button) { fontSize = 13 }))
            {
                if (WorldMap.AddMark(d, "", sxI, syI)) { GameServices.Save.Save(); flow.ShowToast("Yer imine eklendi"); } else flow.ShowToast($"En çok {WorldMap.MaxMarks} yer imi");
            }
        }

        static void TeleportAllyButton(GameFlow flow, Rect r, SaveData d)
        {
            bool can = WorldMap.HasFreeTeleport(d) || d.tpAlly > 0;
            string sub = WorldMap.HasFreeTeleport(d) ? "ücretsiz" : d.tpAlly > 0 ? $"{d.tpAlly} eşya" : "İttifak Mağazası";
            if (GUI.Button(r, $"İttifaka ışınlan\n<size=11>{sub}</size>", new GUIStyle(can ? UiSkin.ButtonGold : UiSkin.ButtonGray) { fontSize = 13, richText = true }))
            {
                if (!can) { flow.ShowToast("İttifak ışınlanması İttifak Mağazası'nda (100 katkı)"); return; }
                if (WorldMap.TeleportToAlliance(d)) Moved(flow, d); else flow.ShowToast("İttifak toprağında boş yer yok");
            }
        }
        static void Moved(GameFlow flow, SaveData d)
        {
            GameServices.Save.Save(); Invalidate(); camX = d.mapX; camY = d.mapY; selX = d.mapX; selY = d.mapY; SoundFx.Play("power");
            flow.ShowToast($"Üssün X:{d.mapX} Y:{d.mapY} noktasına taşındı" + (WorldMap.HomeInTerritory(d) ? " (ittifak toprağı)" : ""));
        }

        // ---------------- Açılır pencereler ----------------
        static void Popups(GameFlow flow, float VW, SaveData d)
        {
            float pw = Mathf.Min(420, VW - 16), px = VW / 2 - pw / 2, ph = popup == 1 ? 520 : popup == 2 ? 300 : popup == 4 ? 660 : popup == 5 ? 560 : 230, py = 400 - ph / 2;
            Fill(new Rect(0, 0, VW, 800), new Color(0, 0, 0, .55f));
            var box = new Rect(px, py, pw, ph);
            GUI.Box(box, "", UiSkin.CardGold);
            float x = px + 16, w = pw - 32, y = py + 14;
            var fs = new GUIStyle(GUI.skin.textField) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            if (popup == 1)
            {
                GUI.Label(new Rect(x, y, w, 26), "<b>Koordinata git</b>", Lb); y += 32;
                GUI.Label(new Rect(x, y + 8, 24, 30), "X", Lb); sx = GUI.TextField(new Rect(x + 24, y, 90, 44), sx, 3, fs);
                GUI.Label(new Rect(x + 128, y + 8, 24, 30), "Y", Lb); sy = GUI.TextField(new Rect(x + 152, y, 90, 44), sy, 3, fs);
                if (GUI.Button(new Rect(x + w - 110, y, 110, 44), "Git", UiSkin.ButtonGold) && int.TryParse(sx, out int gx) && int.TryParse(sy, out int gy))
                { camX = Mathf.Clamp(gx, 0, WorldMap.Size - 1); camY = Mathf.Clamp(gy, 0, WorldMap.Size - 1); selX = (int)camX; selY = (int)camY; popup = 0; }
                y += 58;
                GUI.Label(new Rect(x, y, w, 24), $"<b>Yer imleri</b> <size=11>({d.mapMarks.Count}/{WorldMap.MaxMarks})</size>", Lb); y += 28;
                var marks = WorldMap.Marks(d);
                for (int i = 0; i < marks.Count && y < py + ph - 120; i++)
                {
                    var m = marks[i];
                    if (GUI.Button(new Rect(x, y, w - 52, 36), $"{m.name}  <size=11>X:{m.x} Y:{m.y}</size>", new GUIStyle(UiSkin.Button) { fontSize = 13, richText = true }))
                    { camX = m.x; camY = m.y; selX = m.x; selY = m.y; popup = 0; }
                    if (GUI.Button(new Rect(x + w - 46, y, 46, 36), "✕", new GUIStyle(UiSkin.ButtonGray) { fontSize = 13 })) { WorldMap.RemoveMark(d, i); GameServices.Save.Save(); break; }
                    y += 40;
                }
                float ny = py + ph - 112;
                markName = GUI.TextField(new Rect(x, ny, w - 130, 44), markName, 14, new GUIStyle(fs) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 4, 4) });
                if (GUI.Button(new Rect(x + w - 124, ny, 124, 44), "Burayı kaydet", new GUIStyle(UiSkin.ButtonGreen) { fontSize = 13 }))
                { if (WorldMap.AddMark(d, markName, Mathf.RoundToInt(camX), Mathf.RoundToInt(camY))) { GameServices.Save.Save(); markName = ""; } }
            }
            else if (popup == 2)
            {
                GUI.Label(new Rect(x, y, w, 26), $"<b>Enerji: {WorldMap.Energy(d)}/{WorldMap.EnergyMax(d)}</b>", Lb); y += 28;
                int nx = WorldMap.NextEnergyIn(d);
                GUI.Label(new Rect(x, y, w, 44), $"<size=12>5 dakikada 1 dolar{(nx > 0 ? $" · sonraki {nx / 60}:{nx % 60:00}" : "")}. Zombi {WorldMap.CostZombie}, toplu saldırı {WorldMap.CostRally}, katılım {WorldMap.CostJoin}.</size>", Sm); y += 50;
                int ads = WorldMap.AdsLeft(d);
                GUI.enabled = ads > 0;
                if (GUI.Button(new Rect(x, y, w, 52), $"Reklam izle: +{WorldMap.AdEnergy} ♥  <size=12>({ads}/{WorldMap.AdPerDay})</size>", new GUIStyle(UiSkin.ButtonGreen) { richText = true }))
                    Shop.WatchAd(AdPlacement.PowerBoost, () => { WorldMap.AdWatched(d); GameServices.Save.Save(); flow.ShowToast($"+{WorldMap.AdEnergy} enerji"); });
                GUI.enabled = true; y += 60;
                if (GUI.Button(new Rect(x, y, w, 52), $"{WorldMap.GemEnergyCost} elmas: +{WorldMap.GemEnergy} ♥", UiSkin.ButtonGold))
                {
                    if (Wl.Spend(Currency.Diamonds, WorldMap.GemEnergyCost, "map_energy")) { WorldMap.AddEnergy(d, WorldMap.GemEnergy); GameServices.Save.Save(); SoundFx.Play("power"); popup = 0; }
                    else flow.ShowToast("Yeterli elmas yok");
                }
            }
            else if (popup == 3)
            {
                GUI.Label(new Rect(x, y, w, 60), $"<b>X:{selX} Y:{selY}</b> noktasına ışınlanmak <b>{WorldMap.TeleportGems} elmas</b>. Onaylıyor musun?", Lb); y += 80;
                if (GUI.Button(new Rect(x, y, w, 52), $"Işınlan ({WorldMap.TeleportGems} elmas)", UiSkin.ButtonGold))
                {
                    if (!WorldMap.IsFree(d, selX, selY, false)) flow.ShowToast("Bu kare dolu");
                    else if (Wl.Spend(Currency.Diamonds, WorldMap.TeleportGems, "map_teleport") && WorldMap.TeleportTo(d, selX, selY, true)) Moved(flow, d);
                    else flow.ShowToast("Yeterli elmas yok");
                    popup = 0;
                }
            }
            else if (popup == 4) EventPopup(flow, d, x, y, w, py + ph);
            else if (popup == 5) FinderPopup(d, x, y, w, py + ph);
            if (GUI.Button(new Rect(px + pw - 46, py + 8, 38, 34), "✕", new GUIStyle(UiSkin.ButtonGray) { fontSize = 14 })) popup = 0;
            // pencere dışına dokunma kapatır, alttaki haritaya geçmez
            if (GUI.Button(new Rect(0, 0, VW, 800), "", GUIStyle.none)) popup = 0;
        }

        public static void ShowEvent() => popup = 4;
        public static void ShowFinder() => popup = 5;
        static readonly System.Random rnd = new System.Random();

        static void EventPopup(GameFlow flow, SaveData d, float x, float y, float w, float yMax)
        {
            GUI.Label(new Rect(x, y, w - 50, 26), "<b>Zombi İstilası</b>", Lb); y += 28;
            string when = Invasion.Active ? $"<color=#8be39d>Sürüyor</color> · bitişe {(int)Invasion.LeftActive.TotalDays}g {Invasion.LeftActive.Hours}sa" : Invasion.ShopOpen ? $"Bitti · mağaza {Invasion.ShopEnd:dd.MM} tarihine kadar açık" : $"Sonraki: {Invasion.NextStart:dd.MM ddd} (cuma–pazar)";
            GUI.Label(new Rect(x, y, w, 22), $"<size=12>{when}</size>", Sm); y += 22;
            GUI.Label(new Rect(x, y, w, 40), "<size=11>Altın zombi kes, altın patronu devir, toplu saldırılara katıl: madalya topla.</size>", Sm); y += 40;
            GUI.Label(new Rect(x, y, w, 24), $"<b>Madalyan: <color=#ffd23f>{Invasion.Medals(d)}</color></b>  <size=11>bu istilada toplam {Invasion.Total(d)}</size>", Lb); y += 30;
            float cw = (w - 18) / 4;
            for (int i = 0; i < Invasion.Milestones.Length; i++)
            {
                var r = new Rect(x + i * (cw + 6), y, cw, 86);
                bool ready = Invasion.MilestoneReady(d, i), got = Invasion.MilestoneClaimed(d, i);
                GUI.Box(r, "", ready ? UiSkin.CardGold : UiSkin.Card);
                var rw = Invasion.MilestoneReward(d, i);
                string extra = i == 1 ? "+hız" : i == 2 ? "+parça" : i == 3 ? "+ışınl." : "";
                GUI.Label(new Rect(r.x, r.y + 2, r.width, 20), $"<b>{Invasion.Milestones[i]}</b>", ModeUi.Center);
                GUI.Label(new Rect(r.x + 2, r.y + 22, r.width - 4, 34), $"<size=10>{UiSkin.Short(rw.gold)} altın\n{extra}{(rw.gems > 0 ? $" <color=#9fe8ff>{rw.gems}♦</color>" : "")}</size>", ModeUi.Small);
                if (got) GUI.Label(new Rect(r.x, r.yMax - 24, r.width, 20), "<size=11><color=#8be39d>Alındı</color></size>", ModeUi.Small);
                else if (ready && GUI.Button(new Rect(r.x + 4, r.yMax - 28, r.width - 8, 24), "AL", new GUIStyle(UiSkin.ButtonGold) { fontSize = 12 }))
                { string ex = Invasion.ClaimMilestone(d, i); ModeUi.Grant(rw, "event"); GameServices.Save.Save(); SoundFx.Play("chest"); flow.ShowToast(ModeUi.RewardLine(rw).Replace("<color=#9fe8ff>", "").Replace("</color>", "") + (string.IsNullOrEmpty(ex) ? "" : "  " + ex)); }
            }
            y += 94;
            GUI.Label(new Rect(x, y, w, 24), $"<b>İstila Mağazası</b> <size=11>{(Invasion.ShopOpen ? "madalyayla" : "istila sırasında açılır")}</size>", Lb); y += 28;
            for (int i = 0; i < Invasion.Shop.Length && y < yMax - 50; i++)
            {
                var it = Invasion.Shop[i]; var r = new Rect(x, y, w, 50);
                GUI.Box(r, "", UiSkin.Card);
                GUI.Label(new Rect(r.x + 10, r.y, r.width - 140, r.height), $"<b>{it.name}</b> <size=11>{Invasion.Bought(d, i)}/{it.limit}</size>", Sm);
                GUI.enabled = Invasion.CanBuy(d, i);
                if (GUI.Button(new Rect(r.xMax - 124, r.y + 6, 116, r.height - 12), Invasion.Bought(d, i) >= it.limit ? "Tükendi" : $"{it.price} madalya", new GUIStyle(UiSkin.ButtonGold) { fontSize = 13 }))
                { var s = Invasion.Buy(d, i, rnd); if (s != null) { GameServices.Save.Save(); SoundFx.Play("chest"); flow.ShowToast(s); } }
                GUI.enabled = true;
                y += 56;
            }
        }

        static void FinderPopup(SaveData d, float x, float y, float w, float yMax)
        {
            GUI.Label(new Rect(x, y, w - 50, 26), "<b>Patron bulucu</b>", Lb); y += 30;
            var list = new List<(WorldMap.Ent e, float dist)>();
            foreach (var b in WorldMap.Bosses(d)) list.Add((b, Mathf.Sqrt((b.x - d.mapX) * (b.x - d.mapX) + (b.y - d.mapY) * (b.y - d.mapY))));
            foreach (var b in WorldMap.AllyRallies(d)) if (WorldMap.Clock() < b.until) list.Add((b, Mathf.Sqrt((b.x - d.mapX) * (b.x - d.mapX) + (b.y - d.mapY) * (b.y - d.mapY))));
            list.Sort((a, b) => a.dist.CompareTo(b.dist));
            if (list.Count == 0) { GUI.Label(new Rect(x, y, w, 80), "Şu an haritada patron yok. Zombi kestikçe patron ortaya çıkar; ittifak üyelerin de toplu saldırı başlatır.", Sm); return; }
            foreach (var (e, dist) in list)
            {
                if (y > yMax - 60) break;
                var r = new Rect(x, y, w, 54);
                GUI.Box(r, "", e.gold ? UiSkin.CardGold : UiSkin.Card);
                string who = e.kind == WorldMap.Kind.AllyBoss ? $"{e.tag} saldırıyor · katıl" : e.mine ? $"senin buldun · can %{e.hp / 10}" : $"can %{e.hp / 10}";
                GUI.Label(new Rect(r.x + 10, r.y + 2, r.width - 100, r.height - 4), $"<b>{e.name}</b> Sv. {e.lvl}  <size=11>X:{e.x} Y:{e.y} · {dist:0} kare\n{who}</size>", Sm);
                if (GUI.Button(new Rect(r.xMax - 84, r.y + 8, 76, r.height - 16), "Git", new GUIStyle(UiSkin.ButtonGold) { fontSize = 14 }))
                { camX = e.x; camY = e.y; selX = e.x; selY = e.y; popup = 0; }
                y += 60;
            }
        }

        /// <summary>Üs ekranı düğmesinde kırmızı nokta için.</summary>
        public static bool Todo(SaveData d) => WorldMap.AnyTodo(d);
    }

    // =====================================================================
    /// <summary>Harita zombisi: koşu atlanır, doğrudan son düşman grubuyla 45 sn savaş. Kazanınca zombi haritadan kalkar.</summary>
    public class MapZombieMode : IBattleMode
    {
        static SaveData D => GameServices.Save.Data;
        readonly WorldMap.Ent z; bool won; LevelReward reward; WorldMap.Ent boss;
        public MapZombieMode(WorldMap.Ent z) { this.z = z; }
        public string Id => "map_zombie";
        public string Title => z.name;
        public string Intro => "SÜRÜYÜ DAĞIT!";
        public int Level => WorldMap.CampaignLevel(z.lvl);
        public float HardMul => 1;
        public float TimeLimit => 45;
        public void Configure(BattleMods m) { }
        public void Setup(BattleSim s) { s.SkipToFinal(1f); s.noFatigue = true; }
        public void Tick(BattleSim s, float dt) { }
        public bool Paused => false;
        public bool DrawOverlay(BattleView v, float VW) => false;
        public string Hud(BattleSim s) { float left = Mathf.Max(0, TimeLimit - s.t); return $"<color={(left < 10 ? "#ff8a80" : "#ffffff")}>{left:0} sn</color>   {z.name} Sv. {z.lvl}"; }
        public void OnEnd(BattleSim s)
        {
            var d = D; won = s.state == BattleState.Won;
            if (won) { reward = WorldMap.KillZombie(d, z, out boss); ModeUi.Grant(reward, "map"); Daily.Add(d, "map_zombie"); WorldMapScreen.Invalidate(); }
            GameServices.Save.Save();
        }
        public void DrawResult(BattleView v, float VW)
        {
            float pw = Mathf.Min(380, VW - 20), px = VW / 2 - pw / 2, py = 220;
            GUI.Box(new Rect(px, py, pw, 300), "", won ? UiSkin.CardGold : UiSkin.Card);
            GUI.Label(new Rect(px, py + 12, pw, 40), won ? "Sürü dağıtıldı!" : "Sürü kaçtı", ModeUi.CenterBig);
            string t = won ? ModeUi.RewardLine(reward) + (boss != null ? $"\n\n<color=#ff8a65><b>{boss.name} (Sv. {boss.lvl}) ortaya çıktı!</b></color>\nX:{boss.x} Y:{boss.y} · ittifakınla toplu saldırı başlat." : "") : "Süre doldu. Biraz daha güçlenip tekrar dene.";
            GUI.Label(new Rect(px + 12, py + 58, pw - 24, 130), t, ModeUi.Small);
            float by = py + 200, bw = (pw - 50) / 2;
            if (boss != null)
            {
                if (GUI.Button(new Rect(px + 20, by, pw - 40, 50), "Patrona git", UiSkin.ButtonRed)) { v.GoMenu(); WorldMapScreen.Open(GameFlow.I, boss.x, boss.y); }
                return;
            }
            if (GUI.Button(new Rect(px + 20, by, bw, 50), "Haritaya dön", UiSkin.ButtonGold)) { v.GoMenu(); WorldMapScreen.Open(GameFlow.I, z.x, z.y); }
            if (GUI.Button(new Rect(px + 30 + bw, by, bw, 50), "Üsse dön", UiSkin.Button)) v.GoMenu();
        }
    }

    /// <summary>Harita patronuna toplu saldırı: katılan üyelerin askerleri orduya eklenir (ordu çarpanı), 60 sn.
    /// Savaşta indirilen can patronun kalan canından düşer; patron devrilince herkes büyük ödül alır.</summary>
    public class MapRallyMode : IBattleMode
    {
        static SaveData D => GameServices.Save.Data;
        readonly WorldMap.Ent b; readonly int troops; float total; bool killed; LevelReward reward;
        public MapRallyMode(WorldMap.Ent b, int troops) { this.b = b; this.troops = troops; }
        public string Id => "map_rally";
        public string Title => b.name;
        public string Intro => "TOPLU SALDIRI!";
        public int Level => WorldMap.CampaignLevel(b.lvl);
        public float HardMul => 1;
        public float TimeLimit => 60;
        public void Configure(BattleMods m) { }
        public void Setup(BattleSim s)
        {
            int bi = Mathf.Clamp((b.lvl - 1) / 3, 0, BattleData.BossNames.Length - 1);
            var F = s.L.fin;
            if (!F.boss) F.hp *= Balance.BossHp * Balance.BossEase(s.lv);
            F.boss = true; F.bossIndex = bi; F.name = b.name; F.color = BattleData.BossColors[bi];
            F.sc = 3.6f + s.lv / 100f * .8f; F.typeId = null;
            F.hp = Mathf.Ceil(F.hp * 1.3f * Mathf.Max(.1f, b.hp / 1000f));
            s.SkipToFinal(1f + troops / 40f);   // katılanların askerleri orduyu büyütür
            s.noFatigue = true;
        }
        public void Tick(BattleSim s, float dt) { }
        public bool Paused => false;
        public bool DrawOverlay(BattleView v, float VW) => false;
        public string Hud(BattleSim s) { float left = Mathf.Max(0, TimeLimit - s.t); return $"<color={(left < 10 ? "#ff8a80" : "#ffffff")}>{left:0} sn</color>   +{troops} asker"; }
        public void OnEnd(BattleSim s)
        {
            var d = D;
            float frac = s.state == BattleState.Won ? 1 : Modes.HuntFrac(s);
            total = frac * b.hp / 1000f;
            reward = WorldMap.RallyResult(d, total, out killed);
            ModeUi.Grant(reward, "alliance"); Daily.Add(d, "map_rally"); WorldMapScreen.Invalidate();
            GameServices.Save.Save();
        }
        public void DrawResult(BattleView v, float VW)
        {
            float pw = Mathf.Min(380, VW - 20), px = VW / 2 - pw / 2, py = 220;
            GUI.Box(new Rect(px, py, pw, 300), "", killed ? UiSkin.CardGold : UiSkin.Card);
            GUI.Label(new Rect(px, py + 12, pw, 40), killed ? $"{b.name} devrildi!" : "Toplu saldırı bitti", ModeUi.CenterBig);
            var nb = WorldMap.BossByKey(D, b.key);
            string t = $"Patronun canının <b>%{total * 100:0}</b> kadarını indirdin.\n" + ModeUi.RewardLine(reward) + (killed ? "\nİttifak üyeleri de ödül aldı." : nb != null ? $"\nKalan can: %{nb.hp / 10}. Yeni toplu saldırıyla bitir." : "");
            GUI.Label(new Rect(px + 12, py + 58, pw - 24, 130), t, ModeUi.Small);
            float by = py + 200, bw = (pw - 50) / 2;
            if (GUI.Button(new Rect(px + 20, by, bw, 50), "Haritaya dön", UiSkin.ButtonGold)) { v.GoMenu(); WorldMapScreen.Open(GameFlow.I, b.x, b.y); }
            if (GUI.Button(new Rect(px + 30 + bw, by, bw, 50), "Üsse dön", UiSkin.Button)) v.GoMenu();
        }
    }
}
