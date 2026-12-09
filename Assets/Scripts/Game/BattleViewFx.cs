using SuruSavasi.Core;
using System.Collections.Generic;
using SuruSavasi.Core.Battle;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Kahraman yetenekleri, zombi türü yetenekleri ve patron özel saldırılarının görsel efektleri.</summary>
    public partial class BattleView
    {
        // Çizimdeki boylar (hücre pikseli, Tools/artgen/gen_chars.py HEIGHT ile aynı)
        internal static readonly Dictionary<string, float> TypeH = new Dictionary<string, float>
        {
            { "walker", 104 }, { "runner", 98 }, { "spitter", 100 }, { "armored", 110 }, { "splitter", 106 }, { "brute", 150 },
            { "wraith", 112 }, { "giant", 184 }, { "mummy", 106 }, { "frost", 106 }, { "ember", 104 }, { "toxic", 104 },
        };
        /// <summary>Düşmanın ekrandaki boyu (oyun pikseli; çizim 1,3 kat büyütülür).</summary>
        static float EnemyHeight(EnemyType T) => (TypeH.TryGetValue(T.id, out var h) ? h : 104) * .65f;

        static readonly string[] Purple = { "#b28cff", "#e2d4ff", "#7a4dff" }, Gold = { "#ffd23f", "#fff3b8", "#ffffff" }, Fire = { "#ff9a3a", "#ffd23f", "#ff5a2a" },
            Acid = { "#b6ff5a", "#7ad13a", "#e9ff9a" }, Ice = { "#bfeaff", "#ffffff", "#7fd0ff" }, Smoke = { "#3d3a55", "#6a5a8a", "#1c1a2e" }, Dust = { "#c9b48a", "#8a7458", "#e8dcc0" };

        /// <summary>Yeni olay efektleri. true: olay burada işlendi.</summary>
        bool AbilityFx(string k, float x, float y)
        {
            switch (k)
            {
                // ---- Kahramanlar ----
                case "sk_ayaz":
                    AddRing(x, y - 10, 10, 420, .7f, "#b28cff", 1.2f); AddRing(x, y - 10, 10, 260, .5f, "#ffffff");
                    Implode(x, y - 20, 40, Purple, 230, .5f); return true;
                case "sk_kaya":
                    AddRing(x, y - 6, 20, 300, .6f, "#ffd23f", 1.3f);
                    Burst(x, y - 10, 30, new[] { "#8be39d", "#ffffff", "#ffd23f" }, 90, 140); return true;
                case "sk_mira":
                    for (int i = 0; i < 12; i++) Burst(24 + i * (Field.W - 48) / 11f, Field.SQY + 6, 4, Gold, 50, 60);
                    AddRing(x, y - 10, 10, 200, .4f, "#ffd23f"); return true;
                case "sk_deniz": turretDrop = .45f; return true;
                case "sk_cem": diceT = 1.1f; diceFace = Mathf.Clamp(sim.lastDice, 1, 6); return true;

                // ---- Zombi türleri ----
                case "rage": Burst(x, y - 40, 10, new[] { "#ff3b30", "#ff8a80" }, 60, 40); return true;
                case "dash": Burst(x, y, 10, Dust, 70, 20); return true;
                case "phase": Burst(x, y - 30, 14, new[] { "#8fe6ff", "#ffffff" }, 50, 30); return true;
                case "mrise":
                    SoundFx.Play("boss"); Implode(x, y - 30, 26, new[] { "#d8c9a0", "#ffd25a", "#fff3d0" }, 60, .6f);
                    AddRing(x, y - 6, 8, 70, .6f, "#ffd25a"); return true;
                case "eburst":
                    SoundFx.Play("boom"); shake = Mathf.Max(shake, 4); Burst(x, y - 20, 34, Fire, 160, 60); AddRing(x, y - 10, 10, 90, .35f, "#ff9a3a", 1.4f); return true;
                case "armor": SoundFx.Play("board"); Burst(x, y - 30, 18, new[] { "#cfd8e3", "#8a96a3", "#ffffff" }, 120, 60); return true;
                case "split": Burst(x, y - 20, 24, new[] { "#d48cff", "#b57fcf", "#ff8af0" }, 120, 40); return true;
                case "aura": return true;   // sürekli çiziliyor
                case "eheal": Burst(x, y - 30, 3, new[] { "#b6ff5a", "#ffffff" }, 30, 60); return true;
                case "stomp": shake = Mathf.Max(shake, 3); AddRing(x, y, 10, 80, .4f, "#d8d0b0", 1.5f); Burst(x, y, 12, Dust, 90, 20); return true;
                case "splash": Burst(x, y, 12, Acid, 80, 30); return true;
                case "chill": SoundFx.Play("hit"); Burst(x, y - 20, 20, Ice, 100, 30); return true;
                case "shieldblock": Burst(x, y, 8, new[] { "#ffd23f", "#7fd0ff", "#ffffff" }, 70, 10); return true;
                case "chip": Burst(x, y, 4, new[] { "#ffffff", "#c9b48a" }, 50, 10); return true;

                // ---- Patronlar ----
                case "cast":
                    SoundFx.Play("boss"); shake = Mathf.Max(shake, 3);
                    if (sim.boss != null) Implode(x, y - 12 * sim.boss.sc, 24, new[] { "#ffb02e", "#ffffff", sim.boss.color }, 90, .7f);
                    return true;
                case "bs0": SoundFx.Play("spit"); Burst(x, y, 14, new[] { "#2a2630", "#c0303a" }, 80, 20); return true;
                case "bs1": SoundFx.Play("roar"); return true;
                case "bs2": Burst(x, y - 40, 20, Acid, 100, 60); return true;
                case "bs3": SoundFx.Play("spit"); Burst(x, y, 30, Ice, 140, 10); return true;
                case "bs4": SoundFx.Play("roar"); return true;
                case "grave": Burst(x, y, 16, new[] { "#6a5a44", "#3a3024", "#b6ff5a" }, 90, 60); AddRing(x, y, 6, 40, .4f, "#b6ff5a"); return true;
                case "bs5": SoundFx.Play("boom"); shake = Mathf.Max(shake, 5); Burst(x, y + 20, 40, Fire, 180, 20); Banner(Dil.T("ATEŞ DUVARI"), Dil.T("Boşluğa kaç!"), "#ff9a3a", 1.2f); return true;
                case "bs6": SoundFx.Play("hit"); Burst(x, y, 20, new[] { "#ff5a4d", "#ffffff" }, 120, 10); return true;
                case "bs7": SoundFx.Play("spit"); Burst(x, y + 10, 30, Acid, 120, 10); return true;
                case "bs8": return true;
                case "blink": SoundFx.Play("power"); Burst(x, y - 30, 30, Smoke, 110, 30); AddRing(x, y - 20, 10, 80, .35f, "#b28cff"); return true;
                case "bs9": SoundFx.Play("roar"); return true;
                case "haz_lane":
                    SoundFx.Play("boom"); shake = Mathf.Max(shake, 10);
                    Burst(x, Field.SQY, 40, new[] { "#8a6a44", "#ff9a3a", "#3a2a1a" }, 170, 80); AddRing(x, Field.SQY, 10, 110, .4f, "#ff9a3a", 1.4f); return true;
                case "haz_poison": SoundFx.Play("spit"); Burst(x, y, 16, new[] { "#a46fd0", "#e2b8ff", "#b6ff5a" }, 90, 40); return true;
                case "haz_void": SoundFx.Play("power"); AddRing(x, y, 120, 10, .5f, "#b28cff", 1.2f); return true;
            }
            return false;
        }

        void TickFx(float dt)
        {
            foreach (var r in rings) r.t += dt;
            rings.RemoveAll(r => r.t >= r.dur);
            if (turretDrop > 0)
            {
                turretDrop -= dt;
                if (turretDrop <= 0)
                {
                    shake = Mathf.Max(shake, 5); SoundFx.Play("board");
                    for (int s = 0; s < 2; s++) { float tx0 = s == 0 ? 26 : Field.W - 26; Burst(tx0, Field.SQY + 6, 16, Dust, 110, 30); AddRing(tx0, Field.SQY + 6, 6, 60, .35f, "#ffb02e"); }
                }
            }
            diceT = Mathf.Max(0, diceT - dt);
            if (sim == null) return;
            foreach (var e in sim.eb)
            {
                if (e.kind == "wave" && Random.value < dt * 30) Burst(e.x + (Random.value - .5f) * 50, e.y - 4, 1, Dust, 30, 30);
                else if (e.kind == "fire" && Random.value < dt * 10) Burst(e.x, e.y - 8, 1, Fire, 30, 50);
            }
            foreach (var h in sim.hazards)
                if (h.kind == "void" && h.arm <= 0 && Random.value < dt * 30) Implode(h.x, h.y, 2, Purple, 90, .5f);
            if (sim.chillT > 0 && Random.value < dt * 12) Burst(sim.x + (Random.value - .5f) * sim.Radius * 2, Field.SQY - 10, 1, Ice, 20, 30);
            NewTypeBanner();
        }

        /// <summary>Tür ilk kez yaklaşınca yeteneğini anlatan kısa başlık (oyuncu başına bir kez).</summary>
        void NewTypeBanner()
        {
            if (!sim.Live || (bannerText != null && bannerT < bannerDur)) return;
            if (seenTypes == null)
            {
                seenTypes = new HashSet<string>();
                foreach (var id in Art.EnemyOrder) if (PlayerPrefs.GetInt("seen_" + id, 0) == 1) seenTypes.Add(id);
            }
            foreach (var o in sim.objs)
            {
                if (o.done || o.kind != ObjKind.Enemy || o.type == null || seenTypes.Contains(o.type.id)) continue;
                float sy = sim.Osy(o); if (sy < 60 || sy > Field.SQY - 60) continue;
                seenTypes.Add(o.type.id); PlayerPrefs.SetInt("seen_" + o.type.id, 1);
                if (BattleSim.AbilityText.TryGetValue(o.type.id, out var txt)) Banner(o.type.nameTr, txt, "#ffb02e", 2.2f);
                break;
            }
        }

        /// <summary>Yerdeki tehlikeler: uyarı çizgileri, birikintiler, kara delik.</summary>
        void DrawHazards()
        {
            float tm = Time.time;
            foreach (var h in sim.hazards)
            {
                float armF = h.armMax > 0 ? Mathf.Clamp01(1 - h.arm / h.armMax) : 1, pulse = .5f + .5f * Mathf.Sin(tm * 14), fade = Mathf.Clamp01(h.life / .5f);
                switch (h.kind)
                {
                    case "lane":
                        if (h.arm > 0)
                        {
                            Draw(square, new Color(1f, .15f, .1f, .1f + .12f * pulse), h.x, 300, h.r * 2, 560, 6);
                            Draw(square, new Color(1f, .25f, .2f, .8f), h.x - h.r, 300, 2, 560, 7);
                            Draw(square, new Color(1f, .25f, .2f, .8f), h.x + h.r, 300, 2, 560, 7);
                            Draw(square, new Color(1f, .3f, .2f, .35f), h.x, 300, h.r * 2 * armF, 560, 7);
                        }
                        else
                        {
                            Draw(glow, new Color(1f, .55f, .2f, .7f * fade), h.x, 300, 40, 600, 6);
                            Draw(square, new Color(.12f, .06f, .04f, .85f * fade), h.x, 300, 6, 560, 7);
                        }
                        break;
                    case "poison":
                    case "acid":
                    {
                        bool ac = h.kind == "acid"; var col = ac ? new Color(.55f, 1f, .25f) : new Color(.7f, .35f, .95f);
                        if (h.arm > 0)
                        {
                            float rr = h.r * 2 * (1.8f - .8f * armF);
                            Draw(ring, new Color(1f, .3f, .3f, .9f), h.x, h.y, rr, rr * .55f, 7);
                            Draw(circle, new Color(col.r, col.g, col.b, .15f + .1f * pulse), h.x, h.y, h.r * 2, h.r * 1.1f, 6);
                        }
                        else
                        {
                            Draw(glow, new Color(col.r, col.g, col.b, .65f * fade), h.x, h.y, h.r * 2.8f, h.r * 1.4f, 5);
                            Draw(circle, new Color(col.r * .6f, col.g * .6f, col.b * .6f, .55f * fade), h.x, h.y, h.r * 1.9f, h.r * .95f, 6);
                            for (int b = 0; b < 4; b++)
                            {
                                float ph = Mathf.Repeat(tm * 1.3f + b * .27f + h.x * .01f, 1);
                                Draw(circle, new Color(Mathf.Min(1, col.r + .3f), Mathf.Min(1, col.g + .2f), Mathf.Min(1, col.b + .3f), (1 - ph) * fade), h.x + Mathf.Sin(b * 2.3f) * h.r * .6f, h.y + Mathf.Cos(b * 1.7f) * h.r * .2f, 3 + ph * 4, 3 + ph * 4, 7);
                            }
                        }
                        break;
                    }
                    case "void":
                        if (h.arm > 0) { float rr = h.r * 2 * armF; Draw(ring, new Color(.7f, .4f, 1f, .9f), h.x, h.y, rr, rr * .55f, 7); }
                        else
                        {
                            Draw(glow, new Color(.55f, .25f, 1f, .7f * fade), h.x, h.y, h.r * 3.2f, h.r * 1.8f, 5);
                            Draw(circle, new Color(.03f, 0, .08f, .9f * fade), h.x, h.y, h.r * 1.3f, h.r * .72f, 6);
                            float sp = tm * 300;
                            Draw(ring, new Color(.8f, .55f, 1f, .9f * fade), h.x, h.y, h.r * 1.8f, h.r, 7, sp % 360);
                            Draw(ring, new Color(1f, .8f, 1f, .5f * fade), h.x, h.y, h.r * 1.1f, h.r * .6f, 7, -sp % 360);
                        }
                        break;
                }
            }
        }

        void DrawEnemyBullet(EnemyBullet e)
        {
            var ec = C(e.color); float t = e.t;
            switch (e.kind)
            {
                case "rock":
                    Draw(glow, Shade, e.x, e.y + 8, 20, 6, 346);
                    Draw(circle, new Color(.25f, .18f, .1f), e.x, e.y, 21, 20, 347);
                    Draw(circle, C("#9a7a55"), e.x - 1, e.y - 1, 17, 16, 348);
                    Draw(circle, new Color(.4f, .3f, .2f), e.x + Mathf.Cos(t * 9) * 4, e.y + Mathf.Sin(t * 9) * 4, 5, 5, 349);
                    if (e.hp < 3) Draw(square, new Color(.2f, .14f, .08f), e.x, e.y, 12, 1.5f, 349, 40 * e.hp);
                    break;
                case "wave":
                    Draw(glow, new Color(ec.r, ec.g, ec.b, .55f), e.x, e.y, e.r * 2.6f, 30, 347);
                    for (int k = -3; k <= 3; k++) Draw(glow, new Color(1, .95f, .85f, .7f), e.x + k * e.r * .3f, e.y + Mathf.Abs(k) * 2.5f, 14, 10, 348);
                    break;
                case "hat":
                {
                    float sw = Mathf.Abs(Mathf.Cos(t * 14));
                    Draw(glow, new Color(.6f, .1f, .15f, .5f), e.x, e.y, 40, 40, 347);
                    Draw(square, new Color(.1f, .09f, .12f), e.x, e.y + 5, 6 + 22 * sw, 5, 348);
                    Draw(square, new Color(.14f, .13f, .17f), e.x, e.y - 3, 4 + 12 * sw, 14, 348);
                    Draw(square, new Color(.7f, .15f, .2f), e.x, e.y + 1, 4 + 12 * sw, 3, 349);
                    break;
                }
                case "fire":
                {
                    float fl = 1 + .15f * Mathf.Sin(t * 20 + e.x);
                    Draw(glow, new Color(1f, .45f, .1f, .85f), e.x, e.y - 6, 30 * fl, 44 * fl, 347);
                    Draw(glow, new Color(1f, .85f, .3f, .95f), e.x, e.y, 14, 22 * fl, 348);
                    break;
                }
                case "slash":
                {
                    float rot = Mathf.Atan2(-e.vy, e.vx) * Mathf.Rad2Deg + 90;
                    Draw(glow, new Color(1f, .25f, .2f, .65f), e.x, e.y, 48, 26, 347, rot);
                    Draw(square, new Color(1f, .95f, .95f, .95f), e.x, e.y, 36, 3, 348, rot);
                    break;
                }
                case "dagger":
                {
                    float rot = Mathf.Atan2(-e.vy, e.vx) * Mathf.Rad2Deg;
                    Draw(glow, new Color(ec.r, ec.g, ec.b, .6f), e.x, e.y, 22, 12, 347, rot);
                    Draw(square, new Color(.9f, .9f, 1f), e.x, e.y, 15, 3, 348, rot);
                    break;
                }
                case "ice":
                    Draw(glow, new Color(.6f, .9f, 1f, .75f), e.x, e.y, 26, 26, 347);
                    Draw(square, new Color(.85f, .97f, 1f), e.x, e.y, 9, 9, 348, 45 + t * 200);
                    break;
                case "acid":
                    Draw(glow, new Color(ec.r, ec.g, ec.b, .7f), e.x, e.y, 28, 28, 347);
                    Draw(circle, ec, e.x, e.y, 10, 12, 348);
                    Draw(circle, new Color(ec.r, ec.g, ec.b, .6f), e.x - e.vx * .04f, e.y - e.vy * .04f, 6, 6, 348);
                    break;
                case "fireball":
                    Draw(glow, new Color(1f, .5f, .15f, .85f), e.x, e.y, 32, 32, 347);
                    Draw(circle, new Color(1f, .9f, .5f), e.x, e.y, 9, 9, 348);
                    Draw(glow, new Color(1f, .4f, .1f, .5f), e.x - e.vx * .05f, e.y - e.vy * .05f, 16, 16, 347);
                    break;
                case "spirit":
                    Draw(glow, new Color(ec.r, ec.g, ec.b, .6f + .3f * Mathf.Sin(t * 16)), e.x, e.y, 30, 30, 347);
                    Draw(circle, Color.white, e.x, e.y, 7, 7, 348);
                    break;
                default:
                    Draw(glow, new Color(ec.r, ec.g, ec.b, .75f), e.x, e.y, 30, 30, 347);
                    Draw(circle, ec, e.x, e.y, 9, 9, 348);
                    break;
            }
        }

        /// <summary>Düşmanın üstündeki yetenek işaretleri (çizimden önce/sonra).</summary>
        void DrawEnemyFx(BattleObj o, float sy, int ord, Sprite es)
        {
            var T = o.type; float hgt = EnemyHeight(T), tm = Time.time;
            if (T.id == "runner" && o.ab > 0 && es != null)
            {
                DrawSprite(es, o.x, sy - 16, 1.3f, ord - 1, new Color(1, .85f, .6f, .35f));
                DrawSprite(es, o.x, sy - 32, 1.3f, ord - 2, new Color(1, .85f, .6f, .15f));
            }
            if (T.id == "toxic")
            {
                float pu = Mathf.Repeat(tm * .9f + o.seed * .13f, 1), d = 40 + 100 * pu;
                Draw(ring, new Color(.6f, 1f, .3f, .55f * (1 - pu)), o.x, sy - 4, d, d * .5f, 5);
            }
            if (T.id == "walker" && o.ab > 0)
                Draw(glow, new Color(1f, .15f, .1f, .7f + .3f * Mathf.Sin(tm * 10)), o.x, sy - hgt * .78f, 26, 14, ord + 1);
            if (o.stun > 0)
                for (int k = 0; k < 3; k++)
                    Draw(glow, new Color(.75f, .55f, 1f, .9f), o.x + Mathf.Cos(tm * 6 + k * 2.1f) * 13, sy - hgt - 4 + Mathf.Sin(tm * 6 + k * 2.1f) * 4, 9, 9, ord + 1);
            if (sim.Rising(o))
                Draw(glow, new Color(1f, .82f, .35f, .5f + .3f * Mathf.Sin(tm * 12)), o.x, sy - hgt * .5f, 60, hgt * 1.2f, ord - 1);
            if (T.id == "wraith" && sim.Phased(o))
                Draw(glow, new Color(.55f, .9f, 1f, .35f), o.x, sy - hgt * .5f, 56, hgt, ord + 1);
        }

        /// <summary>Kahraman yetenek efektleri: Kaya'nın kalkanı, Cem'in zarı, şok halkaları, buz.</summary>
        void DrawHeroFx()
        {
            float tm = Time.time, rad = sim.Radius;
            if (sim.shieldT > 0 && sim.state != BattleState.Lost)
            {
                float a = Mathf.Min(1, sim.shieldT) * (sim.shieldT > .7f || Mathf.Repeat(tm * 8, 1) > .4f ? 1 : .3f);
                float w = rad * 2.4f + 70, h = rad * 1.5f + 56;
                Draw(glow, new Color(.4f, .75f, 1f, .28f * a), sim.x, Field.SQY - 8, w * 1.1f, h * 1.1f, 343);
                Draw(ring, new Color(1f, .86f, .35f, (.7f + .2f * Mathf.Sin(tm * 9)) * a), sim.x, Field.SQY - 8, w, h, 344);
                Draw(ring, new Color(.6f, .85f, 1f, .5f * a), sim.x, Field.SQY - 8, w * .9f, h * .9f, 344, tm * 40 % 360);
            }
            foreach (var r in rings)
            {
                float f = r.t / r.dur, e = 1 - (1 - f) * (1 - f), d = Mathf.Lerp(r.r0, r.r1, e) * 2;
                Draw(ring, new Color(r.c.r, r.c.g, r.c.b, (1 - f) * .9f), r.x, r.y, d * r.thick, d * .6f * r.thick, 349);
            }
            if (diceT > 0)
            {
                float y = Field.SQY - 118 - Mathf.Abs(Mathf.Sin(diceT * 9)) * (diceT > .45f ? 14 : 0);
                bool spin = diceT > .45f; float rot = spin ? diceT * 1300 % 360 : 0, s = spin ? 34 : 34 + 10 * Mathf.Clamp01((.45f - diceT) * 6) * (diceT > .3f ? 1 : 0) + 4;
                int face = spin ? 1 + (int)(Mathf.Repeat(tm * 14, 1) * 6) : diceFace;
                Draw(glow, new Color(1f, .85f, .2f, .5f), sim.x, y, s * 2.2f, s * 2.2f, 351);
                Draw(square, new Color(.12f, .1f, .1f), sim.x, y, s + 5, s + 5, 352, rot);
                Draw(square, Color.white, sim.x, y, s, s, 353, rot);
                if (!spin) DrawPips(sim.x, y, s, face);
            }
        }

        void DrawPips(float cx, float cy, float s, int face)
        {
            float o = s * .28f, p = s * .2f;
            var col = face == 6 ? new Color(.85f, .1f, .1f) : new Color(.1f, .1f, .12f);
            void P(float dx, float dy) => Draw(circle, col, cx + dx * o, cy + dy * o, p, p, 354);
            if (face % 2 == 1) P(0, 0);
            if (face >= 2) { P(-1, -1); P(1, 1); }
            if (face >= 4) { P(1, -1); P(-1, 1); }
            if (face == 6) { P(-1, 0); P(1, 0); }
        }

        /// <summary>Patron özel saldırı hazırlığı: parlama ve ünlem.</summary>
        void DrawBossCast(BossState B)
        {
            if (B.castT <= 0) return;
            float pu = .5f + .5f * Mathf.Sin(Time.time * 18), top = B.y - 36 * B.sc;
            Draw(glow, new Color(1f, .6f, .15f, .35f + .3f * pu), B.x, B.y - 18 * B.sc, 60 * B.sc, 50 * B.sc, 259);
            Draw(circle, new Color(.1f, .05f, .02f, .8f), B.x, top - 22, 22, 22, 266);
            Draw(square, new Color(1f, .82f, .2f), B.x, top - 25, 4, 10, 267);
            Draw(square, new Color(1f, .82f, .2f), B.x, top - 16, 4, 4, 267);
        }

        /// <summary>Deniz'in taretleri gökten iner.</summary>
        float TurretDropOffset => turretDrop > 0 ? -Mathf.Pow(turretDrop / .45f, 2) * 240 : 0;
    }
}
