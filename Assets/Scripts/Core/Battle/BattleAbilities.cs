using System;
using System.Collections.Generic;

namespace SuruSavasi.Core.Battle
{
    /// <summary>Kahramanların yetenek ekleri, her zombi türünün ve her patronun özel saldırısı.
    /// Görünüm (BattleView) Fx olaylarıyla ve buradaki durumları okuyarak efekt çizer.</summary>
    public partial class BattleSim
    {
        public readonly List<Hazard> hazards = new List<Hazard>();
        public float shieldT, chillT;   // Kaya'nın kalkanı, buz mermisinin ateşi yavaşlatması
        int fireGroup;
        public readonly int[] killsByType = new int[BattleData.TypeOrder.Length];   // Bestiyer: bu savaşta öldürülenler
        public int seenMask;                                                        // Bestiyer: bu savaşta görülen türler
        public float specRate = 1f;                                                 // Kâbus: patron özel saldırı sıklığı

        public static readonly string[] BossSpecialNames =
            { Dil.T("ŞAPKA BUMERANGI"), Dil.T("YER YARIĞI"), Dil.T("ZEHİR YAĞMURU"), Dil.T("BUZ NEFESİ"), Dil.T("ÖLÜLERİ ÇAĞIR"), Dil.T("ATEŞ DUVARI"), Dil.T("KARA KILIÇ"), Dil.T("KUSMA"), Dil.T("GÖLGE ADIMI"), Dil.T("KARA DELİK") };

        /// <summary>Tür ilk kez görününce oyuncuya gösterilen kısa açıklama.</summary>
        public static readonly Dictionary<string, string> AbilityText = new Dictionary<string, string>
        {
            { "walker", Dil.T("Öfke: canı yarıya inince hızlanır") },
            { "runner", Dil.T("Atılma: ara ara ileri fırlar") },
            { "spitter", Dil.T("Asit: önüne yakıcı birikinti tükürür, kenara kaç") },
            { "armored", Dil.T("Zırh: hasarın yarısını emer. Yetenek zırhı kırar") },
            { "splitter", Dil.T("Bölünme: ölünce iki küçük zombiye ayrılır") },
            { "brute", Dil.T("Kaya: iri kaya atar, 3 kurşunla düşer") },
            { "wraith", Dil.T("Hayalet: ara ara görünmez olur, kurşun geçer") },
            { "giant", Dil.T("Yer sarsıntısı: durdurulamaz dalga, yana kaç") },
            { "mummy", Dil.T("Diriliş: ilk ölümde bir kez ayağa kalkar") },
            { "frost", Dil.T("Buz: isabet ederse ateşin yavaşlar") },
            { "ember", Dil.T("Alev: yakında ölürse patlar, uzaktan vur") },
            { "toxic", Dil.T("Zehir aurası: yanındaki zombileri iyileştirir, önce onu vur") },
        };

        /// <summary>Kuşanılan patron ganimeti (bkz. Meta.BossRelics).</summary>
        public bool Relic(int i) => (mods.relics & (1 << i)) != 0;

        /// <summary>Ganimetlere göre düşman mermisi hasar çarpanı.</summary>
        float ShotMul(string kind) =>
            kind == "wave" && Relic(1) ? .5f : (kind == "fire" || kind == "fireball") && Relic(5) ? .5f : kind == "dagger" && Relic(8) ? .5f : 1f;

        public bool Phased(BattleObj o) => o.type != null && o.type.id == "wraith" && (o.abT % 4f) > 3.35f;
        public bool Rising(BattleObj o) => o.revived && o.abT > 0 && o.type != null && o.type.id == "mummy";
        public bool Untouchable(BattleObj o) => (Phased(o) && !Relic(8)) || Rising(o);

        void InitEnemy(BattleObj o)
        {
            if (o.init) return;
            o.init = true;
            int ti = BattleData.TypeIndex(o.type.id); if (ti >= 0) seenMask |= 1 << ti;
            switch (o.type.id)
            {
                case "armored": o.armor = o.max * .25f; break;
                case "runner": o.abT = .8f + Rand * 1.6f; break;
                case "wraith": o.abT = Rand * 2.5f; break;
                case "toxic": o.abT = .5f + Rand * .5f; break;
            }
        }

        /// <summary>Türe özel davranış. Dönen değer hız çarpanıdır (0: duruyor).</summary>
        float EnemyTick(BattleObj o, float sy, float dt)
        {
            InitEnemy(o);
            switch (o.type.id)
            {
                case "walker":
                    if (o.ab == 0 && o.hp < o.max * .5f) { o.ab = 1; Emit("rage", o.x, sy); }
                    return o.ab > 0 ? 1.35f : 1f;
                case "runner":
                    if (o.ab > 0) { o.ab -= dt; return 2.2f; }
                    o.abT -= dt;
                    if (o.abT <= 0 && sy > 20 && sy < Field.SQY - 170) { o.ab = .4f; o.abT = 3f + Rand * 1.5f; Emit("dash", o.x, sy); }
                    return 1f;
                case "wraith":
                {
                    bool was = Phased(o); o.abT += dt;
                    if (!was && Phased(o)) Emit("phase", o.x, sy);
                    return 1f;
                }
                case "mummy":
                    if (Rising(o)) { o.abT -= dt; return 0; }
                    return 1f;
                case "toxic":
                    o.abT -= dt;
                    if (o.abT <= 0)
                    {
                        o.abT = 1f;
                        foreach (var e in objs)
                        {
                            if (e == o || e.done || e.kind != ObjKind.Enemy || e.hp >= e.max) continue;
                            float y2 = Osy(e);
                            if (Math.Abs(e.x - o.x) < 70 && Math.Abs(y2 - sy) < 70) { e.hp = Math.Min(e.max, e.hp + e.max * .05f); Emit("eheal", e.x, y2); }
                        }
                        Emit("aura", o.x, sy);
                    }
                    return 1f;
            }
            return 1f;
        }

        /// <summary>Türe özel mermi.</summary>
        void EnemyFire(BattleObj o, float sy)
        {
            var T = o.type; float dm = EnemyShotDamage(o);
            switch (T.id)
            {
                case "spitter": EnemyShoot(o.x, sy - 12, T.shootSpd, dm, T.shootColor, 0, "acid"); break;
                case "brute": { var b = EnemyShoot(o.x, sy - 22, T.shootSpd, (float)Math.Ceiling(dm * 1.3f), T.shootColor, 0, "rock"); b.r = 8; b.hp = 3; break; }
                case "giant": Wave(o.x, sy - 4, (float)Math.Ceiling(dm * .7f), T.shootColor); Emit("stomp", o.x, sy); break;
                case "frost": EnemyShoot(o.x, sy - 12, T.shootSpd, dm, T.shootColor, 0, "ice"); break;
                case "ember": EnemyShoot(o.x, sy - 12, T.shootSpd, dm, T.shootColor, 0, "fireball"); break;
                case "wraith": EnemyShoot(o.x, sy - 16, T.shootSpd, dm, T.shootColor, 0, "spirit"); break;
                case "toxic": EnemyShoot(o.x, sy - 12, T.shootSpd, dm, T.shootColor, 0, "toxic"); break;
                default: EnemyShoot(o.x, sy - 12, T.shootSpd, dm, T.shootColor); break;
            }
        }

        void Wave(float wx, float wy, float dm, string col) =>
            eb.Add(new EnemyBullet { x = wx, y = wy, vx = 0, vy = 105, dmg = dm, color = col, kind = "wave", r = 30, unblock = true });

        void ArmorBreak(BattleObj e, float sy)
        {
            e.armor = 0; AddFloat(e.x, sy - 42, Dil.T("ZIRH KIRILDI"), "#cfd8e3"); Emit("armor", e.x, sy);
        }

        /// <summary>Ölüm anı yetenekleri. false: ölmedi (mumya dirildi).</summary>
        bool OnEnemyDeath(BattleObj e, float sy)
        {
            switch (e.type.id)
            {
                case "mummy":
                    if (!e.revived && !Relic(4))
                    {
                        e.revived = true; e.hp = e.chip = e.max * .4f; e.abT = 1.1f; e.flash = 0;
                        AddFloat(e.x, sy - 42, Dil.T("DİRİLDİ!"), "#ffd25a"); Emit("mrise", e.x, sy);
                        return false;
                    }
                    break;
                case "ember":
                    Emit("eburst", e.x, sy);
                    if (Live && sy > Field.SQY - 80 && Math.Abs(e.x - x) < 55 + Radius * .3f)
                    {
                        float d = Math.Max(1, (float)Math.Ceiling(e.contact * .2f * mods.guard * (Relic(5) ? .5f : 1f)));
                        DamageSquad(d); AddFloat(x, Field.SQY - 30, "−" + d, "#ff8a3a");
                    }
                    break;
                case "splitter": Emit("split", e.x, sy); break;
            }
            return true;
        }

        // ---------- Kahramanlar ----------
        void HeroSkillExtra(float dmg)
        {
            switch (mods.heroId)
            {
                case "ayaz":   // Boşluk dalgası düşmanları 1,2 sn dondurur
                    foreach (var o in objs)
                    {
                        if (o.done || o.kind != ObjKind.Enemy) continue;
                        float sy = Osy(o); if (sy > -10 && sy < Field.SQY) o.stun = o.type.big ? .6f : 1.2f;
                    }
                    break;
                case "kaya":   // Siper: 3 sn tüm mermileri durduran kalkan
                    shieldT = 3f;
                    eb.RemoveAll(b => b.y > Field.SQY - 170);
                    break;
                case "mira":   // Kurşun yağmuru: yolun boyunca delici mermiler
                    for (int i = 0; i < 12; i++)
                        bullets.Add(new Bullet { x = 24 + i * (Field.W - 48) / 11f, y = Field.SQY + 10 + (i % 2) * 12, vy = mods.bulletVy * 1.15f, dmg = dmg * .07f, life = mods.bulletLife, pierce = 2 });
                    break;
            }
            Emit("sk_" + mods.heroId, x, Field.SQY);
        }

        // ---------- Patron özel saldırıları ----------
        float SpecDmg(float frac) => Math.Max(1, (float)Math.Ceiling(n * frac * mods.guard));

        static string EliteShot(string typeId) =>
            typeId == "spitter" ? "acid" : typeId == "brute" ? "rock" : typeId == "giant" ? "wave" : typeId == "wraith" ? "spirit" : null;

        void BossFire(float rage)
        {
            var B = boss;
            float bdm = Math.Max(1, (float)Math.Ceiling(n * (B.isBoss ? .04f : .03f) * mods.guard));
            if (B.isBoss)
            {
                for (int sp = -1; sp <= 1; sp++) EnemyShoot(B.x + sp * 24, B.y + 10, 150, bdm, "#ff6a5a", sp * 55);
            }
            else
            {
                string k = EliteShot(B.typeId);
                BattleData.Types.TryGetValue(B.typeId ?? "", out var T);
                string col = T?.shootColor ?? "#ff6a5a";
                if (k == "wave") { Wave(B.x, B.y + 6, (float)Math.Ceiling(bdm * 1.4f), col); Emit("stomp", B.x, B.y); }
                else { var b = EnemyShoot(B.x, B.y + 10, 150, bdm, col, 0, k); if (k == "rock") { b.r = 8; b.hp = 3; } }
            }
            Emit("spit", B.x, B.y);
        }

        void BossSpecial(float dt, float rage)
        {
            var B = boss;
            if (!B.isBoss) return;
            if (B.castT > 0)
            {
                B.castT -= dt;
                if (B.castT <= 0) CastSpecial(Math.Max(0, Math.Min(9, B.bossIndex)));
                return;
            }
            B.specT -= dt;
            if (B.specT <= 0)
            {
                B.specT = 6.5f * rage / specRate; B.castT = .8f;
                AddFloat(B.x, B.y - 15 * B.sc - 30, BossSpecialNames[Math.Max(0, Math.Min(9, B.bossIndex))] + "!", "#ffb02e");
                Emit("cast", B.x, B.y);
            }
        }

        void CastSpecial(int i)
        {
            var B = boss; float bx = B.x, by = B.y + 10;
            Emit("bs" + i, bx, by);
            switch (i)
            {
                case 0: { var h = EnemyShoot(bx, by, 175, SpecDmg(.06f), "#2a2630", 0, "hat"); h.r = 12; h.hp = 4; break; }
                case 1: AddHazard("lane", x, 34, 1.1f, .3f, .14f); break;
                case 2:
                    AddHazard("poison", x, 28, 1f, 3f, .07f);
                    for (int k = 0; k < 3; k++) AddHazard("poison", 40 + Rand * (Field.W - 80), 28, 1f + k * .15f, 3f, .07f);
                    break;
                case 3: for (int k = -2; k <= 2; k++) EnemyShoot(bx, by, 165, SpecDmg(.025f), "#bfeaff", k * 48, "ice"); break;
                case 4: Summon(3, .5f); break;
                case 5: FireWall(by); break;
                case 6:
                    for (int k = -1; k <= 1; k++) { var b = EnemyShoot(bx + k * 20, by, 210, SpecDmg(.07f), "#ff5a4d", k * 70, "slash"); b.r = 16; b.unblock = true; }
                    break;
                case 7: for (int k = -3; k <= 2; k++) EnemyShoot(bx, by + 8, 140, SpecDmg(.03f), "#b6ff5a", k * 45 + 20, "acid"); break;
                case 8: Blink(); break;
                case 9: AddHazard("void", x, 40, .8f, 3f, .09f); break;
            }
        }

        void AddHazard(string kind, float hx, float r, float arm, float life, float dmg) =>
            hazards.Add(new Hazard { kind = kind, x = Math.Max(r, Math.Min(Field.W - r, hx)), y = Field.SQY, r = r, arm = arm, armMax = arm, life = life, dmg = dmg });

        void Summon(int count, float hpMul)
        {
            float mhp = Math.Max(4, (float)Math.Ceiling(Balance.DpsOf(.33f * L.efin, lv) * Balance.Tw(lv) * .5f * L.hard * hpMul * (Relic(4) ? .5f : 1f)));
            float con = Math.Max(1, (float)Math.Ceiling(L.efin * .04f * Math.Pow(L.hard, .25)));
            for (int s = 0; s < count; s++)
            {
                float sx = 40 + (Field.W - 80) * (s + .5f) / count, sy = boss.y + 60 + Rand * 50;
                objs.Add(new BattleObj { kind = ObjKind.Enemy, type = BattleData.Types["walker"], x = sx, wy = sy - scroll, max = mhp, hp = mhp, chip = mhp, contact = con, seed = s + 7 });
                Emit("grave", sx, sy);
            }
        }

        void FireWall(float by)
        {
            int gap = Math.Min(2, (int)(Rand * 3)); float gx = Field.Lanes[gap];
            fireGroup++;
            for (float fx = 14; fx <= Field.W - 14; fx += 22)
            {
                if (Math.Abs(fx - gx) < 72) continue;
                eb.Add(new EnemyBullet { x = fx, y = by + 30, vx = 0, vy = 105, dmg = SpecDmg(.09f), color = "#ff7a2a", kind = "fire", unblock = true, r = 10, group = fireGroup });
            }
        }

        void Blink()
        {
            var B = boss; float old = B.x, nx; int tries = 0;
            do { nx = 70 + Rand * (Field.W - 140); } while (Math.Abs(nx - old) < 90 && ++tries < 8);
            Emit("blink", old, B.y); B.x = nx; Emit("blink", nx, B.y);
            for (int k = 0; k < 4; k++) EnemyShoot(nx, B.y + 10, 260, SpecDmg(.03f), "#d8c8ff", (k - 1.5f) * 40, "dagger");
        }

        void UpdateHazards(float dt)
        {
            for (int i = hazards.Count - 1; i >= 0; i--)
            {
                var h = hazards[i]; h.t += dt;
                if (h.world) h.y = h.wy + scroll;
                if (h.arm > 0)
                {
                    h.arm -= dt;
                    if (h.arm <= 0) { Emit("haz_" + h.kind, h.x, h.y); if (h.kind == "lane") LaneStrike(h); }
                    continue;
                }
                h.life -= dt;
                if (h.life <= 0 || h.y > Field.H + 40) { hazards.RemoveAt(i); continue; }
                if (!Live || h.kind == "lane") continue;
                if (h.kind == "void" && !Relic(9)) { float d = h.x - x; x += Math.Sign(d) * Math.Min(Math.Abs(d), 120 * dt); }
                if (Math.Abs(h.x - x) < h.r + Radius * .4f && Math.Abs(h.y - Field.SQY) < h.r + 18)
                    DamageSquad(Math.Max(.2f, n * h.dmg * mods.guard) * dt * ((h.kind == "acid" || h.kind == "poison") && Relic(2) ? .4f : 1f));
            }
        }

        void LaneStrike(Hazard h)
        {
            if (!Live || Math.Abs(h.x - x) >= h.r + Radius * .4f) return;
            float d = SpecDmg(h.dmg * (Relic(1) ? .5f : 1f)); DamageSquad(d); AddFloat(x, Field.SQY - 40, "−" + d, "#ff8a80"); Emit("hurt", x, Field.SQY);
        }

        void UpdateEnemyBullets(float dt)
        {
            for (int ei = eb.Count - 1; ei >= 0; ei--)
            {
                var e = eb[ei]; e.t += dt;
                if (e.kind == "hat")
                {
                    if (!e.back && e.y > Field.SQY + 40) { e.back = true; e.vx = -e.vx * .9f; e.vy = -e.vy * .9f; }
                    if (e.back && (boss == null || e.y < boss.y)) { eb.RemoveAt(ei); continue; }
                }
                e.x += e.vx * dt; e.y += e.vy * dt;
                if (e.kind == "acid" && e.y > Field.SQY - 70)
                {
                    if (Live) hazards.Add(new Hazard { kind = "acid", x = e.x, y = Field.SQY - 70, wy = Field.SQY - 70 - scroll, r = 22, life = 2.4f, dmg = .06f, world = true });
                    Emit("splash", e.x, e.y); eb.RemoveAt(ei); continue;
                }
                float hw = e.r > 0 ? 20 + Radius * .5f + e.r : 38 + Radius * .6f;
                if (Live && e.dmg > 0 && e.y > Field.SQY - 24 - e.r * .5f && e.y < Field.SQY + 24 && Math.Abs(e.x - x) < hw)
                {
                    if (shieldT > 0) { Emit("shieldblock", e.x, e.y); eb.RemoveAt(ei); continue; }
                    float dm = (float)Math.Ceiling(e.dmg * ShotMul(e.kind));
                    DamageSquad(dm); AddFloat(e.x, e.y - 10, "−" + dm, "#ff8a80"); Emit("hurt", e.x, e.y);
                    if (e.kind == "ice" && !Relic(3)) { if (chillT <= 0) AddFloat(x, Field.SQY - 62, Dil.T("DONDU! Ateş yavaşladı"), "#bfeaff"); chillT = 2f; Emit("chill", x, Field.SQY); }
                    if (e.kind == "fire") foreach (var o in eb) if (o.group == e.group) o.dmg = 0;   // duvar ordudan bir kez geçer
                    eb.RemoveAt(ei); continue;
                }
                if (e.y > Field.H + 20 || e.y < -60 || e.x < -30 || e.x > Field.W + 30 || !Live) eb.RemoveAt(ei);
            }
        }
    }
}
