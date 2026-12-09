using System.Collections.Generic;
using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>İttifak bölgesi ekranı (2. aşama): yalnızca kendi ittifakının üsleri, ortada karargâh. Günde 3 kez İttifak Canavarı çıkar
    /// (hasar tablosu, paylı ganimet); bölgeye dağılmış değerli madenleri bekçi sürüler korur (önce yen, sonra sefer gönder).
    /// Çim, ağaç, kaya, yollar ve binalar sprite olarak çizilir; sürükleyerek gezilir, +/− ile yakınlaşır.</summary>
    public static class WorldMapScreen
    {
        static SaveData D => GameServices.Save.Data;
        static Wallet Wl => GameServices.Wallet;
        const float ZMin = 30, ZMax = 74;
        static float tsF = 46, pinch0;   // kare boyu (yakınlık): +/− düğmeleri ve iki parmakla sıkıştırma
        static bool Close => tsF >= 40;
        static float camX = -1, camY;
        static int selX = -1, selY = -1;
        static bool dragging; static float moved;
        static int popup; // 2 enerji, 4 istila, 6 hasar tablosu
        const float VY = 96, PanelH = 196;

        static GUIStyle sm, lb, tiny, center, plate;
        static GUIStyle Sm => sm ??= new GUIStyle(UiSkin.Small) { richText = true, wordWrap = true, fontSize = Access.Fs(13) };
        static GUIStyle Lb => lb ??= new GUIStyle(UiSkin.Label) { richText = true, wordWrap = true };
        static GUIStyle Tiny => tiny ??= new GUIStyle(UiSkin.Small) { richText = true, alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(10), normal = { textColor = Color.white } };
        static GUIStyle Center => center ??= new GUIStyle(UiSkin.Small) { richText = true, alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(12), normal = { textColor = Color.white } };
        static GUIStyle Plate => plate ??= new GUIStyle(UiSkin.Small) { richText = true, alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(11), fontStyle = FontStyle.Bold, normal = { textColor = Color.white }, clipping = TextClipping.Overflow };

        /// <summary>Haritayı açar; x,y verilirse oraya odaklanır ve o kareyi seçer.</summary>
        public static void Open(GameFlow flow, int x = -1, int y = -1)
        {
            var d = D; WorldMap.Ensure(d);
            if (x < 0) { x = d.mapX; y = d.mapY; selX = -1; } else { selX = x; selY = y; }
            camX = x; camY = y; popup = 0; Invalidate();
            flow.Show(GameScreen.WorldMap);
        }

        // ---------------- Görseller ----------------
        static Texture2D grass, deco, trees, plaza, dirt, shadow, ringT, vig;
        static Rect[] decoUv, treeUv;
        static Texture2D Tex(string n, bool repeat = false)
        {
            var t = Resources.Load<Texture2D>("Art/" + n);
            if (t != null) { t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; }
            return t;
        }
        static void LoadArt()
        {
            if (grass != null) return;
            grass = Tex("map_grass", true); deco = Tex("map_deco"); trees = Tex("map_trees"); plaza = Tex("map_plaza");
            dirt = Tex("map_dirt"); shadow = Tex("map_shadow"); ringT = Tex("map_ring"); vig = Tex("map_vignette");
            decoUv = new Rect[8]; for (int i = 0; i < 8; i++) decoUv[i] = new Rect(i / 8f, 0, 1 / 8f, 1);
            treeUv = new Rect[6]; for (int i = 0; i < 6; i++) treeUv[i] = new Rect(i / 6f, 0, 1 / 6f, 1);
        }

        static void Fill(Rect r, Color c, float rad = 0) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, rad);
        static void Tint(Texture t, Rect r, Color c) { if (t == null) return; var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, t); GUI.color = o; }
        /// <summary>Sprite'ı ayak noktasından çizer (pivot hesaba katılır). w: ekran genişliği.</summary>
        static void Spr(Sprite sp, float cx, float footY, float w, Color c)
        {
            if (sp == null) return;
            var tex = sp.texture; var tr = sp.textureRect;
            float h = w * tr.height / tr.width, pv = sp.pivot.y / sp.rect.height;
            var r = new Rect(cx - w / 2, footY - h * (1 - pv), w, h);
            var o = GUI.color; GUI.color = c;
            GUI.DrawTextureWithTexCoords(r, tex, new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height));
            GUI.color = o;
        }
        /// <summary>Atlas hücresini ayak noktasından çizer; foot: hücre yüksekliğinde ayağın alttan oranı.</summary>
        static void Cell(Texture2D t, Rect uv, float aspect, float cx, float footY, float w, float foot)
        {
            if (t == null) return;
            float h = w * aspect;
            GUI.DrawTextureWithTexCoords(new Rect(cx - w / 2, footY - h * (1 - foot), w, h), t, uv);
        }
        static void Shadow(float cx, float cy, float w) { if (shadow != null) Tint(shadow, new Rect(cx - w / 2, cy - w * .17f, w, w * .34f), new Color(1, 1, 1, .55f)); }
        static void NamePlate(float cx, float y, string text, Color border)
        {
            var size = Plate.CalcSize(new GUIContent(text));
            var r = new Rect(cx - size.x / 2 - 7, y, size.x + 14, 18);
            Fill(r, new Color(.06f, .08f, .12f, .78f), 9);
            Fill(new Rect(r.x + 3, r.yMax - 3, r.width - 6, 2), border, 1);
            GUI.Label(r, text, Plate);
        }
        static void Badge(float cx, float cy, string text, Color c, float s = 20)
        {
            var r = new Rect(cx - s / 2, cy - s / 2, s, s);
            Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(.05f, .06f, .09f, .9f), s);
            Fill(r, c, s / 2);
            GUI.Label(r, $"<b>{text}</b>", new GUIStyle(Tiny) { fontSize = Mathf.Max(9, (int)(s * .5f)) });
        }
        static void Bar(Rect r, float f, Color c)
        {
            Fill(new Rect(r.x - 1.5f, r.y - 1.5f, r.width + 3, r.height + 3), new Color(.05f, .06f, .09f, .9f), r.height);
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(f), r.height), c, r.height / 2);
        }

        // ---------------- Önbellek (saniyede bir) ----------------
        static float cacheT = -10; static List<WorldMap.Ent> members = new List<WorldMap.Ent>();
        static WorldMap.Monster monster; static List<Expedition.Node> nodes = new List<Expedition.Node>();
        static readonly HashSet<int> reserved = new HashSet<int>();
        static readonly List<Vector2> road = new List<Vector2>();
        static string roadKey;
        static int Key(int x, int y) => x * 128 + y;
        static void Refresh(SaveData d)
        {
            if (Time.unscaledTime - cacheT < 1f) return;
            cacheT = Time.unscaledTime;
            members = WorldMap.MemberBases(d); monster = WorldMap.CurrentMonster(d);
            nodes = Expedition.NodesIn(d, 0, 0, WorldMap.Size - 1, WorldMap.Size - 1);
            string rk = $"{d.allyId}_{d.mapX}_{d.mapY}_{members.Count}";
            if (rk == roadKey && reserved.Count > 0) { ReserveDynamic(); return; }
            roadKey = rk; road.Clear(); reserved.Clear();
            bool joined = Alliance.Joined(d);
            var bases = new List<Vector2>(); foreach (var m in members) bases.Add(new Vector2(m.x, m.y));
            bases.Add(new Vector2(d.mapX, d.mapY));
            if (joined)
            {
                for (int x = -3; x <= 3; x++) for (int y = -3; y <= 3; y++) reserved.Add(Key(WorldMap.Mid + x, WorldMap.Mid + y));
                foreach (var b in bases)   // karargâhtan her üsse toprak yol (hafif kıvrımlı)
                {
                    Vector2 a = new Vector2(WorldMap.Mid, WorldMap.Mid); float len = Vector2.Distance(a, b);
                    var n = new Vector2(-(b.y - a.y), b.x - a.x).normalized; float bend = ((int)(b.x * 7 + b.y * 13) % 5 - 2) * .35f;
                    for (float t = 2.6f / Mathf.Max(1, len); t <= 1; t += .3f / Mathf.Max(1, len))
                    {
                        var p = Vector2.Lerp(a, b, t) + n * Mathf.Sin(t * Mathf.PI) * bend;
                        road.Add(p); reserved.Add(Key(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y)));
                    }
                }
            }
            foreach (var b in bases) for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) reserved.Add(Key((int)b.x + x, (int)b.y + y));
            ReserveDynamic();
        }
        static readonly HashSet<int> dyn = new HashSet<int>();
        static void ReserveDynamic()
        {
            dyn.Clear();
            foreach (var n in nodes) for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) dyn.Add(Key(n.x + x, n.y + y));
            foreach (var m in Expedition.Marches(D)) for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) dyn.Add(Key(m.x + x, m.y + y));
            if (monster != null) for (int x = -2; x <= 2; x++) for (int y = -2; y <= 1; y++) dyn.Add(Key(monster.x + x, monster.y + y));
        }
        public static void Invalidate() { cacheT = -10; roadKey = null; }
        static bool Taken(int x, int y) => reserved.Contains(Key(x, y)) || dyn.Contains(Key(x, y));

        // ---------------- Çizim sırası (y'ye göre) ----------------
        enum K : byte { Tree, Deco, Hq, Member, Me, Node, March, Monster, OutTree }
        struct Item { public float y; public K k; public int a; public float px, py; }
        static readonly List<Item> items = new List<Item>(512);
        static readonly System.Comparison<Item> byY = (p, q) => p.y.CompareTo(q.y);

        public static void Draw(GameFlow flow, float x0, float w)
        {
            var d = D; WorldMap.Ensure(d); LoadArt(); Refresh(d);
            float VW = Screen.width / (Screen.height / 800f);
            if (camX < 0) { camX = d.mapX; camY = d.mapY; }
            // iki parmak: yakınlaştır/uzaklaştır (sürükleme durur)
            if (Input.touchCount >= 2)
            {
                var t0 = Input.GetTouch(0); var t1 = Input.GetTouch(1); float dd = Vector2.Distance(t0.position, t1.position);
                if (pinch0 > 0 && t0.phase != TouchPhase.Began && t1.phase != TouchPhase.Began) tsF = Mathf.Clamp(tsF * dd / pinch0, ZMin, ZMax);
                pinch0 = dd; dragging = false; moved = 99;
            }
            else pinch0 = 0;
            float ts = tsF, vh = 800 - VY - PanelH;
            var view = new Rect(0, VY, VW, vh);

            GUI.BeginGroup(view);
            if (Event.current.type == EventType.Repaint) DrawWorld(d, VW, vh, ts);
            GUI.EndGroup();

            // --- Üst satır ---
            Fill(new Rect(0, 40, VW, VY - 40), new Color(.06f, .08f, .12f, .92f));
            if (GUI.Button(new Rect(x0, 48, 90, 40), Dil.T("‹ Geri"), UiSkin.Button)) { popup = 0; flow.Show(GameScreen.Base); return; }
            bool joined = Alliance.Joined(d);
            var info = joined ? Alliance.Mine(d) : null;
            GUI.Label(new Rect(x0 + 98, 46, w - 250, 22), joined ? Dil.F("<b><color={0}>[{1}]</color> İttifak Bölgesi</b>", info.color, info.tag) : Dil.T("<b>Bölgen</b>"), Lb);
            GUI.Label(new Rect(x0 + 98, 68, w - 250, 20), Dil.F("<size=11>X:{0} Y:{1} · yeni madenler {2}sa {3}dk</size>", Mathf.RoundToInt(camX), Mathf.RoundToInt(camY), Expedition.RefreshIn / 3600, Expedition.RefreshIn / 60 % 60), Sm);
            int en = WorldMap.Energy(d), emax = WorldMap.EnergyMax(d);
            var er = new Rect(x0 + w - 146, 50, 146, 36);
            Fill(er, new Color(0, 0, 0, .55f), 18);
            Fill(new Rect(er.x + 4, er.y + 4, (er.width - 44) * Mathf.Clamp01(en / (float)emax), er.height - 8), ModeUi.C("#ffb02e"), 14);
            var eic = UiSkin.Icon("energy"); if (eic != null) GUI.DrawTexture(new Rect(er.x + 2, er.y + 2, 32, 32), eic);
            GUI.Label(new Rect(er.x + 20, er.y, er.width - 56, er.height), $"<b>{en}/{emax}</b>", Center);
            if (GUI.Button(new Rect(er.xMax - 36, er.y + 2, 32, 32), "+", new GUIStyle(UiSkin.ButtonGreen) { fontSize = Access.Fs(18) })) { popup = 2; SoundFx.Play("click"); }

            // --- Sağ sütun ---
            float bx = VW - 54, by = VY + 8;
            if (GUI.Button(new Rect(bx, by, 46, 40), "+", UiSkin.Button)) tsF = Mathf.Min(ZMax, tsF * 1.3f);
            if (GUI.Button(new Rect(bx, by + 46, 46, 40), "−", UiSkin.Button)) tsF = Mathf.Max(ZMin, tsF / 1.3f);
            if (GUI.Button(new Rect(bx, by + 92, 46, 40), "◎", UiSkin.Button)) { camX = d.mapX; camY = d.mapY; selX = d.mapX; selY = d.mapY; }
            if (joined && GUI.Button(new Rect(bx, by + 138, 46, 40), "♛", UiSkin.Button)) { camX = WorldMap.Mid; camY = WorldMap.Mid; selX = WorldMap.Mid; selY = WorldMap.Mid; }
            var evr = new Rect(bx, by + 184, 46, 40);
            if (GUI.Button(evr, Dil.T("İstila"), new GUIStyle(Invasion.Active ? UiSkin.ButtonGold : UiSkin.Button) { fontSize = Access.Fs(10) })) popup = 4;
            if (Invasion.AnyMilestone(d) || Invasion.Active && Invasion.Total(d) == 0) { float pu = 1 + .15f * Mathf.Sin(Time.time * 6); Fill(new Rect(evr.xMax - 8 - 5 * pu, evr.y - 4 - 5 * pu, 12 * pu, 12 * pu), new Color(.88f, .27f, .23f), 6 * pu); }

            // --- Şeritler ---
            float stripY = VY + 6, sw = VW - 74;
            if (joined) { MonsterStrip(new Rect(8, stripY, sw, 46), d); stripY += 52; }
            var ended = WorldMap.Ended(d);
            if (ended.Count > 0)
            {
                var r = new Rect(8, stripY, sw, 46); var em = WorldMap.MonsterOf(d, ended[0]);
                GUI.Box(r, "", UiSkin.CardGold);
                GUI.Label(new Rect(r.x + 10, r.y, r.width - 100, r.height), Dil.F("<b>Ganimet hazır</b> <size=11>{0} · hasarın {1:N0}</size>", em?.name, WorldMap.MyDmg(d, ended[0])), Sm);
                if (GUI.Button(new Rect(r.xMax - 84, r.y + 6, 76, r.height - 12), "AL", new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(14) }))
                {
                    var rw = WorldMap.Claim(d, ended[0], out float share, out bool killed, out int rank);
                    if (rw.HasValue)
                    {
                        ModeUi.Grant(rw.Value, "alliance"); GameServices.Save.Save(); SoundFx.Play("chest");
                        flow.ShowToast((killed ? Dil.F("Canavar devrildi! Pay %{0:0}, {1}. sıra: ", share * 100, rank) : Dil.T("Canavar kaçtı, teselli: ")) + ModeUi.RewardLine(rw.Value).Replace("<color=#9fe8ff>", "").Replace("</color>", ""));
                    }
                }
                stripY += 52;
            }
            int backN = Expedition.BackCount(d);
            if (backN > 0)
            {
                var r = new Rect(8, stripY, sw, 46);
                GUI.Box(r, "", UiSkin.CardGold);
                GUI.Label(new Rect(r.x + 10, r.y, r.width - 100, r.height), Dil.F("<b>{0} sefer döndü</b> <size=11>kaynaklar kapıda</size>", backN), Sm);
                if (GUI.Button(new Rect(r.xMax - 84, r.y + 6, 76, r.height - 12), Dil.T("TOPLA"), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(13) }))
                {
                    var rw = Expedition.Collect(d, out int cnt); ModeUi.Grant(rw, "map_gather"); Daily.Add(d, "map_gather", cnt); Daily.Add(d, "gather", cnt);
                    GameServices.Save.Save(); SoundFx.Play("coin"); Invalidate(); flow.ShowToast(ModeUi.RewardLine(rw).Replace("<color=#9fe8ff>", "").Replace("</color>", ""));
                }
            }

            // --- Alt panel ---
            var panel = new Rect(x0, 800 - PanelH + 4, w, PanelH - 12);
            GUI.Box(panel, "", UiSkin.CardDark);
            Panel(flow, panel, d);

            if (popup != 0) { Popups(flow, VW, d); return; }

            // --- Dokunma / sürükleme ---
            var e = Event.current;
            if (e.type == EventType.MouseDown && view.Contains(e.mousePosition)) { dragging = true; moved = 0; e.Use(); }
            else if (e.type == EventType.MouseDrag && dragging && Input.touchCount < 2) { camX -= e.delta.x / ts; camY -= e.delta.y / ts; moved += e.delta.magnitude; e.Use(); }
            else if (e.type == EventType.MouseUp && dragging)
            {
                dragging = false;
                if (moved < 12)
                {
                    var p = e.mousePosition - new Vector2(0, VY);
                    // dokunulan yer bir binanın gövdesindeyse o binayı seç (sprite kareden yukarı taşar)
                    float fx = camX + (p.x - VW / 2) / ts, fy = camY + (p.y - vh / 2) / ts;
                    Pick(d, fx, fy);
                    SoundFx.Play("click");
                }
                e.Use();
            }
            camX = Mathf.Clamp(camX, 0, WorldMap.Size - 1); camY = Mathf.Clamp(camY, 0, WorldMap.Size - 1);
        }

        /// <summary>Dokunulan noktaya en yakın varlığı seçer (binalar karenin üstüne taştığı için biraz yukarısı da sayılır).</summary>
        static void Pick(SaveData d, float fx, float fy)
        {
            float best = 1.1f; int bx = Mathf.RoundToInt(fx), byy = Mathf.RoundToInt(fy);
            void Try(int x, int y, float reach, float up)
            {
                float dx = fx - x, dy = fy - y; if (dy < 0) dy = Mathf.Max(0, -dy - up); // yukarı doğru gövde payı
                float dd = Mathf.Sqrt(dx * dx + dy * dy) / reach;
                if (dd < best) { best = dd; bx = x; byy = y; }
            }
            if (Alliance.Joined(d)) Try(WorldMap.Mid, WorldMap.Mid, 2f, 1.5f);
            if (monster != null) Try(monster.x, monster.y, 1.4f, 1.5f);
            foreach (var n in nodes) Try(n.x, n.y, .9f, .7f);
            foreach (var m in members) Try(m.x, m.y, .9f, .8f);
            Try(d.mapX, d.mapY, 1f, .9f);
            selX = bx; selY = byy;
            if (!WorldMap.InBounds(selX, selY)) selX = -1;
        }

        // ---------------- Dünya çizimi ----------------
        static void DrawWorld(SaveData d, float VW, float vh, float ts)
        {
            float ox = VW / 2 - camX * ts, oy = vh / 2 - camY * ts;   // kare (x,y) merkezi: ox + x*ts, oy + y*ts
            // Çim: tek çağrıda döşenir (bir doku 4×4 kare)
            if (grass != null)
            {
                float k = 4 * ts;
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, VW, vh), grass, new Rect(-ox / k, oy / k - vh / k, VW / k, vh / k));
            }
            else Fill(new Rect(0, 0, VW, vh), new Color(.33f, .52f, .24f));

            bool joined = Alliance.Joined(d);
            Color ac = joined ? ModeUi.C(Alliance.Mine(d).color) : Color.white;
            // İttifak toprağı: hafif renk + kesik çizgi sınır
            if (joined)
            {
                float R = WorldMap.HqRadius + .5f;
                var tr = new Rect(ox + (WorldMap.Mid - R) * ts, oy + (WorldMap.Mid - R) * ts, 2 * R * ts, 2 * R * ts);
                Fill(tr, new Color(ac.r, ac.g, ac.b, .09f));
                Dashed(tr, new Color(ac.r, ac.g, ac.b, .85f), ts);
            }
            // Yollar
            if (dirt != null)
            {
                var c = new Color(1, 1, 1, .85f);
                foreach (var p in road)
                {
                    float px = ox + p.x * ts, py = oy + p.y * ts;
                    if (px < -ts || py < -ts || px > VW + ts || py > vh + ts) continue;
                    Tint(dirt, new Rect(px - ts * .55f, py - ts * .42f, ts * 1.1f, ts * .84f), c);
                }
            }
            // Karargâh meydanı
            if (joined && plaza != null)
            {
                float s = ts * 6.2f, cx = ox + WorldMap.Mid * ts, cy = oy + WorldMap.Mid * ts;
                GUI.DrawTexture(new Rect(cx - s / 2, cy - s * .36f, s, s * .72f), plaza);
            }
            // Seçim halkası (yerde)
            if (selX >= 0 && ringT != null)
            {
                float p = 1 + .07f * Mathf.Sin(Time.time * 6), s = ts * 1.5f * p;
                float cx = ox + selX * ts, cy = oy + selY * ts;
                Tint(ringT, new Rect(cx - s / 2, cy - s * .3f, s, s * .6f), new Color(1, .86f, .3f, .95f));
            }
            // Seferlerin yolu (noktalı)
            foreach (var m in Expedition.Marches(d))
            {
                var st = Expedition.StateOf(m); if (st == Expedition.State.Back) continue;
                var c = ModeUi.C(Expedition.KindColors[m.kind]);
                float len = Mathf.Sqrt((m.x - d.mapX) * (m.x - d.mapX) + (m.y - d.mapY) * (m.y - d.mapY)), off = (Time.time * 1.5f) % .5f;
                for (float k = off; k <= len; k += .5f)
                {
                    float f = k / Mathf.Max(.01f, len), px = ox + (d.mapX + (m.x - d.mapX) * f) * ts, py = oy + (d.mapY + (m.y - d.mapY) * f) * ts;
                    Fill(new Rect(px - 2.5f, py - 2.5f, 5, 5), new Color(c.r, c.g, c.b, .9f), 2.5f);
                }
            }

            // --- y'ye göre sıralı sprite'lar ---
            items.Clear();
            int hx = (int)(VW / 2 / ts) + 3, hy = (int)(vh / 2 / ts) + 4;
            int x0 = (int)camX - hx, x1 = (int)camX + hx, y0 = (int)camY - hy, y1 = (int)camY + hy + 2;
            int seed = WorldMap.Seed(d);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    bool outside = x < 0 || y < 0 || x >= WorldMap.Size || y >= WorldMap.Size;
                    int h = WorldMap.H(seed, x + 1000, y + 1000, 99);
                    if (outside)
                    {
                        if (h % 100 < 80) items.Add(new Item { y = y + (h % 7) / 10f, k = K.OutTree, a = h, px = x + ((h >> 8) % 60 - 30) / 100f, py = y + ((h >> 4) % 40 - 20) / 100f });
                        continue;
                    }
                    if (Taken(x, y)) continue;
                    bool forest = WorldMap.H(seed, (x + 1000) >> 2, (y + 1000) >> 2, 5) % 100 < 34 && Cheb(x, y) > WorldMap.HqRadius - 1;
                    int pr = h % 100;
                    if (pr < (forest ? 58 : 5)) items.Add(new Item { y = y + .2f, k = K.Tree, a = h, px = x + ((h >> 8) % 50 - 25) / 100f, py = y + ((h >> 4) % 30 - 15) / 100f });
                    else if (pr > 92) items.Add(new Item { y = y, k = K.Deco, a = h, px = x + ((h >> 8) % 40 - 20) / 100f, py = y });
                }
            if (joined) items.Add(new Item { y = WorldMap.Mid + .3f, k = K.Hq, px = WorldMap.Mid, py = WorldMap.Mid });
            for (int i = 0; i < members.Count; i++) items.Add(new Item { y = members[i].y, k = K.Member, a = i, px = members[i].x, py = members[i].y });
            items.Add(new Item { y = d.mapY + .01f, k = K.Me, px = d.mapX, py = d.mapY });
            for (int i = 0; i < nodes.Count; i++) items.Add(new Item { y = nodes[i].y, k = K.Node, a = i, px = nodes[i].x, py = nodes[i].y });
            var marches = Expedition.Marches(d);
            for (int i = 0; i < marches.Count; i++)
            {
                if (Expedition.StateOf(marches[i]) == Expedition.State.Back) continue;
                var (mx, my) = Expedition.Pos(d, marches[i]);
                items.Add(new Item { y = my + .05f, k = K.March, a = i, px = mx, py = my });
            }
            if (monster != null && (WorldMap.Alive(d, monster) || WorldMap.MyDmg(d, monster.key) > 0)) items.Add(new Item { y = monster.y + .1f, k = K.Monster, px = monster.x, py = monster.y });
            items.Sort(byY);

            int frame = (int)(Time.time * 2.5f);
            foreach (var it in items)
            {
                float cx = ox + it.px * ts, fy = oy + it.py * ts + ts * .35f;
                if (cx < -ts * 3 || cx > VW + ts * 3 || fy < -ts || fy > vh + ts * 4) continue;
                switch (it.k)
                {
                    case K.Tree: case K.OutTree:
                        {
                            int ti = it.a % 100 < 40 ? 2 + (it.a >> 3) % 2 : (it.a >> 3) % 6;
                            float s = ts * (1.15f + ((it.a >> 6) % 30) / 100f);
                            if (trees != null) Cell(trees, treeUv[ti], 1.5f, cx, fy, s, 26f / 192f);
                            break;
                        }
                    case K.Deco:
                        if (deco != null) Cell(deco, decoUv[(it.a >> 5) % 8], 1f, cx, fy, ts * .78f, 28f / 128f);
                        break;
                    case K.Hq:
                        {
                            Shadow(cx, fy, ts * 3.6f);
                            Spr(Art.Building(BuildingKind.Headquarters, 9), cx, fy, ts * 3.9f, Color.white);
                            var inf = Alliance.Mine(d);
                            NamePlate(cx, fy + 4, $"<color={inf.color}>[{inf.tag}]</color> {inf.name}", ac);
                            break;
                        }
                    case K.Member:
                        {
                            var m = members[it.a]; int tier = m.lvl == 2 ? 4 : 1 + WorldMap.Hs(m.name) % 3;
                            Shadow(cx, fy, ts * 1.8f);
                            Spr(Art.Building(BuildingKind.Headquarters, tier * 2), cx, fy, ts * 2.0f, Color.white);
                            Fill(new Rect(cx + ts * .45f, fy - ts * 1.55f, 3, ts * .7f), new Color(.25f, .2f, .15f));      // bayrak direği
                            Fill(new Rect(cx + ts * .45f + 3, fy - ts * 1.55f, ts * .38f, ts * .24f), ac, 2);             // ittifak rengi bayrak
                            if (Close) NamePlate(cx, fy + 2, (m.lvl == 2 ? "♛ " : m.lvl == 1 ? "★ " : "") + m.name, ac);
                            break;
                        }
                    case K.Me:
                        {
                            float p = .5f + .5f * Mathf.Sin(Time.time * 3);
                            if (ringT != null) Tint(ringT, new Rect(cx - ts * 1.2f, fy - ts * .62f, ts * 2.4f, ts * 1.0f), new Color(1, .82f, .25f, .5f + .35f * p));
                            Shadow(cx, fy, ts * 1.9f);
                            int L = Mathf.Max(1, Progress.Level(d, BuildingKind.Headquarters));
                            Spr(Art.Building(BuildingKind.Headquarters, L), cx, fy, ts * 2.3f, Color.white);
                            NamePlate(cx, fy + 2, Dil.T("<color=#ffd23f>SEN</color>"), new Color(1, .82f, .25f));
                            break;
                        }
                    case K.Node: DrawNode(d, nodes[it.a], cx, fy, ts, frame); break;
                    case K.March:
                        {
                            var m = marches[it.a]; var st = Expedition.StateOf(m);
                            for (int s = 0; s < 3; s++)
                            {
                                float sx = cx + (s - 1) * ts * .28f, sy = fy - ts * .3f + (s == 1 ? -ts * .12f : 0) + Mathf.Abs(Mathf.Sin(Time.time * 8 + s)) * -3;
                                Spr(Art.Soldier(s), sx, sy, ts * 1.2f, Color.white);
                            }
                            if (st == Expedition.State.Gathering)
                            {
                                float f = 1 - Expedition.SecondsLeft(m) / (float)(m.gather + m.travel);
                                Bar(new Rect(cx - ts * .6f, fy - ts * 1.25f, ts * 1.2f, 6), Mathf.Clamp01(f), ModeUi.C(Expedition.KindColors[m.kind]));
                            }
                            break;
                        }
                    case K.Monster: DrawMonster(d, cx, fy, ts, frame); break;
                }
            }
            if (vig != null) Tint(vig, new Rect(0, 0, VW, vh), Color.white);
        }

        static int Cheb(int x, int y) => WorldMap.Cheb(x, y, WorldMap.Mid, WorldMap.Mid);
        static void Dashed(Rect r, Color c, float ts)
        {
            float seg = ts * .5f, k = 3;
            for (float x = r.x; x < r.xMax; x += seg * 2) { float wd = Mathf.Min(seg, r.xMax - x); Fill(new Rect(x, r.y, wd, k), c, 1); Fill(new Rect(x, r.yMax - k, wd, k), c, 1); }
            for (float y = r.y; y < r.yMax; y += seg * 2) { float ht = Mathf.Min(seg, r.yMax - y); Fill(new Rect(r.x, y, k, ht), c, 1); Fill(new Rect(r.xMax - k, y, k, ht), c, 1); }
        }

        static BuildingKind NodeBld(int kind) => kind == 0 ? BuildingKind.Mine : kind == 1 ? BuildingKind.Quarry : BuildingKind.Farm;
        static void DrawNode(SaveData d, Expedition.Node n, float cx, float fy, float ts, int frame)
        {
            bool cleared = Expedition.Cleared(d, n);
            Shadow(cx, fy, ts * 1.5f);
            Spr(Art.Building(NodeBld(n.kind), Mathf.Clamp(n.lvl * 2 + 3, 1, 20)), cx, fy - ts * .1f, ts * 1.9f, Color.white);
            var kc = ModeUi.C(Expedition.KindColors[n.kind]);
            if (!cleared)
            {
                // bekçi sürü: 3 zombi madenin önünde
                bool gold = Invasion.Active; var tint = gold ? new Color(1f, .85f, .35f) : Color.white;
                string[] types = { "walker", "runner", "brute" };
                for (int s = 0; s < 3; s++)
                {
                    float sx = cx + (s - 1) * ts * .5f, sy = fy + ts * .28f + (s == 1 ? ts * .14f : 0);
                    Spr(Art.Enemy(0, types[(n.lvl + s) % 3], frame + s), sx, sy, ts * 1.7f, tint);
                }
                Badge(cx + ts * .7f, fy - ts * 1.1f, Expedition.GuardLevel(d, n).ToString(), gold ? new Color(.95f, .7f, .15f) : new Color(.85f, .22f, .2f), Mathf.Max(18, ts * .5f));
            }
            else Badge(cx + ts * .7f, fy - ts * 1.1f, "✓", new Color(.25f, .7f, .35f), Mathf.Max(18, ts * .5f));
            if (Close) NamePlate(cx, fy + ts * .55f, Dil.F("<color={0}>{1}</color> Sv.{2}", Expedition.KindColors[n.kind], Expedition.KindNames[n.kind], n.lvl), kc);
        }

        static int BossArt(int lvl) => Mathf.Clamp((lvl - 1) / 3, 0, BattleData.BossNames.Length - 1);
        static void DrawMonster(SaveData d, float cx, float fy, float ts, int frame)
        {
            var m = monster; bool alive = WorldMap.Alive(d, m);
            float p = .5f + .5f * Mathf.Sin(Time.time * 4);
            if (alive && ringT != null) Tint(ringT, new Rect(cx - ts * 1.8f, fy - ts * .8f, ts * 3.6f, ts * 1.5f), m.gold ? new Color(1, .8f, .2f, .45f + .3f * p) : new Color(1, .25f, .2f, .4f + .3f * p));
            Shadow(cx, fy, ts * 2.4f);
            Spr(Art.Boss(BossArt(m.lvl), alive ? frame : 0), cx, fy, ts * 3.4f, alive ? (m.gold ? new Color(1, .88f, .45f) : Color.white) : new Color(.45f, .45f, .5f, .7f));
            float hpF = WorldMap.HpFrac(d, m);
            Bar(new Rect(cx - ts * 1.1f, fy - ts * 3.1f, ts * 2.2f, 8), hpF, m.gold ? ModeUi.C("#ffd23f") : ModeUi.C("#ff5a4d"));
            NamePlate(cx, fy - ts * 3.1f - 22, Dil.F("{0} Sv.{1}", m.name, m.lvl), m.gold ? new Color(1, .8f, .2f) : new Color(1, .35f, .3f));
            if (!alive) GUI.Label(new Rect(cx - 60, fy - ts * 1.5f, 120, 20), Dil.T("<b>DEVRİLDİ</b>"), new GUIStyle(Center) { fontSize = Access.Fs(14) });
        }

        // ---------------- Canavar şeridi ----------------
        static void MonsterStrip(Rect r, SaveData d)
        {
            var m = monster;
            GUI.Box(r, "", m != null && WorldMap.Alive(d, m) ? UiSkin.CardGold : UiSkin.Card);
            if (m != null && WorldMap.Alive(d, m))
            {
                var left = System.TimeSpan.FromMilliseconds(System.Math.Max(0, m.end - WorldMap.Clock()));
                GUI.Label(new Rect(r.x + 10, r.y, r.width - 100, r.height), Dil.F("<b>{0}</b> <size=11>can %{1:0} · {2}sa {3}dk · vuruşun {4}/{5}</size>", m.name, WorldMap.HpFrac(d, m) * 100, left.Hours, left.Minutes, WorldMap.MyHits(d, m.key), WorldMap.MonsterHits), Sm);
                if (GUI.Button(new Rect(r.xMax - 84, r.y + 6, 76, r.height - 12), Dil.T("Git"), new GUIStyle(UiSkin.ButtonRed) { fontSize = Access.Fs(14) }))
                { camX = m.x; camY = m.y; selX = m.x; selY = m.y; }
            }
            else
            {
                var nx = WorldMap.NextMonster(WorldMap.LocalNow);
                GUI.Label(new Rect(r.x + 10, r.y, r.width - 20, r.height), Dil.F("<b>İttifak canavarı</b> <size=11>sonraki: {0} {1:HH:mm} · her gün 13:00, 19:00, 22:00</size>", (nx.Date == WorldMap.LocalNow.Date ? Dil.T("bugün") : Dil.T("yarın")), nx), Sm);
            }
        }

        // ---------------- Alt panel ----------------
        static void Panel(GameFlow flow, Rect p, SaveData d)
        {
            float x = p.x + 12, y = p.y + 8, w = p.width - 24, bw = (w - 8) / 2, bh = 48, by = p.yMax - bh - 10;
            bool joined = Alliance.Joined(d);
            if (selX < 0)
            {
                GUI.Label(new Rect(x, y, w, 26), joined ? Dil.T("<b>İttifak bölgen</b>") : Dil.T("<b>Bölgen</b>"), Lb);
                GUI.Label(new Rect(x, y + 28, w, 80), (joined ? Dil.T("Ortada karargâh, çevrede üyelerin. Günde 3 kez canavar çıkar: herkes vurur, ganimet hasar payına göre bölünür. ") : Dil.T("İttifaka katılınca üyelerin ve ittifak canavarı burada görünür. ")) +
                    Dil.F("Madenlere dokun: önce bekçiyi yen ({0} enerji), sonra sefer gönder. Seferler: {1}/{2}.", WorldMap.CostZombie, Expedition.Active(d), Expedition.MaxMarches(d)), Sm);
                var near = Nearest(d);
                if (near != null && GUI.Button(new Rect(x, by, bw, bh), Dil.T("En yakın maden"), UiSkin.ButtonGreen)) { camX = near.x; camY = near.y; selX = near.x; selY = near.y; }
                if (GUI.Button(new Rect(x + bw + 8, by, bw, bh), Dil.T("Üsse gir"), UiSkin.ButtonGold)) flow.Show(GameScreen.Base);
                return;
            }
            int sx = selX, sy = selY;
            // Canavar
            if (monster != null && WorldMap.Cheb(sx, sy, monster.x, monster.y) <= 1 && (WorldMap.Alive(d, monster) || WorldMap.MyDmg(d, monster.key) > 0)) { MonsterPanel(flow, p, d); return; }
            // Karargâh
            if (joined && Cheb(sx, sy) <= 1)
            {
                var inf = Alliance.Mine(d);
                GUI.Label(new Rect(x, y, w, 26), Dil.F("<b><color={0}>[{1}]</color> {2}</b>  <size=12>Karargâh · Sv. {3}</size>", inf.color, inf.tag, inf.name, Alliance.Level(d)), Lb);
                GUI.Label(new Rect(x, y + 28, w, 60), Dil.F("<size=12>{0} üye. Toprağımız karargâhın {1} kare çevresi: içindeki üsler +%5 üretir, madenleri %20 hızlı toplanır.</size>", inf.members, WorldMap.HqRadius), Sm);
                if (GUI.Button(new Rect(x, by, w, bh), Dil.T("İttifak ekranı"), UiSkin.ButtonGold)) flow.Route("alliance");
                return;
            }
            // Benim üssüm
            if (sx == d.mapX && sy == d.mapY)
            {
                GUI.Label(new Rect(x, y, w, 26), Dil.F("<b>Üssün</b>  <size=12>X:{0} Y:{1} · güç {2:N0}</size>", sx, sy, Alliance.Power(d)), Lb);
                GUI.Label(new Rect(x, y + 28, w, 50), joined ? (WorldMap.HomeInTerritory(d) ? Dil.T("<size=12><color=#8be39d>İttifak toprağındasın: +%5 üretim.</color> Toprakta boş bir kareye dokunup üssünü ücretsiz taşıyabilirsin.</size>") : Dil.T("<size=12><color=#ffb02e>Toprak dışındasın.</color> Toprakta boş bir kareye dokun, ücretsiz taşın.</size>")) : Dil.T("<size=12>Boş bir kareye dokunup üssünü taşıyabilirsin.</size>"), Sm);
                if (GUI.Button(new Rect(x, by, w, bh), Dil.T("Üsse gir"), UiSkin.ButtonGold)) flow.Show(GameScreen.Base);
                return;
            }
            // Sefer
            var mh = Expedition.At(d, sx, sy);
            if (mh != null)
            {
                var st = Expedition.StateOf(mh); int sl = Expedition.SecondsLeft(mh);
                string sn = st == Expedition.State.Outbound ? Dil.T("yolda") : st == Expedition.State.Gathering ? Dil.T("topluyor") : Dil.T("dönüyor");
                GUI.Label(new Rect(x, y, w, 26), Dil.F("<b><color={0}>{1} madeni</color> Sv. {2}</b>  <size=12>X:{3} Y:{4}</size>", Expedition.KindColors[mh.kind], Expedition.KindNames[mh.kind], mh.lvl, sx, sy), Lb);
                GUI.Label(new Rect(x, y + 28, w, 50), Dil.F("<size=12>Seferin {0} · eve dönüşe {1}sa {2}dk {3}sn\nGetireceği: {4:N0} {5}</size>", sn, sl / 3600, sl / 60 % 60, sl % 60, mh.amount, Expedition.KindNames[mh.kind].ToLowerInvariant()), Sm);
                GUI.enabled = st == Expedition.State.Outbound || st == Expedition.State.Gathering;
                if (GUI.Button(new Rect(x, by, w, bh), Dil.T("Geri çağır  <size=12>(o ana kadar toplananla döner)</size>"), new GUIStyle(UiSkin.ButtonGray) { richText = true }))
                { Expedition.Recall(d, mh); GameServices.Save.Save(); SoundFx.Play("click"); }
                GUI.enabled = true;
                return;
            }
            // Maden
            var node = Expedition.NodeAt(d, sx, sy);
            if (node != null)
            {
                int tr = Expedition.TravelSec(d, node.x, node.y), gs = Expedition.GatherSec(d, node), am = Expedition.Amount(d, node.lvl);
                bool terr = WorldMap.InMyTerritory(d, node.x, node.y);
                GUI.Label(new Rect(x, y, w, 26), Dil.F("<b><color={0}>{1} madeni</color> Sv. {2}</b>  <size=12>kapasite {3:N0}</size>", Expedition.KindColors[node.kind], Expedition.KindNames[node.kind], node.lvl, am), Lb);
                if (!Expedition.Cleared(d, node))
                {
                    int gl = Expedition.GuardLevel(d, node); var rw = WorldMap.ZombieReward(gl);
                    GUI.Label(new Rect(x, y + 28, w, 60), Dil.F("<size=12>Bekçi: <b>{0} Sv. {1}</b>. Yenersen {2}{3} ve maden açılır.\nYol {4}dk {5}sn · toplama {6}dk{7}</size>", Expedition.GuardName(d, node), gl, ModeUi.RewardLine(rw), (Invasion.Active ? Dil.F(" <color=#ffd23f>+{0} madalya</color>", Invasion.ZombieMedals(gl)) : ""), tr / 60, tr % 60, gs / 60, (terr ? Dil.T(" (toprak: %20 hızlı)") : "")), Sm);
                    if (GUI.Button(new Rect(x, by, w, bh), Dil.F("BEKÇİYE SALDIR  <size=13>({0} enerji)</size>", WorldMap.CostZombie), new GUIStyle(UiSkin.ButtonRed) { richText = true }))
                    {
                        string err = Expedition.StartGuard(d, node);
                        if (err == null) { GameServices.Save.Save(); SoundFx.Play("click"); flow.PlayMode(new MapZombieMode(node)); }
                        else { if (err.Contains("enerji") || err.Contains("energy")) popup = 2; flow.ShowToast(err); }
                    }
                    return;
                }
                GUI.Label(new Rect(x, y + 28, w, 60), Dil.F("<size=12><color=#8be39d>Bekçi yenildi, maden açık.</color> Yol {0}dk {1}sn · toplama {2}dk{3}\nSeferler: {4}/{5}</size>", tr / 60, tr % 60, gs / 60, (terr ? Dil.T(" <color=#8be39d>(toprak: %20 hızlı)</color>") : ""), Expedition.Active(d), Expedition.MaxMarches(d)), Sm);
                if (GUI.Button(new Rect(x, by, w, bh), Dil.T("SEFER GÖNDER"), UiSkin.ButtonGreen)) SendMarch(flow, d, node);
                return;
            }
            // Üye üssü
            var mb = members.Find(m => m.x == sx && m.y == sy);
            if (mb != null)
            {
                GUI.Label(new Rect(x, y, w, 26), $"<b><color={mb.color}>[{mb.tag}]</color> {mb.name}</b>  <size=12>{(mb.lvl == 2 ? Dil.T("Lider") : mb.lvl == 1 ? Dil.T("Subay") : Dil.T("Üye"))}</size>", Lb);
                GUI.Label(new Rect(x, y + 28, w, 50), Dil.T("<size=12>İttifak üyen. Canavara birlikte vurursunuz; yardım ve bağışlar İttifak ekranında.</size>"), Sm);
                if (GUI.Button(new Rect(x, by, w, bh), Dil.T("İttifak üyeleri"), UiSkin.Button)) flow.Route("alliance:3");
                return;
            }
            // Boş kare
            GUI.Label(new Rect(x, y, w, 26), $"<b>X:{sx} Y:{sy}</b>", Lb);
            bool inT = WorldMap.InMyTerritory(d, sx, sy);
            GUI.Label(new Rect(x, y + 28, w, 40), $"<size=12>{(inT ? Dil.T("<color=#8be39d>İttifak toprağı</color>") : joined ? Dil.T("Toprak dışı") : Dil.T("Boş arazi"))}</size>", Sm);
            bool canMove = WorldMap.IsFree(d, sx, sy, false) && (!joined || inT);
            GUI.enabled = canMove;
            if (GUI.Button(new Rect(x, by, w, bh), canMove ? Dil.T("Üssünü buraya taşı  <size=12>(ücretsiz)</size>") : joined && !inT ? Dil.T("Yalnızca ittifak toprağına taşınabilirsin") : Dil.T("Bu kare dolu"), new GUIStyle(UiSkin.Button) { richText = true }))
            {
                string err = WorldMap.MoveBase(d, sx, sy);
                if (err == null) { GameServices.Save.Save(); Invalidate(); SoundFx.Play("power"); flow.ShowToast(Dil.F("Üssün X:{0} Y:{1} noktasına taşındı", sx, sy)); }
                else flow.ShowToast(err);
            }
            GUI.enabled = true;
        }

        static Expedition.Node Nearest(SaveData d)
        {
            Expedition.Node b = null; float bd = 1e9f;
            foreach (var n in nodes) { float dd = (n.x - d.mapX) * (n.x - d.mapX) + (n.y - d.mapY) * (n.y - d.mapY); if (dd < bd) { bd = dd; b = n; } }
            return b;
        }

        public static void SendMarch(GameFlow flow, SaveData d, Expedition.Node node)
        {
            string err = Expedition.Send(d, node);
            if (err == null) { int tr = Expedition.TravelSec(d, node.x, node.y), gs = Expedition.GatherSec(d, node); GameServices.Save.Save(); Invalidate(); SoundFx.Play("board"); flow.ShowToast(Dil.F("Sefer yola çıktı: {0} dk sonra döner", (2 * tr + gs) / 60)); }
            else flow.ShowToast(err);
        }

        static void MonsterPanel(GameFlow flow, Rect p, SaveData d)
        {
            var m = monster; float x = p.x + 12, y = p.y + 8, w = p.width - 24, bh = 46, by = p.yMax - bh - 10;
            bool alive = WorldMap.Alive(d, m);
            var left = System.TimeSpan.FromMilliseconds(System.Math.Max(0, m.end - WorldMap.Clock()));
            GUI.Label(new Rect(x, y, w, 24), Dil.F("<b><color={0}>{1}</color> Sv. {2}</b>  <size=12>{3}</size>", (m.gold ? "#ffd23f" : "#ff8a65"), m.name, m.lvl, (alive ? Dil.F("{0}sa {1}dk kaldı", left.Hours, left.Minutes) : Dil.T("devrildi"))), Lb);
            Bar(new Rect(x, y + 28, w, 10), WorldMap.HpFrac(d, m), m.gold ? ModeUi.C("#ffd23f") : ModeUi.C("#ff5a4d"));
            var tb = WorldMap.Table(d, m); int myRank = tb.FindIndex(t => t.me) + 1; long tot = 0; foreach (var t in tb) tot += t.dmg;
            GUI.Label(new Rect(x, y + 42, w, 20), Dil.F("<size=12>Hasarın <b>{0:N0}</b>{1} · vuruş {2}/{3}</size>", WorldMap.MyDmg(d, m.key), (myRank > 0 ? Dil.F(" · {0}. sıra · pay %{1:0}", myRank, WorldMap.MyDmg(d, m.key) * 100f / Mathf.Max(1, tot)) : ""), WorldMap.MyHits(d, m.key), WorldMap.MonsterHits), Sm);
            for (int i = 0; i < Mathf.Min(3, tb.Count); i++)
                GUI.Label(new Rect(x, y + 62 + i * 17, w, 18), $"<size=11>{i + 1}. {(tb[i].me ? Dil.T("<color=#ffd23f>Sen</color>") : tb[i].name)}  <color=#ff8a65>{tb[i].dmg:N0}</color></size>", Sm);
            float bw2 = (w - 8) * .62f;
            string err = WorldMap.CanHit(d, m);
            GUI.enabled = alive && (err == null || err.Contains("enerji") || err.Contains("energy"));
            if (GUI.Button(new Rect(x, by, bw2, bh), alive ? (WorldMap.MyHits(d, m.key) >= WorldMap.MonsterHits ? Dil.T("Vuruşların bitti") : Dil.F("SALDIR  <size=13>({0} enerji)</size>", WorldMap.CostMonster)) : Dil.T("Devrildi"), new GUIStyle(UiSkin.ButtonRed) { richText = true }))
            {
                int cap = WorldMap.HitCap(d, m);
                if (WorldMap.StartHit(d, m)) { GameServices.Save.Save(); SoundFx.Play("promote"); flow.PlayMode(new MapMonsterMode(m, cap)); }
                else { popup = 2; flow.ShowToast(err ?? Dil.T("Yeterli enerji yok")); }
            }
            GUI.enabled = true;
            if (GUI.Button(new Rect(x + bw2 + 8, by, w - bw2 - 8, bh), Dil.T("Hasar tablosu"), new GUIStyle(UiSkin.Button) { fontSize = Access.Fs(13) })) popup = 6;
        }

        // ---------------- Açılır pencereler ----------------
        static void Popups(GameFlow flow, float VW, SaveData d)
        {
            float pw = Mathf.Min(420, VW - 16), px = VW / 2 - pw / 2, ph = popup == 2 ? 300 : popup == 4 ? 660 : 560, py = 400 - ph / 2;
            Fill(new Rect(0, 0, VW, 800), new Color(0, 0, 0, .55f));
            var box = new Rect(px, py, pw, ph);
            GUI.Box(box, "", UiSkin.CardGold);
            float x = px + 16, w = pw - 32, y = py + 14;
            if (popup == 2)
            {
                GUI.Label(new Rect(x, y, w, 26), Dil.F("<b>Enerji: {0}/{1}</b>", WorldMap.Energy(d), WorldMap.EnergyMax(d)), Lb); y += 28;
                int nx = WorldMap.NextEnergyIn(d);
                GUI.Label(new Rect(x, y, w, 44), Dil.F("<size=12>5 dakikada 1 dolar{0}. Bekçi {1}, canavar vuruşu {2}.</size>", (nx > 0 ? Dil.F(" · sonraki {0}:{1:00}", nx / 60, nx % 60) : ""), WorldMap.CostZombie, WorldMap.CostMonster), Sm); y += 50;
                int ads = WorldMap.AdsLeft(d);
                GUI.enabled = ads > 0;
                if (GUI.Button(new Rect(x, y, w, 52), Dil.F("Reklam izle: +{0} enerji  <size=12>({1}/{2})</size>", WorldMap.AdEnergy, ads, WorldMap.AdPerDay), new GUIStyle(UiSkin.ButtonGreen) { richText = true }))
                    Shop.WatchAd(AdPlacement.PowerBoost, () => { WorldMap.AdWatched(d); GameServices.Save.Save(); flow.ShowToast(Dil.F("+{0} enerji", WorldMap.AdEnergy)); });
                GUI.enabled = true; y += 60;
                if (GUI.Button(new Rect(x, y, w, 52), Dil.F("{0} elmas: +{1} enerji", WorldMap.GemEnergyCost, WorldMap.GemEnergy), UiSkin.ButtonGold))
                {
                    if (Wl.Spend(Currency.Diamonds, WorldMap.GemEnergyCost, "map_energy")) { WorldMap.AddEnergy(d, WorldMap.GemEnergy); GameServices.Save.Save(); SoundFx.Play("power"); popup = 0; }
                    else flow.ShowToast(Dil.T("Yeterli elmas yok"));
                }
            }
            else if (popup == 4) EventPopup(flow, d, x, y, w, py + ph);
            else if (popup == 6) TablePopup(d, x, y, w, py + ph);
            if (GUI.Button(new Rect(px + pw - 46, py + 8, 38, 34), "✕", new GUIStyle(UiSkin.ButtonGray) { fontSize = Access.Fs(14) })) popup = 0;
            if (GUI.Button(new Rect(0, 0, VW, 800), "", GUIStyle.none)) popup = 0;
        }

        public static void ShowEvent() => popup = 4;
        public static void ShowTable() => popup = 6;
        static readonly System.Random rnd = new System.Random();

        static void TablePopup(SaveData d, float x, float y, float w, float yMax)
        {
            var m = monster;
            GUI.Label(new Rect(x, y, w - 50, 26), Dil.T("<b>Hasar tablosu</b>"), Lb); y += 28;
            if (m == null) { GUI.Label(new Rect(x, y, w, 60), Dil.T("Şu an canavar yok."), Sm); return; }
            GUI.Label(new Rect(x, y, w, 36), Dil.F("<size=11>{0} · ganimet, verilen hasarın payına göre bölünür. 1. olana +10 elmas.</size>", m.name), Sm); y += 40;
            var tb = WorldMap.Table(d, m); long tot = 0; foreach (var t in tb) tot += t.dmg;
            for (int i = 0; i < tb.Count && y < yMax - 40; i++)
            {
                var r = new Rect(x, y, w, 30);
                if (tb[i].me) Fill(r, new Color(1, .82f, .25f, .18f), 6);
                GUI.Label(new Rect(r.x + 6, r.y, 30, r.height), $"<b>{i + 1}</b>", Sm);
                GUI.Label(new Rect(r.x + 36, r.y, w * .5f, r.height), tb[i].me ? Dil.T("<b><color=#ffd23f>Sen</color></b>") : tb[i].name, Sm);
                var br = new Rect(r.x + w * .5f + 10, r.y + 10, w * .3f, 10);
                Bar(br, tb[i].dmg / (float)Mathf.Max(1, tb[0].dmg), tb[i].me ? ModeUi.C("#ffd23f") : ModeUi.C("#ff8a65"));
                GUI.Label(new Rect(r.xMax - 60, r.y, 60, r.height), $"<size=11>%{tb[i].dmg * 100f / Mathf.Max(1, tot):0}</size>", new GUIStyle(Sm) { alignment = TextAnchor.MiddleRight });
                y += 32;
            }
            if (tb.Count == 0) GUI.Label(new Rect(x, y, w, 40), Dil.T("Henüz kimse vurmadı. İlk sen vur!"), Sm);
        }

        static void EventPopup(GameFlow flow, SaveData d, float x, float y, float w, float yMax)
        {
            GUI.Label(new Rect(x, y, w - 50, 26), Dil.T("<b>Zombi İstilası</b>"), Lb); y += 28;
            string when = Invasion.Active ? Dil.F("<color=#8be39d>Sürüyor</color> · bitişe {0}g {1}sa", (int)Invasion.LeftActive.TotalDays, Invasion.LeftActive.Hours) : Invasion.ShopOpen ? Dil.F("Bitti · mağaza {0:dd.MM} tarihine kadar açık", Invasion.ShopEnd) : Dil.F("Sonraki: {0:dd.MM ddd} (cuma–pazar)", Invasion.NextStart);
            GUI.Label(new Rect(x, y, w, 22), $"<size=12>{when}</size>", Sm); y += 22;
            GUI.Label(new Rect(x, y, w, 40), Dil.T("<size=11>Bekçiler altına döner: yen, altın canavara vur ve devir. Madalya topla.</size>"), Sm); y += 40;
            GUI.Label(new Rect(x, y, w, 24), Dil.F("<b>Madalyan: <color=#ffd23f>{0}</color></b>  <size=11>bu istilada toplam {1}</size>", Invasion.Medals(d), Invasion.Total(d)), Lb); y += 30;
            float cw = (w - 18) / 4;
            for (int i = 0; i < Invasion.Milestones.Length; i++)
            {
                var r = new Rect(x + i * (cw + 6), y, cw, 86);
                bool ready = Invasion.MilestoneReady(d, i), got = Invasion.MilestoneClaimed(d, i);
                GUI.Box(r, "", ready ? UiSkin.CardGold : UiSkin.Card);
                var rw = Invasion.MilestoneReward(d, i);
                string extra = i == 1 ? Dil.T("+hız") : i == 2 ? Dil.T("+parça") : i == 3 ? Dil.T("+2 hız") : "";
                GUI.Label(new Rect(r.x, r.y + 2, r.width, 20), $"<b>{Invasion.Milestones[i]}</b>", ModeUi.Center);
                GUI.Label(new Rect(r.x + 2, r.y + 22, r.width - 4, 34), Dil.F("<size=10>{0} altın\n{1}{2}</size>", UiSkin.Short(rw.gold), extra, (rw.gems > 0 ? $" <color=#9fe8ff>{rw.gems}♦</color>" : "")), ModeUi.Small);
                if (got) GUI.Label(new Rect(r.x, r.yMax - 24, r.width, 20), Dil.T("<size=11><color=#8be39d>Alındı</color></size>"), ModeUi.Small);
                else if (ready && GUI.Button(new Rect(r.x + 4, r.yMax - 28, r.width - 8, 24), "AL", new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(12) }))
                { string ex = Invasion.ClaimMilestone(d, i); ModeUi.Grant(rw, "event"); GameServices.Save.Save(); SoundFx.Play("chest"); flow.ShowToast(ModeUi.RewardLine(rw).Replace("<color=#9fe8ff>", "").Replace("</color>", "") + (string.IsNullOrEmpty(ex) ? "" : "  " + ex)); }
            }
            y += 94;
            GUI.Label(new Rect(x, y, w, 24), Dil.F("<b>İstila Mağazası</b> <size=11>{0}</size>", (Invasion.ShopOpen ? Dil.T("madalyayla") : Dil.T("istila sırasında açılır"))), Lb); y += 28;
            for (int i = 0; i < Invasion.Shop.Length && y < yMax - 50; i++)
            {
                var it = Invasion.Shop[i]; var r = new Rect(x, y, w, 50);
                GUI.Box(r, "", UiSkin.Card);
                GUI.Label(new Rect(r.x + 10, r.y, r.width - 140, r.height), $"<b>{it.name}</b> <size=11>{Invasion.Bought(d, i)}/{it.limit}</size>", Sm);
                GUI.enabled = Invasion.CanBuy(d, i);
                if (GUI.Button(new Rect(r.xMax - 124, r.y + 6, 116, r.height - 12), Invasion.Bought(d, i) >= it.limit ? Dil.T("Tükendi") : Dil.F("{0} madalya", it.price), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(13) }))
                { var s = Invasion.Buy(d, i, rnd); if (s != null) { GameServices.Save.Save(); SoundFx.Play("chest"); flow.ShowToast(s); } }
                GUI.enabled = true;
                y += 56;
            }
        }

        /// <summary>Üs ekranı düğmesinde kırmızı nokta için.</summary>
        public static bool Todo(SaveData d) => WorldMap.AnyTodo(d);
    }

    // =====================================================================
    /// <summary>Maden bekçisi: koşu atlanır, doğrudan son düşman grubuyla 60 sn savaş. Kazanınca maden açılır.</summary>
    public class MapZombieMode : IBattleMode
    {
        static SaveData D => GameServices.Save.Data;
        readonly Expedition.Node n; readonly int lvl; readonly string name; bool won; LevelReward reward;
        public MapZombieMode(Expedition.Node n) { this.n = n; lvl = Expedition.GuardLevel(D, n); name = Expedition.GuardName(D, n); }
        public string Id => "map_zombie";
        public string Title => name;
        public string Intro => Dil.T("BEKÇİYİ YEN!");
        public int Level => WorldMap.CampaignLevel(lvl);
        public float HardMul => 1;
        public float TimeLimit => WorldMap.ZombieTime;
        public void Configure(BattleMods m) { }
        public void Setup(BattleSim s) => WorldMap.SetupZombieBattle(s);
        public void Tick(BattleSim s, float dt) { }
        public bool Paused => false;
        public bool DrawOverlay(BattleView v, float VW) => false;
        public string Hud(BattleSim s) => Dil.F("{0} Sv. {1}", name, lvl);   // geri sayımı BattleView çiziyor
        public void OnEnd(BattleSim s)
        {
            var d = D; won = s.state == BattleState.Won;
            if (won) { reward = Expedition.ClearGuard(d, n); ModeUi.Grant(reward, "map"); Daily.Add(d, "map_zombie"); WorldMapScreen.Invalidate(); }
            GameServices.Save.Save();
        }
        public void DrawResult(BattleView v, float VW)
        {
            float pw = Mathf.Min(380, VW - 20), px = VW / 2 - pw / 2, py = 220;
            GUI.Box(new Rect(px, py, pw, 300), "", won ? UiSkin.CardGold : UiSkin.Card);
            GUI.Label(new Rect(px, py + 12, pw, 40), won ? Dil.T("Maden açıldı!") : Dil.T("Bekçi kazandı"), ModeUi.CenterBig);
            string t = won ? ModeUi.RewardLine(reward) + Dil.F("\n\n<b>{0} madeni Sv. {1}</b> artık senin: askerlerini sefere gönder.", Expedition.KindNames[n.kind], n.lvl) : Dil.T("Süre doldu. Biraz daha güçlenip tekrar dene.");
            GUI.Label(new Rect(px + 12, py + 58, pw - 24, 130), t, ModeUi.Small);
            float by = py + 200, bw = (pw - 50) / 2;
            if (won)
            {
                if (GUI.Button(new Rect(px + 20, by, bw, 50), Dil.T("Sefer gönder"), UiSkin.ButtonGreen)) { v.GoMenu(); WorldMapScreen.Open(GameFlow.I, n.x, n.y); WorldMapScreen.SendMarch(GameFlow.I, D, n); }
                if (GUI.Button(new Rect(px + 30 + bw, by, bw, 50), Dil.T("Haritaya dön"), UiSkin.ButtonGold)) { v.GoMenu(); WorldMapScreen.Open(GameFlow.I, n.x, n.y); }
                return;
            }
            if (GUI.Button(new Rect(px + 20, by, bw, 50), Dil.T("Haritaya dön"), UiSkin.ButtonGold)) { v.GoMenu(); WorldMapScreen.Open(GameFlow.I, n.x, n.y); }
            if (GUI.Button(new Rect(px + 30 + bw, by, bw, 50), Dil.T("Üsse dön"), UiSkin.Button)) v.GoMenu();
        }
    }

    /// <summary>İttifak canavarına vuruş: 60 sn. Savaşta indirilen can (en çok bir vuruş = 1000) hasar tablosuna yazılır.</summary>
    public class MapMonsterMode : IBattleMode
    {
        static SaveData D => GameServices.Save.Data;
        readonly WorldMap.Monster m; readonly int cap; int dmg;
        public MapMonsterMode(WorldMap.Monster m, int cap) { this.m = m; this.cap = cap; }
        public string Id => "map_rally";
        public string Title => m.name;
        public string Intro => Dil.T("CANAVARA VUR!");
        public int Level => WorldMap.CampaignLevel(m.lvl);
        public float HardMul => 1;
        public float TimeLimit => WorldMap.RallyTime;
        public void Configure(BattleMods mods) { }
        public void Setup(BattleSim s) => WorldMap.SetupRallyBattle(s, m.lvl, cap, 0, m.name);
        public void Tick(BattleSim s, float dt) { }
        public bool Paused => false;
        public bool DrawOverlay(BattleView v, float VW) => false;
        public string Hud(BattleSim s) => Dil.F("{0} · vuruş {1}/{2}", m.name, WorldMap.MyHits(D, m.key) + 1, WorldMap.MonsterHits);
        public void OnEnd(BattleSim s)
        {
            var d = D;
            float frac = s.state == BattleState.Won ? 1 : Modes.HuntFrac(s);
            dmg = WorldMap.Hit(d, m, frac, cap);
            Daily.Add(d, "map_rally"); WorldMapScreen.Invalidate();
            GameServices.Save.Save();
        }
        public void DrawResult(BattleView v, float VW)
        {
            var d = D;
            float pw = Mathf.Min(380, VW - 20), px = VW / 2 - pw / 2, py = 220;
            GUI.Box(new Rect(px, py, pw, 300), "", UiSkin.CardGold);
            GUI.Label(new Rect(px, py + 12, pw, 40), Dil.F("{0:N0} hasar!", dmg), ModeUi.CenterBig);
            var tb = WorldMap.Table(d, m); int rank = tb.FindIndex(t => t.me) + 1;
            string t = Dil.F("Toplam hasarın: <b>{0:N0}</b> · {1}. sıradasın\nVuruş hakkın: {2}\n\n<size=12>Canavar ölünce ya da süresi bitince ganimet hasar payına göre gelir.</size>", WorldMap.MyDmg(d, m.key), rank, WorldMap.MonsterHits - WorldMap.MyHits(d, m.key));
            GUI.Label(new Rect(px + 12, py + 58, pw - 24, 130), t, ModeUi.Small);
            float by = py + 200, bw = (pw - 50) / 2;
            if (GUI.Button(new Rect(px + 20, by, bw, 50), Dil.T("Haritaya dön"), UiSkin.ButtonGold)) { v.GoMenu(); WorldMapScreen.Open(GameFlow.I, m.x, m.y); }
            if (GUI.Button(new Rect(px + 30 + bw, by, bw, 50), Dil.T("Üsse dön"), UiSkin.Button)) v.GoMenu();
        }
    }
}
