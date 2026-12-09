using System.Collections.Generic;
using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Savaşı çizer (prototip çizimlerinden üretilen sprite'larla), efekt ve ses çalar,
    /// dokunmayı okur, sonuç ekranını ve ödüllü reklamı yönetir.</summary>
    public partial class BattleView : MonoBehaviour
    {
        static readonly Dictionary<int, int> Fails = new Dictionary<int, int>();

        BattleSim sim;
        int level;
        Camera cam;
        Sprite square, circle;
        Material spriteMat;
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        int used;
        string rewardText = "";
        bool rewardGiven, doubled, firstClear;
        int completedThisSession;
        readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
        bool ready;

        // Efektler
        class Part { public float x, y, vx, vy, life, max, size, g = 260; public Color c; }
        class Ring { public float x, y, r0, r1, t, dur, thick = 1; public Color c; }
        readonly List<Ring> rings = new List<Ring>();
        Sprite ring;
        float turretDrop, diceT; int diceFace = 1;
        static HashSet<string> seenTypes;
        class Decal { public float x, wy, r; public Color c; }
        readonly List<Part> parts = new List<Part>();
        Sprite glow, vignette, gatePanel, gatePost;   // yumuşak parıltı/gölge, kenar karartma, enerji kapısı parçaları
        static readonly Color Shade = new Color(0, 0, 0, .32f);
        readonly List<Decal> decals = new List<Decal>();
        float shake, flash;
        int heroIndex, skinId;

        /// <summary>Menüye dön butonuna basılınca çağrılır (GameFlow bağlar).</summary>
        public System.Action onMenu;

        // ---------- His paketi: başlık bandı, sayı zıplaması, vuruş yavaşlatma ----------
        public static BattleView Current { get; private set; }
        string bannerText, bannerSub, bannerColor = "#ffffff"; float bannerT, bannerDur;
        float countPop, countHurt, lastN, slowT, gateFlash; Color gateFlashCol;
        bool bossBannerShown; int lastTick = -1;

        /// <summary>Ekranın ortasından kayarak geçen büyük başlık (bölüm, dalga, kat, patron).</summary>
        public void Banner(string text, string sub = null, string color = "#ffffff", float dur = 1.9f)
        { bannerText = text; bannerSub = sub; bannerColor = color; bannerT = 0; bannerDur = dur; }

        void ResetJuice()
        {
            Tutorial.ResetBattle();
            bannerText = null; countPop = countHurt = slowT = gateFlash = 0; lastN = sim != null ? sim.n : 0;
            bossBannerShown = false; lastTick = -1;
            SoundFx.Music("battle");
        }

        void Init()
        {
            Current = this;
            if (ready) return;
            ready = true;
            cam = Camera.main;
            if (cam == null) { var go = new GameObject("Main Camera"); cam = go.AddComponent<Camera>(); go.tag = "MainCamera"; }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.08f, .08f, .1f);
            cam.transform.position = new Vector3(0, 0, -10);

            spriteMat = RenderSetup.SpriteMaterial();
            square = MakeSquare();
            circle = MakeCircle(64);
            glow = MakeGlow(64); vignette = MakeVignette(96); ring = MakeRing(128);
            var gt = Resources.Load<Texture2D>("Art/gate");
            if (gt != null)
            {
                gt.filterMode = FilterMode.Bilinear; float k = gt.width / 512f;
                gatePanel = Sprite.Create(gt, new Rect(0, 128 * k, 384 * k, 128 * k), new Vector2(.5f, .5f), 384 * k, 0, SpriteMeshType.FullRect);
                gatePost = Sprite.Create(gt, new Rect(384 * k, 0, 128 * k, 256 * k), new Vector2(.5f, 12f / 256f), 366 * k, 0, SpriteMeshType.FullRect);
            }
        }

        public void Begin(int lv)
        {
            Init();
            gameObject.SetActive(true);
            mode = null;
            StartLevel(lv);
        }

        // ---------- Oyun modları (Kule, Patron Avı): aynı savaş motoru, farklı kurallar ----------
        IBattleMode mode;
        public BattleSim Sim => sim;
        public int Level => level;

        public void BeginMode(IBattleMode m)
        {
            Init();
            gameObject.SetActive(true);
            StartMode(m);
        }

        public void StartMode(IBattleMode m)
        {
            mode = m;
            var mods = GameServices.Save != null ? Progress.BuildMods(GameServices.Save.Data) : new BattleMods();
            m.Configure(mods);
            level = m.Level;
            if (sim != null && sim.Live) RecordBestiary();
            sim = new BattleSim(level, mods, 0, 0, m.HardMul); bestRecorded = false;
            sim.Fx += OnFx;
            m.Setup(sim);
            parts.Clear(); decals.Clear(); rings.Clear(); turretDrop = diceT = 0; shake = 0; flash = 0;
            heroIndex = Progress.HeroIndex(mods.heroId);
            skinId = GameServices.Save != null ? Skins.Current(GameServices.Save.Data, heroIndex) : 0;
            rewardText = ""; rewardGiven = false; doubled = false; firstClear = false;
            GameServices.Analytics?.LogEvent(AnalyticsEvent.LevelStart, new Dictionary<string, object> { { "level", level }, { "mode", m.Id } });
            ResetJuice();
            Banner(m.Intro, m.Title, "#ffd23f");
        }

        public void Stop()
        {
            sim = null;
            foreach (var r in pool) if (r != null) r.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        public void GoMenu() { RecordBestiary(); GameServices.Save?.Save(); Stop(); mode = null; onMenu?.Invoke(); }

        void StartLevel(int lv)
        {
            mode = null;
            level = lv;
            Fails.TryGetValue(lv, out int f);
            var mods = GameServices.Save != null ? Progress.BuildMods(GameServices.Save.Data) : new BattleMods();
            int trained = 0; bool boosted = false;
            if (GameServices.Save != null) boosted = Offers.ApplyBoost(GameServices.Save.Data, mods);
            if (GameServices.Save != null) { Troops.Tick(GameServices.Save.Data, BaseLogic.Now); trained = Troops.TakeForBattle(GameServices.Save.Data); mods.startBonus += trained; GameServices.Save.Save(); }
            if (sim != null && sim.Live) RecordBestiary();
            sim = new BattleSim(lv, mods, f); bestRecorded = false;
            sim.Fx += OnFx;
            if (trained > 0) sim.AddFloat(Field.W / 2, Field.SQY - 90, Dil.F("+{0} eğitimli asker", trained), "#8be39d");
            if (boosted) sim.AddFloat(Field.W / 2, Field.SQY - 130, Dil.T("Güç takviyesi!"), "#ffd23f");
            parts.Clear(); decals.Clear(); rings.Clear(); turretDrop = diceT = 0; shake = 0; flash = 0;
            heroIndex = Progress.HeroIndex(mods.heroId);
            skinId = GameServices.Save != null ? Skins.Current(GameServices.Save.Data, heroIndex) : 0;
            rewardText = ""; rewardGiven = false; doubled = false; firstClear = false;
            GameServices.Analytics?.LogEvent(AnalyticsEvent.LevelStart, new Dictionary<string, object> { { "level", lv } });
            ResetJuice();
            Banner(Dil.F("BÖLÜM {0}", lv), BattleData.Maps[sim.map].nameTr + (Story.Chapter(lv) >= 0 ? " · " + Story.ChapterNames[Mathf.Clamp(Story.Chapter(lv), 0, Story.ChapterNames.Length - 1)] : ""), lv % 10 == 0 ? "#ff8a80" : "#ffffff");
            // Hikâye: bölüm açılışı / patron öncesi sahne
            if (GameServices.Save != null) DialogBox.Play(Story.Before(GameServices.Save.Data, lv), lv, null);
        }

        // ---------- Kare ve daire sprite'ları kodla üretilir (dosya gerekmez) ----------
        static Sprite MakeSquare()
        {
            var tex = new Texture2D(4, 4); var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = Color.white;
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4);
        }

        static Sprite MakeCircle(int s)
        {
            var tex = new Texture2D(s, s); var px = new Color[s * s]; float r = s / 2f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r));
                    px[y * s + x] = new Color(1, 1, 1, Mathf.Clamp01(r - d));
                }
            tex.SetPixels(px); tex.Apply(); tex.filterMode = FilterMode.Bilinear;
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), s);
        }

        /// <summary>Ortası dolu, kenara doğru sönen yuvarlak (parıltı, gölge, kıvılcım).</summary>
        static Sprite MakeGlow(int s)
        {
            var tex = new Texture2D(s, s); var px = new Color[s * s]; float r = s / 2f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r)) / r, a = Mathf.Clamp01(1 - d);
                    px[y * s + x] = new Color(1, 1, 1, a * a);
                }
            tex.SetPixels(px); tex.Apply(); tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), s);
        }

        /// <summary>İnce halka (şok dalgası, kalkan, aura).</summary>
        static Sprite MakeRing(int s)
        {
            var tex = new Texture2D(s, s); var px = new Color[s * s]; float r = s / 2f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r)) / r, a = Mathf.Clamp01(1 - Mathf.Abs(d - .86f) / .12f);
                    px[y * s + x] = new Color(1, 1, 1, a * a);
                }
            tex.SetPixels(px); tex.Apply(); tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), s);
        }

        /// <summary>Ekran kenarlarını hafifçe karartan katman (göz ortaya toplanır).</summary>
        static Sprite MakeVignette(int s)
        {
            var tex = new Texture2D(s, s); var px = new Color[s * s]; float r = s / 2f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + .5f - r) / r, dy = (y + .5f - r) / r, d = Mathf.Sqrt(dx * dx * 1.1f + dy * dy * .75f);
                    float a = Mathf.Clamp01((d - .62f) / .5f); px[y * s + x] = new Color(.02f, .02f, .05f, a * a * .5f);
                }
            tex.SetPixels(px); tex.Apply(); tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), s);
        }

        Color C(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            if (!colors.TryGetValue(hex, out var c)) { ColorUtility.TryParseHtmlString(hex, out c); colors[hex] = c; }
            return c;
        }

        // Prototip koordinatı (360x560, y aşağı) -> dünya koordinatı
        static Vector3 W(float px, float py) => new Vector3((px - 180f) / 100f, (280f - py) / 100f, 0);

        void Draw(Sprite s, Color c, float px, float py, float w, float h, int order, float rot = 0)
        {
            SpriteRenderer r;
            if (used < pool.Count) r = pool[used];
            else
            {
                var go = new GameObject("p"); go.transform.SetParent(transform);
                r = go.AddComponent<SpriteRenderer>();
                if (spriteMat != null) r.sharedMaterial = spriteMat;
                pool.Add(r);
            }
            used++;
            r.gameObject.SetActive(true);
            r.sprite = s; r.color = c; r.sortingOrder = order;
            r.transform.position = W(px, py);
            r.transform.localScale = new Vector3(w / 100f, h / 100f, 1);
            r.transform.rotation = rot == 0 ? Quaternion.identity : Quaternion.Euler(0, 0, rot);
        }

        /// <summary>Sprite'ı tam olarak w x h oyun pikseline sığdırarak çizer.</summary>
        void DrawFit(Sprite s, Color c, float px, float py, float w, float h, int order)
        {
            if (s == null) return;
            Draw(s, c, px, py, 100, 100, order);
            var b = s.bounds.size; pool[used - 1].transform.localScale = new Vector3(w / 100f / Mathf.Max(.0001f, b.x), h / 100f / Mathf.Max(.0001f, b.y), 1);
        }

        void DrawSprite(Sprite s, float px, float py, float scale, int order, Color? tint = null)
        {
            if (s == null) return;
            Draw(s, tint ?? Color.white, px, py, scale * 100f, scale * 100f, order);
        }

        // ---------- Efektler ----------
        void Burst(float x, float y, int n, string[] cols, float speed, float up)
        {
            n = Access.Fx(n);
            for (int i = 0; i < n && parts.Count < 400; i++)
            {
                float a = Random.value * Mathf.PI * 2, sp = speed * (.3f + Random.value * .7f);
                parts.Add(new Part { x = x, y = y, vx = Mathf.Cos(a) * sp, vy = Mathf.Sin(a) * sp - up, life = .4f + Random.value * .4f, size = 3 + Random.value * 3, c = C(cols[Random.Range(0, cols.Length)]) });
                parts[parts.Count - 1].max = parts[parts.Count - 1].life;
            }
        }

        /// <summary>Kenardan merkeze akan parçacıklar (emme, kara delik).</summary>
        void Implode(float x, float y, int n, string[] cols, float rad, float dur = .45f)
        {
            for (int i = 0; i < n && parts.Count < 400; i++)
            {
                float a = Random.value * Mathf.PI * 2, r = rad * (.6f + Random.value * .4f);
                var p = new Part { x = x + Mathf.Cos(a) * r, y = y + Mathf.Sin(a) * r * .6f, life = dur, max = dur, size = 2.5f + Random.value * 3, g = 0, c = C(cols[Random.Range(0, cols.Length)]) };
                p.vx = (x - p.x) / dur; p.vy = (y - p.y) / dur; parts.Add(p);
            }
        }

        void AddRing(float x, float y, float r0, float r1, float dur, string col, float thick = 1)
        { if (rings.Count < 30) rings.Add(new Ring { x = x, y = y, r0 = r0, r1 = r1, dur = dur, c = C(col), thick = thick }); }

        void OnFx(string k, float x, float y)
        {
            if (AbilityFx(k, x, y)) return;
            if (GameServices.Save != null)
            {
                var sd = GameServices.Save.Data;
                if (k == "kill" || k == "bigkill") { Daily.Add(sd, "kills"); Achievements.Add(sd, "kills"); }
                else if (k == "bossdead") { Daily.Add(sd, "boss"); Achievements.Add(sd, "bosses"); }
                else if (k == "gate_good") { Daily.Add(sd, "gates"); Achievements.Add(sd, "gates"); }
                else if (k == "jackpot") { Daily.Add(sd, "dice6"); Achievements.Add(sd, "jackpot"); }
                else if (k == "turret") { Daily.Add(sd, "turret"); Achievements.Add(sd, "turret"); }
                else if (k == "barrel") Daily.Add(sd, "barrels");
                else if (k == "power") Daily.Add(sd, "power");
                else if (k == "skill") Daily.Add(sd, "skill");
            }
            switch (k)
            {
                case "shot": SoundFx.Play(sim.mods.weaponId == "pistol" ? "shot" : "shot_" + sim.mods.weaponId); Burst(x, Field.SQY - 16, 2, new[] { "#fff6c2", "#ffd23f" }, 25, 40); break;
                case "hit": SoundFx.Play("hit"); Burst(x, y, 3, new[] { "#ffe27a", "#ffffff", "#ff9a3a" }, 60, 15); break;
                case "pickup": SoundFx.Play("pickup"); break;
                case "barrel": SoundFx.Play("board"); Burst(x, y - 8, 22, new[] { "#c98d49", "#6a3a14", "#ffd23f" }, 100, 50); break;
                case "power": SoundFx.Play("power"); Burst(x, y - 10, 26, new[] { "#ffffff", "#ffd23f", "#2fb6c9" }, 130, 60); break;
                case "kill": SoundFx.Play("kill"); Burst(x, y - 8, 20, new[] { "#8dbd80", "#5f8f55", "#e9f26c" }, 110, 30); Splat(x, y); break;
                case "turret":
                    SoundFx.Play("power");
                    Burst(26, Field.SQY - 30, 18, new[] { "#ffb02e", "#ffffff", "#9aa4b0" }, 110, 40);
                    Burst(Field.W - 26, Field.SQY - 30, 18, new[] { "#ffb02e", "#ffffff", "#9aa4b0" }, 110, 40); break;
                case "dice": SoundFx.Play("coin"); Burst(x, y - 60, 16, new[] { "#ffd23f", "#ffffff" }, 120, 40); break;
                case "jackpot":
                    SoundFx.Play("chest"); shake = Mathf.Max(shake, 6); Banner(Dil.T("BÜYÜK İKRAMİYE!"), Dil.T("Zar 6 geldi"), "#ffd23f", 1.4f);
                    for (int cf = 0; cf < 6; cf++) Burst(40 + cf * 56, 60, 12, new[] { "#ffd23f", "#8be39d", "#5ad1ff", "#ff6f91" }, 120, 10);
                    break;
                case "weak": SoundFx.Play("tick"); Burst(x, y - 60, 10, new[] { "#ffd23f", "#ffffff" }, 90, 20); break;
                case "weakhit": SoundFx.Play("coin"); shake = Mathf.Max(shake, 3); Burst(x, y, 14, new[] { "#ffd23f", "#ff5a4d", "#ffffff" }, 140, 30); break;
                case "tired": SoundFx.Play("gate_good"); Banner(Dil.T("YORULDU!"), Dil.T("Patron artık daha çok hasar alıyor"), "#8be39d", 1.4f); break;
                case "gate_good":
                    SoundFx.Play("gate_good"); gateFlash = 1; gateFlashCol = C("#5ad1ff");
                    Burst(x, y - 20, 36, new[] { "#5ad1ff", "#ffffff", "#8be39d", "#ffd23f" }, 170, 70); break;
                case "gate_bad":
                    SoundFx.Play("gate_bad"); gateFlash = 1; gateFlashCol = Access.Cb ? C("#ff9a1a") : C("#ff3b30"); shake = Mathf.Max(shake, 8);
                    Burst(x, y - 20, 30, new[] { "#ff5a4d", "#b8322b", "#2b0f0f" }, 140, 40); break;
                case "bigkill": slowT = Mathf.Max(slowT, .12f); SoundFx.Play("boom"); shake = Mathf.Max(shake, 6); Burst(x, y - 20, 30, new[] { "#ffd23f", "#ffffff", "#ff7a3a" }, 150, 40); Splat(x, y); break;
                case "boom": SoundFx.Play("boom"); shake = Mathf.Max(shake, 3); Burst(x, y, 16, new[] { "#ff9a3a", "#ffd23f", "#ffffff" }, 110, 30); break;
                case "spit": SoundFx.Play("spit"); break;
                case "hurt": SoundFx.Play("hurt"); shake = Mathf.Max(shake, 6); Burst(x, y, 22, new[] { "#ff5a4d", "#b8322b", "#8dbd80" }, 110, 30); break;
                case "board": SoundFx.Play("board"); Burst(x, y, 18, new[] { "#b8322b", "#ffb3ab", "#6c4a2e" }, 90, 30); break;
                case "block": Burst(x, y, 8, new[] { "#ffffff", "#b6ff5a" }, 60, 10); break;
                case "skill":
                    SoundFx.Play("skill"); shake = Mathf.Max(shake, 5); flash = 1;
                    // Görünüme özel yetenek efekti
                    if (skinId == 1) Burst(x, y - 20, 40, new[] { "#ffd23f", "#fff3b8", "#ffffff" }, 190, 60);
                    else if (skinId == 2) { Burst(x, y - 20, 40, new[] { "#7fe8ff", "#c9b8ff", "#ffffff" }, 200, 70); flash = 1.3f; }
                    else if (skinId == 3) for (int cf = 0; cf < 5; cf++) Burst(x + (cf - 2) * 50, y - 60, 12, Skins.FestColors, 150, 20);
                    else if (skinId == Skins.Ice) { Burst(x, y - 20, 46, Skins.IceColors, 210, 40); for (int cf = 0; cf < 4; cf++) Burst(x + (cf - 1.5f) * 60, y - 90, 8, Skins.IceColors, 90, 10); flash = .8f; }
                    break;
                case "bossin":
                    if (!bossBannerShown && sim.boss != null)
                    {
                        bossBannerShown = true; shake = Mathf.Max(shake, sim.boss.isBoss ? 12 : 6);
                        SoundFx.Play(sim.boss.isBoss ? "roar" : "boss");
                        if (sim.boss.isBoss) { Banner(Dil.T("PATRON"), sim.boss.name, "#ff5a4d", 2.2f); SoundFx.Music("boss_fight"); }
                        else Banner(Dil.T("ELİT"), sim.boss.name, "#ffb02e", 1.6f);
                    }
                    else { SoundFx.Play("roar"); shake = Mathf.Max(shake, 10); Banner(Dil.T("ÖFKELENDİ!"), Dil.T("Zırhı çatladı: şimdi vur!"), "#ffb02e", 1.5f); }
                    break;
                case "bossdead": slowT = .45f; shake = 9; SoundFx.Play("boom"); Burst(x, y - 20, 60, new[] { "#ffd23f", "#ffffff", "#8be39d", "#cbb8ff" }, 160, 60); break;
                case "win":
                    SoundFx.Play("win"); SoundFx.Music("victory");
                    // Konfeti: üstten renkli yağmur
                    for (int cf = 0; cf < 6; cf++) Burst(40 + cf * 56, 40, 14, new[] { "#ffd23f", "#8be39d", "#5ad1ff", "#ff6f91", "#c9b8ff" }, 120, 10);
                    break;
                case "lose": SoundFx.Play("lose"); SoundFx.Music(null); shake = 8; Burst(x, Field.SQY - 6, 40, new[] { "#2f6fb3", "#cfe3f7", "#ff5a4d" }, 130, 40); break;
                case "revive": SoundFx.Play("power"); SoundFx.Music(sim.boss != null && sim.boss.isBoss ? "boss_fight" : "battle"); Burst(x, Field.SQY, 30, new[] { "#8be39d", "#ffffff" }, 120, 40); break;
            }
        }

        void Splat(float x, float y)
        {
            decals.Add(new Decal { x = x, wy = y - sim.scroll, r = 8 + Random.value * 7, c = new Color(.27f, .47f, .24f, .5f) });
            if (decals.Count > 40) decals.RemoveAt(0);
        }

        static float Hh(int i) { float v = Mathf.Sin(i * 127.1f + 311.7f) * 43758.5453f; return v - Mathf.Floor(v); }

        void Bar(float px, float py, float w, float frac, float chip, Color col)
        {
            Draw(square, new Color(0, 0, 0, .6f), px, py, w + 2, 6, 40);
            Draw(square, new Color(1, 1, 1, .7f), px - w / 2 + w * Mathf.Clamp01(chip) / 2, py, w * Mathf.Clamp01(chip), 4, 41);
            Draw(square, col, px - w / 2 + w * Mathf.Clamp01(frac) / 2, py, w * Mathf.Clamp01(frac), 4, 42);
        }

        void Update()
        {
            if (sim == null || cam == null) return;
            // Telefon dikeyken 360 genişlik sığsın
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            cam.orthographicSize = Mathf.Max(2.8f, 1.8f / Mathf.Max(.01f, aspect));

            if (DialogBox.Active) { Render(); return; } // hikâye sahnesi oynarken savaş durur (arkada savaş alanı görünür)
            if (sim.Live)
            {
                if (Input.GetMouseButton(0) && GUIUtility.hotControl == 0 && Input.mousePosition.y > Screen.height * .14f)
                {
                    var wp = cam.ScreenToWorldPoint(Input.mousePosition);
                    sim.tx = Mathf.Clamp(wp.x * 100f + 180f, 0, Field.W);
                }
                float k = (Input.GetKey(KeyCode.LeftArrow) ? -1 : 0) + (Input.GetKey(KeyCode.RightArrow) ? 1 : 0);
                if (k != 0) sim.tx = Mathf.Clamp(sim.x + k * 60, 0, Field.W);
                if (Input.GetKeyDown(KeyCode.Space)) sim.UseSkill();
                if (mode != null && mode.TimeLimit > 0 && sim.t >= mode.TimeLimit) sim.ForceEnd(false);
#if UNITY_EDITOR
                // Test kısayolları (sadece Editor'de): K = yenil, PageUp/PageDown = bölüm değiştir
                if (Input.GetKeyDown(KeyCode.K)) sim.DamageSquad(sim.n + 999);
                if (mode == null && Input.GetKeyDown(KeyCode.PageUp)) { StartLevel(Mathf.Min(Balance.MaxLevel, level + 1)); return; }
                if (mode == null && Input.GetKeyDown(KeyCode.PageDown)) { StartLevel(Mathf.Max(1, level - 1)); return; }
#endif
                if (mode != null && mode.Paused) { Render(); return; }
                // Vuruş yavaşlatma: dev düşman / patron ölünce an kısa süre ağırlaşır
                float sdt = Mathf.Min(Time.deltaTime, .05f) * (slowT > 0 ? .2f : 1) * (Tutorial.Slow ? .3f : 1);
                Tutorial.Tick(sim, level, Mathf.Min(Time.unscaledDeltaTime, .05f));
                slowT = Mathf.Max(0, slowT - Time.unscaledDeltaTime);
                if (sim.Live) sim.Step(sdt);
                if (mode != null && sim.Live) mode.Tick(sim, sdt);
                // Son 10 saniye tik sesi (süreli modlar)
                if (mode != null && mode.TimeLimit > 0 && sim.Live)
                {
                    int left = Mathf.CeilToInt(mode.TimeLimit - sim.t);
                    if (left <= 10 && left != lastTick) { lastTick = left; SoundFx.Play("tick"); }
                }
                if (!sim.Live) OnBattleEnd();
            }
            else sim.Step(Mathf.Min(Time.deltaTime, .05f)); // yazılar sönsün

            float dt = Mathf.Min(Time.deltaTime, .05f);
            // Ordu sayısı değişince zıplasın: artınca yeşil, azalınca kırmızı
            if (sim.n > lastN + .5f) countPop = 1; else if (sim.n < lastN - .5f) countHurt = 1;
            lastN = sim.n;
            countPop = Mathf.Max(0, countPop - dt * 3); countHurt = Mathf.Max(0, countHurt - dt * 3);
            gateFlash = Mathf.Max(0, gateFlash - dt * 2.5f);
            // Görünüm parıltısı: kahramanın çevresinde ara sıra kıvılcım
            if (skinId > 0 && sim.Live && Random.value < dt * 7)
                Burst(sim.x + (Random.value - .5f) * 30, Field.SQY - 6 - Random.value * 20, 1,
                    skinId == 1 ? new[] { "#ffd23f", "#fff3b8" } : skinId == 2 ? new[] { "#7fe8ff", "#ffffff" } : skinId == Skins.Ice ? Skins.IceColors : Skins.FestColors, 25, 30);
            bannerT += Time.unscaledDeltaTime;
            foreach (var p in parts) { p.x += p.vx * dt; p.y += p.vy * dt; p.vy += p.g * dt; p.life -= dt; }
            TickFx(dt);
            parts.RemoveAll(p => p.life <= 0);
            shake = Mathf.Max(0, shake - dt * 22); flash = Mathf.Max(0, flash - dt * 2.5f);
            cam.transform.position = new Vector3((Random.value - .5f) * shake / 100f, (Random.value - .5f) * shake / 100f, -10);

            Render();
        }

        void Render()
        {
            used = 0;
            int m = sim.map;
            var M = BattleData.Maps[m];
            // Zemin: prototipteki harita dokusu kayarak tekrar eder
            var bg = Art.Background(m);
            float off = sim.scroll % 480f;
            for (float y0 = off - 480f; y0 < Field.H; y0 += 480f)
            {
                if (bg != null) DrawSprite(bg, 180, y0 + 240, 1, 0);
                else Draw(square, C(M.ground), 180, y0 + 240, 360, 480, 0);
            }
            foreach (var d in decals) { float sy = d.wy + sim.scroll; if (sy > -20 && sy < Field.H + 20) Draw(circle, d.c, d.x, sy, d.r * 2, d.r * 1.1f, 2); }
            DrawHazards();
            // Ağaçlar
            var tree = Art.Tree(m);
            int i0 = Mathf.CeilToInt((sim.scroll - Field.H - 70) / 110f), i1 = Mathf.FloorToInt((sim.scroll + 70) / 110f);
            for (int i = i0; i <= i1; i++)
            {
                float ty = -i * 110 + sim.scroll + 20;
                if (Hh(i) > .2f) DrawSprite(tree, 8 + Hh(i + 5) * 10, ty, .52f + Hh(i + 9) * .22f, 3);
                if (Hh(i + 50) > .2f) DrawSprite(tree, Field.W - 8 - Hh(i + 15) * 10, ty + 40, .52f + Hh(i + 19) * .22f, 3);
            }

            int frame = Mathf.FloorToInt(Time.time * 4) & 1;
            foreach (var o in sim.objs)
            {
                if (o.done) continue;
                float sy = sim.Osy(o);
                if (sy < -90 || sy > Field.H + 60) continue;
                int ord = 10 + Mathf.Clamp((int)(sy / 4), 0, 200);
                Color? tint = o.flash > 0 ? new Color(1.6f, 1.6f, 1.6f) : (Color?)null;
                switch (o.kind)
                {
                    case ObjKind.Barrel:
                        Draw(glow, Shade, o.x, sy + 18, 64, 18, 4);
                        DrawSprite(Art.Prop(0), o.x, sy, 1, ord, tint);
                        Bar(o.x, sy - 38, 54, o.hp / o.max, o.chip / o.max, C("#8be39d"));
                        break;
                    case ObjKind.Power:
                        Draw(glow, Shade, o.x, sy + 18, 50, 14, 4);
                        DrawSprite(Art.Prop(o.pk == Power.Double ? 1 : o.pk == Power.Rapid ? 2 : 3), o.x, sy + Mathf.Sin(Time.time * 4 + o.x) * 2, 1, ord, tint);
                        Bar(o.x, sy - 38, 54, o.hp / o.max, o.chip / o.max, C("#8be39d"));
                        break;
                    case ObjKind.Board:
                        DrawSprite(Art.Prop(4), o.x, sy, 1, ord);
                        break;
                    case ObjKind.Gate:
                    {
                        // Enerji kapısı: iki taş direk arasında renkli alan; ordunun bulunduğu taraf parlar
                        bool good = LevelGen.GateGood(o), mine = (o.x < Field.W / 2) == (sim.x < Field.W / 2);
                        var gc = good ? (o.gk == GateFx.Add || o.gk == GateFx.Mul || Access.Cb ? C("#3aa0ff") : C("#2fd08a")) : Access.Cb ? C("#ff9a1a") : C("#ff4d4d");
                        float pulse = .5f + .5f * Mathf.Sin(Time.time * 5 + o.x), gw = Field.W * .46f;
                        if (gatePanel != null)
                        {
                            Draw(glow, new Color(gc.r, gc.g, gc.b, mine ? .35f + .15f * pulse : .18f), o.x, sy, gw * 1.15f, 90, 8);
                            DrawFit(gatePanel, new Color(gc.r, gc.g, gc.b, mine ? .75f + .2f * pulse : .45f), o.x, sy, gw, 50, 9);
                            for (int e = -1; e <= 1; e += 2)
                            {
                                bool inner = (e > 0) == (o.x < Field.W / 2);
                                float px = inner ? Field.W / 2 : o.x + e * gw / 2, foot = sy + 26;
                                Draw(glow, Shade, px, foot, 30, 9, 4);
                                if (gatePost != null) DrawSprite(gatePost, px, foot, 1, ord + 1);
                                Draw(glow, new Color(gc.r, gc.g, gc.b, .5f + .35f * pulse), px, foot - 44, 36, 36, ord + 2);
                                Draw(circle, Color.Lerp(gc, Color.white, .5f), px, foot - 44, 12, 12, ord + 3);
                            }
                        }
                        else
                        {
                            gc.a = mine ? .55f + .15f * pulse : .32f;
                            Draw(square, gc, o.x, sy, gw, 46, 9);
                        }
                        break;
                    }
                    default:
                        var T = o.type; float sc = T.sc * sim.mapScale;
                        bool still = o.stun > 0 || sim.Rising(o);
                        var es = Art.Enemy(m, T.id, still ? 0 : (frame + o.seed) & 1);
                        Draw(glow, Shade, o.x, sy + 1, 30 * sc * (T.big ? 1.5f : 1), 10 * sc * (T.big ? 1.5f : 1), 4);
                        DrawEnemyFx(o, sy, ord, es);
                        Color? et = tint;
                        if (et == null && o.stun > 0) et = new Color(.82f, .72f, 1f);
                        if (et == null && T.id == "walker" && o.ab > 0) et = new Color(1.2f, .82f, .78f);
                        if (sim.Phased(o)) et = new Color(.7f, .95f, 1f, .22f + .08f * Mathf.Sin(Time.time * 20));
                        else if (sim.Rising(o)) et = new Color(1f, .95f, .8f, .45f + .5f * (1 - o.abT / 1.1f));
                        else if (et == null && T.ghost) et = new Color(1, 1, 1, .8f);
                        if (es != null) DrawSprite(es, o.x, sy, 1.3f, ord, et);
                        else Draw(circle, C(T.skin ?? M.enemySkin), o.x, sy - 10, 30, 30, ord);
                        float top = sy - EnemyHeight(T) - 6, bw = Mathf.Min(84, 34 + 12 * sc * (T.big ? 1.4f : 1));
                        Bar(o.x, top, bw, o.hp / o.max, o.chip / o.max, C("#ff5a4d"));
                        if (o.armor > 0) Bar(o.x, top - 6, bw, o.armor / Mathf.Max(1, o.max * .25f), o.armor / Mathf.Max(1, o.max * .25f), C("#cfd8e3"));
                        break;
                }
            }

            if (sim.boss != null && sim.state != BattleState.Won)
            {
                var B = sim.boss;
                Color? bt = B.flash > 0 ? new Color(1.6f, 1.6f, 1.6f) : (Color?)null;
                Draw(glow, new Color(0, 0, 0, .4f), B.x, B.y + 2, 30 * B.sc, 10 * B.sc, 4);
                DrawBossCast(B);
                if (B.isBoss) DrawSprite(Art.Boss(B.bossIndex, frame), B.x, B.y, B.sc / 3.9f, 260, bt);
                else DrawSprite(Art.Elite(B.typeId, frame), B.x, B.y, B.sc / 2.6f, 260, bt);
                // Zayıf nokta: nabız atan hedef halkası (son saniyede yanıp söner)
                if (sim.Live && B.weakT > 0 && (B.weakT > .8f || Mathf.Repeat(Time.time * 8, 1) > .4f))
                {
                    float wy = B.y - 11 * B.sc, pu = 1 + .25f * Mathf.Sin(Time.time * 12);
                    Draw(circle, new Color(1f, .85f, .2f, .35f), B.x + B.weakX, wy, 44 * pu, 44 * pu, 262);
                    Draw(circle, new Color(1f, .9f, .3f, .9f), B.x + B.weakX, wy, 26, 26, 263);
                    Draw(circle, new Color(.9f, .15f, .1f, 1f), B.x + B.weakX, wy, 14, 14, 264);
                    Draw(square, new Color(1, 1, 1, .9f), B.x + B.weakX, wy, 30 * pu, 2, 265);
                    Draw(square, new Color(1, 1, 1, .9f), B.x + B.weakX, wy, 2, 30 * pu, 265);
                }
            }

            // Sürü: askerler + kahraman
            if (sim.state != BattleState.Lost)
            {
                int cnt = Mathf.Min(40, Mathf.CeilToInt(sim.Soldiers));
                float rad = sim.Radius;
                for (int i = cnt - 1; i >= 0; i--)
                {
                    float a = i * 2.39996f, rr = rad * Mathf.Sqrt((i + .5f) / Mathf.Max(1, cnt));
                    float sx = sim.x + Mathf.Cos(a) * rr, sy2 = Field.SQY + 4 + Mathf.Sin(a) * rr * .6f;
                    Draw(glow, Shade, sx, sy2 + 1, 18, 6, 4);
                    DrawSprite(Art.Soldier((int)(Time.time * 8 + i)), sx, sy2, 1.15f, 280 + (int)(sy2 - Field.SQY + 40), sim.chillT > 0 ? new Color(.72f, .88f, 1.15f) : (Color?)null);
                }
                Draw(glow, new Color(0, 0, 0, .38f), sim.x, Field.SQY + 3, 34, 11, 4);
                DrawSprite(Art.Hero(heroIndex, frame), sim.x, Field.SQY + 2, 1, 340);
            }

            int bi = 0;
            foreach (var b in sim.bullets)
            {
                bi++;
                // Görünüme özel mermi rengi (patlayıcı güç her zaman turuncu)
                string skc = skinId == 3 ? Skins.FestColors[(bi + (int)(b.x)) % Skins.FestColors.Length] : Skins.Bullet[skinId];
                var bc = sim.buffBlast > 0 ? C("#ff9a3a") : C(skc ?? sim.mods.weaponColor);
                Draw(glow, new Color(bc.r, bc.g, bc.b, .7f), b.x, b.y, 22, 26, 345);
                Draw(circle, bc, b.x, b.y, 5, 9, 346);
            }
            foreach (var e in sim.eb) DrawEnemyBullet(e);
            DrawHeroFx();
            foreach (var p in parts)
            {
                var pc = p.c; pc.a = Mathf.Clamp01(p.life / p.max);
                Draw(glow, pc, p.x, p.y, p.size * 2.4f, p.size * 2.4f, 350);
            }
            // Hayatta Kalma savunma kuleleri: yol kenarında, seviyeye göre büyür
            for (int side = 0; side < 2; side++)
            {
                int tl = side == 0 ? sim.turretL : sim.turretR;
                if (sim.tempTurretT > 0 && (sim.tempTurretT > 2 || Mathf.Repeat(Time.time * 6, 1) > .4f)) tl = Mathf.Max(tl, 2);   // Deniz'in geçici tareti (sönerken yanıp söner)
                if (tl <= 0) continue;
                var tw = Art.WallTower(Mathf.Clamp(tl, 1, 5));
                float dropY = (side == 0 ? sim.turretL : sim.turretR) > 0 ? 0 : TurretDropOffset;
                if (tw != null) DrawSprite(tw, side == 0 ? 26 : Field.W - 26, Field.SQY + 6 + dropY, .62f + .04f * tl, 10 + (int)(Field.SQY / 4) + 1);
                if (sim.tempTurretT > 0 && dropY == 0) Draw(glow, new Color(1f, .6f, .1f, Mathf.Repeat(Time.time * 3, 1) > .5f ? .9f : .3f), side == 0 ? 26 : Field.W - 26, Field.SQY - 46 * (.62f + .04f * tl), 12, 12, 12 + (int)(Field.SQY / 4));
            }
            Draw(vignette, Color.white, 180, 280, 430, 760, 355);
            if (flash > 0) Draw(square, new Color(.8f, .72f, 1f, flash * .35f), 180, 280, 400, 700, 360);

            for (int i = used; i < pool.Count; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }

        bool bestRecorded;
        /// <summary>Bestiyer: görülen türler ve öldürülenler kayda geçer (savaş başına bir kez).</summary>
        void RecordBestiary()
        {
            if (bestRecorded || sim == null || GameServices.Save == null) return;
            bestRecorded = true; Bestiary.Record(GameServices.Save.Data, sim);
        }

        void OnBattleEnd()
        {
            RecordBestiary();
            if (mode != null)
            {
                mode.OnEnd(sim);
                GameServices.Analytics?.LogEvent(AnalyticsEvent.LevelEnd, new Dictionary<string, object>
                    { { "level", level }, { "mode", mode.Id }, { "win", sim.state == BattleState.Won } });
                return;
            }
            if (sim.state == BattleState.Won)
            {
                if (GameServices.Save != null) { var after = Story.After(GameServices.Save.Data, level); if (after != null) DialogBox.Play(after, level, null); }
                Fails[level] = 0;
                completedThisSession++;
                if (GameServices.Save != null) { Daily.Add(GameServices.Save.Data, "clear"); if (sim.stars == 3) Daily.Add(GameServices.Save.Data, "stars3"); }
                GrantRewards();
            }
            else
            {
                Fails.TryGetValue(level, out int f); Fails[level] = f + 1;
            }
            GameServices.Analytics?.LogEvent(AnalyticsEvent.LevelEnd, new Dictionary<string, object>
                { { "level", level }, { "win", sim.state == BattleState.Won }, { "stars", sim.stars }, { "revived", sim.revived } });
        }

        int rwGold, rwIron, rwFood, rwGems;
        string dropText = "";
        void GrantRewards()
        {
            if (rewardGiven || GameServices.Save == null) return;
            rewardGiven = true;
            var d = GameServices.Save.Data;
            int idx = level - 1;
            bool first = d.stars[idx] == 0;
            var rw = Rewards.ForLevel(level, sim.stars, first, sim.mods, Daily.CurrentEvent());
            rwGold = rw.gold; rwIron = rw.iron; rwFood = rw.food; rwGems = rw.gems;
            dropText = "";
            if (sim.state == BattleState.Won)
            {
                firstClear = first;
                if (first) PlayReview.OnFirstClear(level);
                if (first)
                {
                    // İlk zafer kutlaması: konfeti + ses
                    Burst(Field.W / 2, Field.SQY - 260, 70, new[] { "#ffd23f", "#8be39d", "#ffffff", "#9fe8ff", "#ff6f91" }, 240, 170);
                    SoundFx.Play("power");
                }
                Offers.PiggyAdd(d, first);
                League.Add(d, first ? League.PtsLevelFirst : League.PtsLevelRepeat);
                dropText += Dil.F("\n<size=13><color=#ffb02e>Kumbara: {0}/{1} elmas</color></size>", d.piggy, Offers.PiggyCap);
                var drop = Gear.BattleDrop(d, level, new System.Random());
                if (drop != null) dropText += Dil.F("\n<color={0}><b>Yeni ekipman: {1} ({2})</b></color>", Gear.RarityColors[drop.rarity], Gear.Name(drop), Gear.RarityNames[drop.rarity]);
                // Patron sandığı: patron bölümünde ek altın; öfkelenen patrondan ek Epik şansı; son patron ilk zaferde Efsanevi verir
                if (level % 10 == 0)
                {
                    var rnd = new System.Random();
                    int chestGold = (int)(rwGold * (first ? 1f : .3f));
                    rwGold += chestGold;
                    dropText += Dil.F("\n<color=#ffd23f><b>Patron sandığı: +{0} altın</b></color>", chestGold);
                    var relic = BossRelics.OnBossWin(d, BossRelics.BossOfLevel(level));
                    if (relic != null)
                    {
                        dropText += Dil.F("\n<color=#ffb02e><b>Patron rozeti + ganimet: {0}</b></color>\n<size=12>{1}</size>", Gear.Name(relic), BossRelics.All[relic.relic - 1].perk);
                        SoundFx.Play("chest");
                    }
                    GearItem extra = null;
                    if (level >= Balance.MaxLevel && first) extra = new GearItem { id = ++d.gearSeq, slot = rnd.Next(3), rarity = 3 };
                    else if (sim.boss != null && sim.boss.phase > 0 && rnd.NextDouble() < (first ? .5 : .15)) extra = new GearItem { id = ++d.gearSeq, slot = rnd.Next(3), rarity = 2 };
                    if (extra != null)
                    {
                        Gear.AddToBag(d, extra);
                        dropText += Dil.F("\n<color={0}><b>Ek ganimet: {1} ({2})</b></color>", Gear.RarityColors[extra.rarity], Gear.Name(extra), Gear.RarityNames[extra.rarity]);
                    }
                }
            }
            d.stars[idx] = Mathf.Max(d.stars[idx], sim.stars);
            if (level < Balance.MaxLevel) d.unlocked = Mathf.Max(d.unlocked, level + 1);
            var w = GameServices.Wallet;
            w.Add(Currency.Gold, rwGold, "level"); w.Add(Currency.Iron, rwIron, "level"); w.Add(Currency.Food, rwFood, "level");
            if (rwGems > 0) w.Add(Currency.Diamonds, rwGems, "level");
            GameServices.Save.Save();
            rewardText = Dil.F("+{0} altın  +{1} demir  +{2} yiyecek", rwGold, rwIron, rwFood) + (rwGems > 0 ? Dil.F("  +{0} elmas", rwGems) : "") + (first ? "" : Dil.T("  (tekrar)")) + dropText;
        }

        /// <summary>Zafer ekranındaki görev notu: görev bittiyse ödülü üste almaya, ilk bölümlerde sıradaki üs görevine yönlendirir.</summary>
        string QuestNote(out bool toBase)
        {
            toBase = false;
            var d = GameServices.Save?.Data; if (d == null) return null;
            var q = Quests.Current(d); if (q == null) return null;
            if (Quests.Done(d)) { toBase = true; return Dil.T("<color=#ffd23f><b>Görev tamam!</b></color> Ödülünü üste al"); }
            if (firstClear && d.storyIndex < 12 && q.kind != "level" && q.kind != "stars")
            { toBase = true; return Dil.T("<color=#ffd23f><b>Sıradaki görev:</b></color> ") + q.text; }
            return null;
        }

        void DoubleRewards()
        {
            Shop.WatchAd(AdPlacement.DoubleReward, () =>
            {
                doubled = true;
                var w = GameServices.Wallet;
                w.Add(Currency.Gold, rwGold, "ad_double"); w.Add(Currency.Iron, rwIron, "ad_double"); w.Add(Currency.Food, rwFood, "ad_double");
                rewardText = Dil.F("+{0} altın  +{1} demir  +{2} yiyecek", rwGold * 2, rwIron * 2, rwFood * 2) + (rwGems > 0 ? Dil.F("  +{0} elmas", rwGems) : "") + Dil.T("  (2 kat)") + dropText;
            });
        }

        // ---------- Arayüz (geçici: OnGUI ile; sonra Unity UI ile değişecek) ----------
        GUIStyle label, big, btn;
        float gs;

        Vector2 ToGui(float px, float py)
        {
            var sp = cam.WorldToScreenPoint(W(px, py));
            return new Vector2(sp.x / gs, (Screen.height - sp.y) / gs);
        }

        void Text(Vector2 p, string s, Color c, GUIStyle st, float w = 160)
        {
            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, c.a * .8f); GUI.Label(new Rect(p.x - w / 2 + 1.5f, p.y - 12 + 1.5f, w, 26), s, st);
            GUI.color = c; GUI.Label(new Rect(p.x - w / 2, p.y - 12, w, 26), s, st);
            GUI.color = old;
        }

        void ScaledText(Vector2 p, string s, Color c, GUIStyle st, float scale, float w = 170)
        {
            if (Mathf.Abs(scale - 1) < .01f) { Text(p, s, c, st, w); return; }
            var m = GUI.matrix;
            GUI.matrix = m * Matrix4x4.TRS(new Vector3(p.x, p.y, 0), Quaternion.identity, new Vector3(scale, scale, 1)) * Matrix4x4.TRS(new Vector3(-p.x, -p.y, 0), Quaternion.identity, Vector3.one);
            Text(p, s, c, st, w);
            GUI.matrix = m;
        }

        GUIStyle bannerSt, bannerSubSt;
        void DrawBanner(float VW)
        {
            if (gateFlash > 0) GUI.DrawTexture(new Rect(0, 0, VW, 800), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(gateFlashCol.r, gateFlashCol.g, gateFlashCol.b, gateFlash * .22f), 0, 0);
            if (bannerText == null || bannerT > bannerDur) return;
            bannerSt ??= new GUIStyle(UiSkin.Big) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(40), richText = true };
            bannerSubSt ??= new GUIStyle(UiSkin.Label) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(16), richText = true };
            // Giriş: soldan kayar, ortada durur, sağa kayıp çıkar
            float t = bannerT, inT = .28f, outT = bannerDur - .3f;
            float ox = t < inT ? Mathf.Lerp(-VW, 0, 1 - Mathf.Pow(1 - t / inT, 3)) : t > outT ? Mathf.Lerp(0, VW, Mathf.Pow((t - outT) / .3f, 2)) : 0;
            float a = t > outT ? 1 - (t - outT) / .3f : 1;
            float y = 270;
            GUI.DrawTexture(new Rect(ox - 20, y - 46, VW + 40, 92 + (bannerSub != null ? 22 : 0)), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .55f * a), 0, 0);
            var bc = C(bannerColor); bc.a = a;
            GUI.DrawTexture(new Rect(ox - 20, y - 46, VW + 40, 3), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, bc, 0, 0);
            GUI.DrawTexture(new Rect(ox - 20, y + 43 + (bannerSub != null ? 22 : 0), VW + 40, 3), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, bc, 0, 0);
            float pulse = t < inT + .15f ? 1 + .25f * Mathf.Max(0, 1 - (t - inT) / .15f) * (t > inT ? 1 : 0) : 1;
            var old = GUI.color;
            var m = GUI.matrix; var pv = new Vector3(VW / 2 + ox, y, 0);
            GUI.matrix = m * Matrix4x4.TRS(pv, Quaternion.identity, new Vector3(pulse, pulse, 1)) * Matrix4x4.TRS(-pv, Quaternion.identity, Vector3.one);
            GUI.color = new Color(0, 0, 0, .8f * a); GUI.Label(new Rect(ox + 2, y - 28 + 2, VW, 60), $"<b>{bannerText}</b>", bannerSt);
            GUI.color = bc; GUI.Label(new Rect(ox, y - 28, VW, 60), $"<b>{bannerText}</b>", bannerSt);
            GUI.matrix = m;
            if (bannerSub != null) { GUI.color = new Color(1, 1, 1, a); GUI.Label(new Rect(ox, y + 30, VW, 30), bannerSub, bannerSubSt); }
            GUI.color = old;
        }

        void OnGUI()
        {
            if (sim == null || cam == null) return;
            gs = Screen.height / 800f;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(gs, gs, 1));
            float VW = Screen.width / gs;
            if (DialogBox.Draw(VW)) return;
            if (label == null)
            {
                label = new GUIStyle(UiSkin.Label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Access.Fs(16), wordWrap = false };
                big = new GUIStyle(UiSkin.Big);
                btn = UiSkin.Button;
            }

            // Nesne yazıları
            foreach (var o in sim.objs)
            {
                if (o.done) continue;
                float sy = sim.Osy(o); if (sy < -40 || sy > Field.H) continue;
                if (o.kind == ObjKind.Barrel) Text(ToGui(o.x, sy + 7), "+" + Mathf.CeilToInt(o.v - o.rel), Color.white, big);
                else if (o.kind == ObjKind.Power) Text(ToGui(o.x, sy + 15), o.pk == Power.Double ? Dil.T("ÇİFT") : o.pk == Power.Rapid ? Dil.T("HIZ") : Dil.T("PATLA"), Color.white, label);
                else if (o.kind == ObjKind.Board) Text(ToGui(o.x, sy - 4), "−" + Mathf.CeilToInt(o.v), Color.white, big);
                else if (o.kind == ObjKind.Gate)
                {
                    string gt = LevelGen.GateText(o);
                    Text(ToGui(o.x, sy), gt, LevelGen.GateGood(o) ? Color.white : Access.Cb ? C("#ffe0b8") : C("#ffd0d0"), gt.Length <= 5 ? big : label, 170);
                }
            }
            foreach (var f in sim.floats)
            {
                // Yazılar büyüyerek belirir, sonra söner
                var c = C(f.color); c.a = Mathf.Clamp01(f.life * 1.5f);
                float age = 1 - f.life, sc = age < .12f ? Mathf.Lerp(1.7f, 1f, age / .12f) : 1;
                ScaledText(ToGui(f.x, f.y), f.text, c, label, sc);
            }
            if (sim.state != BattleState.Lost)
            {
                var nc = Color.Lerp(Color.Lerp(Color.white, C("#8be39d"), countPop), C("#ff6a5a"), countHurt);
                ScaledText(ToGui(sim.x, Field.SQY + 34), BattleSim.Fmt(sim.n), nc, big, 1 + .45f * countPop * countPop + .2f * countHurt);
            }

            // Üst bilgi
            var M = BattleData.Maps[sim.map];
            Text(new Vector2(VW / 2, 22), mode != null ? mode.Title : Dil.F("Bölüm {0} · {1}", level, M.nameTr), mode != null ? C("#ffd23f") : Color.white, label, 400);
            if (mode != null && sim.Live)
            {
                string hud = mode.Hud(sim);
                if (!string.IsNullOrEmpty(hud)) Text(new Vector2(VW / 2, 112), hud, Color.white, label, 400);
            }
            float hpF = sim.hhp / Mathf.Max(1, sim.HeroMax);
            GUI.DrawTexture(new Rect(VW / 2 - 100, 40, 200, 10), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .6f), 0, 0);
            GUI.DrawTexture(new Rect(VW / 2 - 100, 40, 200 * hpF, 10), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, C("#8be39d"), 0, 0);
            if (sim.boss != null && sim.Live)
            {
                var B = sim.boss;
                Text(new Vector2(VW / 2, 66), (B.isBoss ? Dil.T("PATRON: ") : "") + B.name + (B.tired > 1.01f ? Dil.F("  <color=#8be39d>Yorgun ×{0:0.0}</color>", B.tired) : ""), C("#ffd23f"), label, 400);
                GUI.DrawTexture(new Rect(VW / 2 - 140, 82, 280, 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .6f), 0, 0);
                GUI.DrawTexture(new Rect(VW / 2 - 140, 82, 280 * Mathf.Clamp01(B.hp / B.max), 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, C("#ff5a4d"), 0, 0);
            }
            DrawBanner(VW);
            if (sim.Live) Tutorial.DrawBattle(sim, VW, (px, py) => ToGui(px, py));

            if (sim.Live && GUI.Button(new Rect(8, 8, 70, 36), mode != null ? Dil.T("Pes et") : Dil.T("Üs"), btn))
            {
                // Modda çıkış = yenilgi (kat/deneme hile ile tekrarlanmasın); sonuç ekranı açılır
                if (mode != null) { sim.ForceEnd(false); OnBattleEnd(); } else GoMenu();
                return;
            }

            if (mode != null && sim.Live && mode.DrawOverlay(this, VW)) return;
            // Yetenek butonu
            if (sim.Live)
            {
                GUI.enabled = sim.SkillReady;
                string sk = sim.SkillReady ? Dil.T("YETENEK") : sim.cd.ToString("0.0") + Dil.T(" sn");
                if (GUI.Button(new Rect(VW / 2 - 90, 800 - 90, 180, 64), sk, btn)) sim.UseSkill();
                GUI.enabled = true;
            }
            else DrawResult(VW);
        }

        void DrawResult(float VW)
        {
            if (mode != null) { mode.DrawResult(this, VW); return; }
            float pw = Mathf.Min(360, VW - 20), px = VW / 2 - pw / 2, py = 230;
            bool won = sim.state == BattleState.Won;
            var sd = GameServices.Save?.Data;
            Fails.TryGetValue(level, out int nf);
            bool boostOffer = !won && sd != null && nf >= Offers.BoostOfferFails && !Offers.BoostActive(sd);
            bool toBase = false; string note = won ? QuestNote(out toBase) : null;
            GUI.Box(new Rect(px, py, pw, (boostOffer ? 470 : 330) + (note != null ? 30 : 0)), "", UiSkin.Card);
            Text(new Vector2(VW / 2, py + 34), won ? (firstClear && level < Balance.MaxLevel ? Dil.F("Bölüm {0} tamam!  {1}. bölüm açıldı", level, level + 1) : Dil.F("Bölüm {0} tamam", level)) : Dil.T("Yenildin"), won ? C("#8be39d") : C("#ff8a80"), firstClear ? new GUIStyle(big) { fontSize = Mathf.Max(18, big.fontSize - 6) } : big, pw);
            if (won)
            {
                Text(new Vector2(VW / 2, py + 76), new string('★', sim.stars) + new string('☆', 3 - sim.stars), C("#ffd23f"), big, pw);
                GUI.Label(new Rect(px + 12, py + 96, pw - 24, 44), rewardText, new GUIStyle(label) { wordWrap = true, fontSize = Access.Fs(13), richText = true });
                float by = py + 140;
                if (note != null) { GUI.Label(new Rect(px + 12, by, pw - 24, 26), note, new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(14), richText = true, wordWrap = false, clipping = TextClipping.Clip }); by += 30; }
                if (!doubled && GUI.Button(new Rect(px + 20, by, pw - 40, 50), Dil.T("▶ Ödülü 2 katına çıkar (reklam)"), UiSkin.ButtonGold)) DoubleRewards();
                by += 60;
                if (level < Balance.MaxLevel && GUI.Button(new Rect(px + 20, by, pw - 40, 50), Dil.T("Sonraki bölüm"), btn))
                {
                    if (completedThisSession % 3 == 0) Shop.MaybeShowInterstitial(AdPlacement.LevelEnd);
                    StartLevel(level + 1);
                }
                by += 60;
                if (GUI.Button(new Rect(px + 20, by, (pw - 50) / 2, 50), Dil.T("Tekrar oyna"), btn)) StartLevel(level);
                if (GUI.Button(new Rect(px + 30 + (pw - 50) / 2, by, (pw - 50) / 2, 50), Dil.T("Üsse dön"), toBase ? UiSkin.ButtonGold : btn)) GoMenu();
            }
            else
            {
                Text(new Vector2(VW / 2, py + 80), Dil.T("Kahramanın düştü."), Color.white, label, pw);
                float by = py + 120;
                if (sim.CanRevive && GUI.Button(new Rect(px + 20, by, pw - 40, 56), Dil.T("▶ İkinci şans (reklam izle)"), UiSkin.ButtonGold))
                    Shop.WatchAd(AdPlacement.SecondChance, () => sim.Revive());
                by += 70;
                if (GUI.Button(new Rect(px + 20, by, (pw - 50) / 2, 50), Dil.T("Tekrar dene"), btn)) StartLevel(level);
                if (GUI.Button(new Rect(px + 30 + (pw - 50) / 2, by, (pw - 50) / 2, 50), Dil.T("Üsse dön"), btn)) GoMenu();
                if (boostOffer)
                {
                    // Takıldı: güç takviyesi öner (reklamla küçük, elmasla büyük)
                    by += 64;
                    Text(new Vector2(VW / 2, by + 8), Dil.T("Zorlanıyor musun? Güç takviyesi al:"), C("#ffd23f"), label, pw);
                    by += 26;
                    int adLeft = Offers.AdLeft(sd, "boost");
                    GUI.enabled = adLeft > 0;
                    if (GUI.Button(new Rect(px + 20, by, pw - 40, 50), adLeft > 0 ? Dil.F("▶ Reklam izle: +%{0:0} hasar, +{1} asker (1 savaş)", Offers.AdBoostDmg * 100, Offers.AdBoostSoldiers) : Dil.T("Bugünkü reklam hakkı bitti"), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(13) }))
                        Shop.WatchAd(AdPlacement.PowerBoost, () => { Offers.AdUsed(sd, "boost"); Offers.GiveBoost(sd, Offers.AdBoostDmg, Offers.AdBoostSoldiers, 1); GameServices.Save.Save(); StartLevel(level); });
                    GUI.enabled = true;
                    by += 58;
                    if (GUI.Button(new Rect(px + 20, by, pw - 40, 50), Dil.F("{0} elmas: +%{1:0} hasar, +{2} asker ({3} savaş)", Offers.BoostGems, Offers.GemBoostDmg * 100, Offers.GemBoostSoldiers, Offers.GemBoostBattles), new GUIStyle(btn) { fontSize = Access.Fs(13) }))
                    {
                        if (GameServices.Wallet.Spend(Currency.Diamonds, Offers.BoostGems, "power_boost"))
                        { Offers.GiveBoost(sd, Offers.GemBoostDmg, Offers.GemBoostSoldiers, Offers.GemBoostBattles); GameServices.Save.Save(); StartLevel(level); }
                        else sim.AddFloat(Field.W / 2, Field.SQY - 60, Dil.T("Yeterli elmas yok"), "#ff8a80");
                    }
                }
            }
        }
    }
}
