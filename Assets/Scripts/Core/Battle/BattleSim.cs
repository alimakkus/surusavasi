using System;
using System.Collections.Generic;

namespace SuruSavasi.Core.Battle
{
    public enum BattleState { Play, Boss, Won, Lost }

    public class Bullet { public float x, y, vx, vy, dmg, life; public bool blast; public int pierce; public List<BattleObj> hits; }
    /// <summary>Düşman mermisi. kind: null düz, acid (yere asit bırakır), rock (3 vuruşta düşer), wave (engellenemez yer dalgası),
    /// ice (ateşi yavaşlatır), fire (engellenemez ateş duvarı), hat (bumerang), slash (engellenemez kılıç dalgası), dagger, fireball, spirit, toxic.</summary>
    public class EnemyBullet { public float x, y, vx, vy, dmg, r, hp = 1, t; public string color, kind; public bool unblock, back; public int group; }

    /// <summary>Yerdeki tehlike: önce uyarı (arm sn), sonra etki. world: yolla birlikte kayar.</summary>
    public class Hazard { public string kind; public float x, y, wy, r, arm, armMax, life, dmg, t; public bool world, fired; }
    public class FloatText { public float x, y, life; public string text, color; }

    public class BossState
    {
        public float x, y, hp, max, chip, sc, flash, sum, shootT = 1.5f, acc, accT, vuln = 1;
        public int phase;   // öfke aşaması (0 normal)
        // Zayıf nokta ve yorgunluk: uzun patron savaşlarını kısaltır, nişan almayı ödüllendirir
        public float fightT, weakT, weakCd = 3f, weakX, tired = 1f;
        public int weakHits;
        public bool tiredShown;
        public float specT = 4f, castT;   // patron özel saldırısı: geri sayım ve hazırlık (uyarı) süresi
        public string color, name, typeId;
        public bool isBoss;
        public int bossIndex;
    }

    /// <summary>Tek bir bölümün savaş simülasyonu. Çizimden bağımsızdır: Unity sahnesi bunu okuyup çizer.
    /// Kurallar prototipteki step() fonksiyonuyla aynıdır.</summary>
    public partial class BattleSim
    {
        public readonly int lv;
        public readonly int map;
        public readonly LevelLayout L;
        public readonly BattleMods mods;
        public readonly float mapScale;
        readonly System.Random rnd;

        public BattleState state = BattleState.Play;
        public float n, hv0, hhp, peak;   // n = toplam güç (kahraman + askerler)
        public float x = Field.W / 2, tx = Field.W / 2;
        public float scroll, t, cd, fireT, endScroll;
        public float buffDouble, buffRapid, buffBlast;
        public int assist;                // üst üste yenilgi desteği (0-4)
        public bool revived;
        public BossState boss;
        public int stars;

        public readonly List<BattleObj> objs;
        public readonly List<Bullet> bullets = new List<Bullet>();
        public readonly List<EnemyBullet> eb = new List<EnemyBullet>();
        public readonly List<FloatText> floats = new List<FloatText>();

        /// <summary>Görünüm için olaylar: vuruş, patlama, ölüm vb. (ses ve efekt burada bağlanır).</summary>
        public event Action<string, float, float> Fx;

        public BattleSim(int level, BattleMods m = null, int fails = 0, int seed = 0, float hardMul = 1)
        {
            lv = level; mods = m ?? new BattleMods();
            map = BattleData.MapOf(lv); mapScale = BattleData.MapScale(map);
            rnd = new System.Random(seed == 0 ? Environment.TickCount : seed);
            L = LevelGen.Build(lv, hardMul);
            objs = L.objs;
            assist = Math.Min(4, fails);
            float st0 = (float)Math.Ceiling(Balance.StartSoldiers(lv) * mods.startMul) + mods.startBonus;
            n = hv0 = peak = st0;
            hhp = HeroMax;
            endScroll = Field.GAP * (L.rows + 1);
        }

        public float HeroMax => hv0 * mods.heroHpMul;
        public float Soldiers => Math.Max(0, n - hv0);
        public float Radius => 14 + (float)Math.Sqrt(Math.Max(Soldiers, 1)) * 4;
        public float SkillCdMax => Field.SKILL_CD * mods.skillCd;
        public bool Live => state == BattleState.Play || state == BattleState.Boss;
        public float Osy(BattleObj o) => o.wy + scroll + o.adv;
        float Hw(EnemyType T) => T.hw * mapScale;
        float Sc(EnemyType T) => T.sc * mapScale;
        float Rand => (float)rnd.NextDouble();
        void Emit(string kind, float fx, float fy) => Fx?.Invoke(kind, fx, fy);

        public void AddFloat(float fx, float fy, string text, string color) =>
            floats.Add(new FloatText { x = fx, y = fy, text = text, color = color, life = 1f });

        /// <summary>Hasarı önce askerler, sonra kahraman alır.</summary>
        public void DamageSquad(float d)
        {
            float s0 = Math.Max(0, n - hv0), ab = Math.Min(d, s0);
            n -= ab; d -= ab;
            if (d > 0) { hhp -= d; if (hhp <= 0) { hhp = 0; n = 0; } }
        }

        void HitBarrel(BattleObj o, float dm)
        {
            if (o.done) return;
            o.hp -= dm; o.flash = .1f;
            float tgt = o.hp <= 0 ? o.v : (float)Math.Floor(o.v * (1 - o.hp / o.max)), nw = tgt - o.rel, sy = Osy(o);
            if (nw > 0)
            {
                o.rel = tgt; float gain = nw * mods.barrelMul; n += gain; if (n > peak) peak = n;
                AddFloat(o.x, sy - 22, "+" + Fmt(gain), "#8be39d"); Emit("pickup", o.x, sy);
            }
            if (o.hp <= 0)
            {
                o.done = true; Emit("barrel", o.x, sy);
                if (o.kind == ObjKind.Power)
                {
                    if (o.pk == Power.Double) buffDouble = 10; else if (o.pk == Power.Rapid) buffRapid = 10; else buffBlast = 10;
                    AddFloat(o.x, sy - 40, PowerName(o.pk), "#ffffff"); Emit("power", o.x, sy);
                }
            }
        }

        public static string PowerName(Power p) => p == Power.Double ? Dil.T("ÇİFT ATEŞ") : p == Power.Rapid ? Dil.T("HIZLI ATEŞ") : Dil.T("PATLAYICI");

        public int kills;                 // öldürülen düşman sayısı (Hayatta Kalma parası)
        public int turretL, turretR;      // savunma kulesi seviyeleri (0 = yok)
        public float turretDmg;           // kule mermisi taban hasarı

        void KillEnemy(BattleObj e, float sy)
        {
            if (!OnEnemyDeath(e, sy)) return;
            e.done = true; e.hp = 0; kills++;
            int ti = BattleData.TypeIndex(e.type.id); if (ti >= 0) killsByType[ti]++;
            Emit(e.type.big ? "bigkill" : "kill", e.x, sy);
            if (e.type.split)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    float hp = Math.Max(3, (float)Math.Ceiling(e.max * .3f * (Relic(7) ? .5f : 1f)));
                    objs.Add(new BattleObj { kind = ObjKind.Enemy, type = BattleData.Types["walker"], x = Math.Max(40, Math.Min(Field.W - 40, e.x + k * 22)),
                        wy = sy - scroll, max = hp, hp = hp, chip = hp, contact = Math.Max(1, (float)Math.Ceiling(e.contact * .4f)), seed = e.seed + k });
                }
            }
        }

        void Hurt(BattleObj e, float sy, float dmg, bool skill = false)
        {
            InitEnemy(e);
            if (Rising(e) || (Phased(e) && !skill && !Relic(8))) return;
            if (e.type.ghost) dmg *= .5f;
            if (e.type.big && Relic(7)) dmg *= 1.15f;
            if (mods.typeDmg != null) { int ti = BattleData.TypeIndex(e.type.id); if (ti >= 0 && ti < mods.typeDmg.Length) dmg *= mods.typeDmg[ti]; }
            if (e.armor > 0)
            {
                if (skill || Relic(6)) ArmorBreak(e, sy);
                else { float ab = dmg * .5f; e.armor -= ab; dmg -= ab; if (e.armor <= 0) ArmorBreak(e, sy); }
            }
            e.hp -= dmg; e.flash = .08f; e.acc += dmg; e.adv -= e.type.big ? .1f : .3f;
            if (e.hp <= 0) KillEnemy(e, sy);
        }

        void HurtSkill(BattleObj e, float sy, float dmg) => Hurt(e, sy, dmg, true);

        void Explode(float ex, float ey, float dmg, BattleObj skip)
        {
            Emit("boom", ex, ey);
            foreach (var e in objs.ToArray())
            {
                if (e.done || e.kind != ObjKind.Enemy || e == skip) continue;
                float y2 = Osy(e); if (Math.Abs(e.x - ex) < 62 && Math.Abs(y2 - ey) < 50) Hurt(e, y2, dmg * .5f);
            }
            if (boss != null && Math.Abs(boss.x - ex) < 70 + 10 * boss.sc && Math.Abs(boss.y - 10 - ey) < 60 + 12 * boss.sc) { boss.hp -= dmg * .5f * boss.vuln * boss.tired; boss.flash = .08f; }
        }

        EnemyBullet EnemyShoot(float sx, float sy, float spd, float dm, string col, float spread = 0, string kind = null)
        {
            float dx = x + spread - sx, dy = Field.SQY - sy, len = Math.Max(1, (float)Math.Sqrt(dx * dx + dy * dy));
            var b = new EnemyBullet { x = sx, y = sy, vx = dx / len * spd, vy = dy / len * spd, dmg = dm, color = col, kind = kind };
            eb.Add(b); return b;
        }

        float EnemyShotDamage(BattleObj o) => Math.Max(1, (float)Math.Ceiling(Math.Min(o.contact * .5f, n * .1f) * mods.guard));

        public bool SkillReady => cd <= 0 && Live;

        public void UseSkill()
        {
            if (!SkillReady) return;
            cd = SkillCdMax; Emit("skill", x, Field.SQY);
            float dmg = Balance.DpsOf(n, lv) * mods.skillMul * (1 + .3f * assist);
            if (mods.rapidOnSkill > 0) buffRapid = Math.Max(buffRapid, mods.rapidOnSkill);
            if (mods.heal > 0) { float hn = (float)Math.Ceiling(n * mods.heal); n += hn; if (n > peak) peak = n; AddFloat(x, Field.SQY - 50, "+" + hn, "#8be39d"); }
            if (mods.buffs > 0) { buffDouble = Math.Max(buffDouble, mods.buffs); buffRapid = Math.Max(buffRapid, mods.buffs); }
            foreach (var o in objs.ToArray())
            {
                if (o.done) continue;
                float sy = Osy(o); if (sy < -10 || sy > Field.SQY) continue;
                if (o.kind == ObjKind.Enemy) { AddFloat(o.x, sy - 20, Fmt(dmg), "#c9b8ff"); HurtSkill(o, sy, dmg); }
                else if (o.kind == ObjKind.Barrel || o.kind == ObjKind.Power) HitBarrel(o, dmg * .6f);
                else if (o.kind == ObjKind.Board)
                {
                    // Yetenek tabelayı yarı değerli fıçıya çevirir
                    o.kind = ObjKind.Barrel; o.v = Math.Max(3, (float)Math.Round(o.v / 2)); o.rel = 0;
                    o.max = o.hp = Math.Max(4, (float)Math.Ceiling(Balance.DpsOf(hv0, lv) * .5f)); o.chip = o.hp;
                    AddFloat(o.x, sy, Dil.T("Fıçı"), "#c9b8ff");
                }
            }
            if (boss != null)
            {
                // Zayıf nokta açıkken yetenek iki kat vurur
                float sm = boss.vuln * boss.tired * (boss.weakT > 0 ? 2 : 1);
                boss.hp -= dmg * sm; boss.flash = .15f; AddFloat(boss.x, boss.y - 40, Fmt(dmg * sm) + (boss.weakT > 0 ? "!" : ""), boss.weakT > 0 ? "#ffd23f" : "#c9b8ff"); CheckBossDead();
            }
            // Deniz: geçici taretler
            if (mods.skillTurret > 0)
            {
                tempTurretT = mods.skillTurret;
                tempTurretDmg = Math.Max(n * Balance.DmgPer(lv) * mods.dmgMul * .14f, Balance.StartSoldiers(lv) * Balance.DmgPer(lv) * .3f);
                AddFloat(x, Field.SQY - 90, Dil.T("TARET KURULDU"), "#ffb02e"); Emit("turret", x, Field.SQY);
            }
            // Cem: zar
            if (mods.dice) RollDice();
            HeroSkillExtra(dmg);
        }

        public float tempTurretT, tempTurretDmg;   // Deniz'in geçici taretleri
        public int lastDice;

        void RollDice()
        {
            int r = 1 + (int)(Rand * 6); if (r > 6) r = 6; lastDice = r;
            string txt;
            switch (r)
            {
                case 1: case 2: { float g = (float)Math.Ceiling(Math.Max(3, (n - hv0) * .2f + hv0 * .3f)); n += g; if (n > peak) peak = n; txt = Dil.F("🎲{0}  +{1} ASKER", r, Fmt(g)); break; }
                case 3: buffDouble = Math.Max(buffDouble, 8); txt = Dil.T("🎲3  ÇİFT ATEŞ"); break;
                case 4: buffRapid = Math.Max(buffRapid, 8); txt = Dil.T("🎲4  HIZLI ATEŞ"); break;
                case 5: buffBlast = Math.Max(buffBlast, 8); txt = Dil.T("🎲5  PATLAYICI"); break;
                default:
                {
                    float g = (float)Math.Ceiling(Math.Max(5, (n - hv0) * .3f + hv0 * .3f)); n += g; if (n > peak) peak = n;
                    buffDouble = Math.Max(buffDouble, 6); buffRapid = Math.Max(buffRapid, 6); buffBlast = Math.Max(buffBlast, 6);
                    txt = Dil.F("🎲6  BÜYÜK İKRAMİYE! +{0}", Fmt(g)); break;
                }
            }
            AddFloat(x, Field.SQY - 110, txt.Replace("🎲", Dil.T("ZAR ")), r == 6 ? "#ffd23f" : "#8be39d");
            Emit(r == 6 ? "jackpot" : "dice", x, Field.SQY);
        }

        void CheckBossDead()
        {
            if (boss != null && boss.hp <= 0 && state == BattleState.Boss) { boss.hp = 0; Emit("bossdead", boss.x, boss.y); Finish(true); }
        }

        /// <summary>Ödüllü reklam sonrası ikinci şans: güç yarıya kadar döner, düşman mermileri silinir.</summary>
        public bool CanRevive => state == BattleState.Lost && !revived;
        public void Revive()
        {
            if (!CanRevive) return;
            revived = true;
            n = Math.Max(hv0, (float)Math.Ceiling(peak * .5f));
            hhp = HeroMax;
            eb.Clear(); hazards.Clear(); chillT = 0;
            foreach (var o in objs) if (!o.done && o.kind == ObjKind.Enemy && Osy(o) > Field.SQY - 140) o.done = true;
            state = boss != null ? BattleState.Boss : BattleState.Play;
            AddFloat(x, Field.SQY - 60, Dil.T("İKİNCİ ŞANS"), "#8be39d");
            Emit("revive", x, Field.SQY);
        }

        /// <summary>Kapı çiftinden geçiş: ordunun bulunduğu yarıdaki kapı uygulanır, ikisi de kapanır.</summary>
        void PassGate(BattleObj o)
        {
            BattleObj pick = null;
            foreach (var g in objs)
                if (g.kind == ObjKind.Gate && g.seed == o.seed && !g.done)
                { g.done = true; if ((g.x < Field.W / 2) == (x < Field.W / 2)) pick = g; }
            if (pick == null) return;
            float before = n;
            switch (pick.gk)
            {
                case GateFx.Add: n += (float)Math.Ceiling(pick.v * (1 + mods.gateBoost)); break;
                case GateFx.Mul: n = hv0 + (float)Math.Ceiling((n - hv0) * ((pick.v - 1) * (1 + mods.gateBoost) + 1)); break;
                case GateFx.Dmg: mods.dmgMul *= 1 + pick.v; break;
                case GateFx.Fire: buffRapid = Math.Max(buffRapid, pick.v); break;
                case GateFx.Heal: hhp = Math.Min(HeroMax, hhp + HeroMax * pick.v); break;
                case GateFx.Sub: DamageSquad(Math.Max(1, (float)Math.Ceiling(pick.v * mods.guard * mods.badGateMul))); break;
                case GateFx.MulDown: DamageSquad(Math.Max(1, (float)Math.Ceiling((n - hv0) * (1 - pick.v) * mods.badGateMul))); break;
            }
            if (n > peak) peak = n;
            string txt = LevelGen.GateText(pick);
            AddFloat(x, Field.SQY - 60, txt + (n != before && (pick.gk == GateFx.Add || pick.gk == GateFx.Mul) ? $"  ({Fmt(n)})" : ""), LevelGen.GateGood(pick) ? "#8be39d" : "#ff8a80");
            Emit(LevelGen.GateGood(pick) ? "gate_good" : "gate_bad", x, Field.SQY);
        }

        /// <summary>Bot ve ipuçları için: kapının asker cinsinden yaklaşık değeri.</summary>
        public float GateWorth(BattleObj o)
        {
            float sol = Math.Max(0, n - hv0);
            switch (o.gk)
            {
                case GateFx.Add: return o.v;
                case GateFx.Mul: return sol * (o.v - 1);
                case GateFx.Dmg: return n * o.v * .8f;
                case GateFx.Fire: return n * .25f;
                case GateFx.Heal: return hhp < HeroMax * .6f ? n * .3f : 1;
                case GateFx.Sub: return -o.v;
                case GateFx.MulDown: return -sol * (1 - o.v);
            }
            return 0;
        }

        public float enemySlow = 1f;   // Kar Fırtınası: düşmanlar yavaşlar
        public bool noFatigue;   // Patron Avı: süre zaten sınırlı, yorgunluk yok
        public const float WeakMul = 3f, WeakDur = 3.5f, WeakGap = 5f, FatigueAt = 45f;

        /// <summary>Patron/elit: belli aralıklarla zayıf nokta açar; 45 sn'den uzun süren savaşta yorulur (her saniye +%3 hasar alır, en çok ×4).</summary>
        void BossWeakAndFatigue(float dt)
        {
            var B = boss;
            B.fightT += dt;
            if (B.weakT > 0) { B.weakT -= dt; if (B.weakT <= 0) B.weakCd = WeakGap; }
            else
            {
                B.weakCd -= dt;
                if (B.weakCd <= 0)
                {
                    B.weakT = WeakDur; B.weakX = (Rand * 2 - 1) * Math.Min(34, 7 * B.sc);
                    AddFloat(B.x + B.weakX, B.y - 20 * B.sc * .5f - 20, Dil.T("ZAYIF NOKTA!"), "#ffd23f"); Emit("weak", B.x + B.weakX, B.y);
                }
            }
            if (!noFatigue && B.fightT > FatigueAt)
            {
                B.tired = Math.Min(4f, 1f + .03f * (B.fightT - FatigueAt));
                if (!B.tiredShown) { B.tiredShown = true; AddFloat(B.x, B.y - 60, (B.isBoss ? Dil.T("PATRON") : Dil.T("ELİT")) + Dil.T(" YORULDU!"), "#8be39d"); Emit("tired", B.x, B.y); }
            }
        }

        /// <summary>Mod savaşları için dışarıdan bitirme (ör. süre doldu).</summary>
        public void ForceEnd(bool win) { if (Live) Finish(win); }

        /// <summary>Koşuyu atlayıp doğrudan son düşmana geçer (Patron Avı). Ordu, bölüm sonuna ulaşmış iyi bir oyuncu kadar verilir.</summary>
        public void SkipToFinal(float armyOfRef)
        {
            foreach (var o in objs) o.done = true;
            objs.Clear();
            scroll = endScroll;
            n = peak = Math.Max(n, hv0 + armyOfRef * .33f * L.efin);
        }

        void Finish(bool win)
        {
            state = win ? BattleState.Won : BattleState.Lost;
            bullets.Clear();
            if (win) { float ratio = n / (.33f * L.efin); stars = ratio >= 1 ? 3 : ratio >= .5f ? 2 : 1; }
            Emit(win ? "win" : "lose", x, Field.SQY);
        }

        public static string Fmt(float v)
        {
            v = Math.Max(0, (float)Math.Ceiling(v));
            if (v >= 10000) return Math.Round(v / 1000) + "K";
            if (v >= 1000) return (v / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + "K";
            return v.ToString("0");
        }

        public void Step(float dt)
        {
            t += dt;
            if (Live && mods.regen > 0 && hhp > 0 && hhp < HeroMax) hhp = Math.Min(HeroMax, hhp + HeroMax * mods.regen * dt);
            if (cd > 0) { cd = Math.Max(0, cd - dt); if (cd == 0 && Live) AddFloat(x, Field.SQY - 70, Dil.T("YETENEK HAZIR"), "#c9b8ff"); }
            buffDouble = Math.Max(0, buffDouble - dt); buffRapid = Math.Max(0, buffRapid - dt); buffBlast = Math.Max(0, buffBlast - dt);
            tempTurretT = Math.Max(0, tempTurretT - dt);
            shieldT = Math.Max(0, shieldT - dt); chillT = Math.Max(0, chillT - dt);

            x += (tx - x) * Math.Min(1, dt * 14);
            float rad = Radius;
            x = Math.Max(rad * .6f + 20, Math.Min(Field.W - rad * .6f - 20, x));

            if (Live)
            {
                scroll += Field.SPEED * Math.Min(1, .35f + t * .65f) * dt;
                float contactR = 38 + rad * .6f; bool anyTarget = false;
                foreach (var o in objs.ToArray())
                {
                    if (o.done) continue;
                    float sy = Osy(o);
                    if (o.kind == ObjKind.Enemy)
                    {
                        var T = o.type;
                        if (sy > -30)
                        {
                            float sm = EnemyTick(o, sy, dt);
                            if (o.stun > 0) { o.stun -= dt; sm = 0; }
                            o.adv += T.spd * enemySlow * sm * dt;
                            float dx = x - o.x, mv = (T.spd > 40 ? 40 : 22) * enemySlow * Math.Min(sm, 1.5f) * dt; o.x += Math.Max(-mv, Math.Min(mv, dx));
                            anyTarget = true;
                            if (T.shootInt > 0 && sy > 0 && sy < Field.SQY - 90 && sm > 0)
                            {
                                o.shootT = (o.shootT < 0 ? .3f + Rand * .6f : o.shootT) - dt;
                                if (o.shootT <= 0) { o.shootT = T.shootInt * (.8f + Rand * .4f); EnemyFire(o, sy); Emit("spit", o.x, sy); }
                            }
                        }
                        if (o.flash > 0) o.flash -= dt;
                        if (o.chip > o.hp) o.chip = Math.Max(o.hp, o.chip - o.max * dt * 1.4f);
                        o.accT += dt; if (o.acc > 0 && o.accT > .35f) { AddFloat(o.x + 8, sy - 30, Fmt(o.acc), "#ffe9a8"); o.acc = 0; o.accT = 0; }
                        if (sy > Field.SQY - 26 && Math.Abs(o.x - x) < contactR + Hw(T) * .4f)
                        {
                            float cdm = Math.Max(1, Math.Min(o.contact, (float)Math.Ceiling(n * Math.Min(.35f, T.dmg * 1.6f))));
                            cdm = Math.Max(1, (float)Math.Ceiling(cdm * mods.guard));
                            o.done = true; DamageSquad(cdm); AddFloat(o.x, sy - 10, "−" + cdm, "#ff8a80"); Emit("hurt", o.x, sy);
                        }
                        else if (sy > Field.H + 30) o.done = true;
                    }
                    else if (o.kind == ObjKind.Gate)
                    {
                        if (sy >= Field.SQY - 12) PassGate(o);
                    }
                    else if (o.kind == ObjKind.Board)
                    {
                        if (sy > 0 && sy < Field.SQY) anyTarget = true;
                        if (sy > Field.SQY - 22 && sy < Field.SQY + 22 && Math.Abs(o.x - x) < contactR)
                        {
                            float pv = Math.Max(1, (float)Math.Ceiling(Math.Ceiling(o.v) * mods.guard * mods.boardMul));
                            o.done = true; DamageSquad(pv); AddFloat(o.x, sy, "−" + pv, "#ff8a80"); Emit("hurt", o.x, sy);
                        }
                        else if (sy > Field.H + 30) o.done = true;
                    }
                    else
                    {
                        if (o.flash > 0) o.flash -= dt;
                        if (sy > 0 && sy < Field.SQY) anyTarget = true;
                        if (sy > Field.SQY + 30) o.done = true;
                    }
                }
                if (boss != null) anyTarget = true;

                // Ateş
                fireT += dt;
                float fi = (buffRapid > 0 ? Balance.Fire * .55f : Balance.Fire) * mods.fireMul * (chillT > 0 ? 1.25f : 1f);
                if (fireT >= fi)
                {
                    fireT = 0;
                    if (anyTarget && n >= 1)
                    {
                        bool dbl = buffDouble > 0, blast = buffBlast > 0 || mods.blast;
                        int nb = Math.Min(10, 1 + (int)Math.Floor(n / 5));
                        float each = n * Balance.DmgPer(lv) * mods.dmgMul / nb * (dbl ? .8f : 1) * (1 + .3f * assist);
                        for (int j = 0; j < nb; j++)
                            for (int dd = 0; dd < (dbl ? 2 : 1); dd++)
                            {
                                float bx = x + (Rand - .5f) * rad * 1.4f + (dbl ? (dd == 1 ? 4 : -4) : 0);
                                bullets.Add(new Bullet { x = bx, y = Field.SQY - 14 - dd * 6, vy = mods.bulletVy, dmg = each, blast = blast, life = mods.bulletLife, pierce = mods.pierce });
                            }
                        Emit("shot", x, Field.SQY);
                    }
                    // Savunma kuleleri (Hayatta Kalma): yol kenarından otomatik ateş
                    if (anyTarget && tempTurretT > 0)
                        for (int side = 0; side < 2; side++)
                            bullets.Add(new Bullet { x = side == 0 ? 26 : Field.W - 26, y = Field.SQY - 40, vy = mods.bulletVy, dmg = tempTurretDmg * mods.turretMul, life = mods.bulletLife });
                    if (anyTarget && turretDmg > 0)
                        for (int side = 0; side < 2; side++)
                        {
                            int tl = side == 0 ? turretL : turretR; if (tl <= 0) continue;
                            float tx0 = side == 0 ? 26 : Field.W - 26;
                            bullets.Add(new Bullet { x = tx0, y = Field.SQY - 40, vy = mods.bulletVy, dmg = turretDmg * tl * mods.turretMul, life = mods.bulletLife });
                        }
                }

                // Mermiler
                for (int bi = bullets.Count - 1; bi >= 0; bi--)
                {
                    var bu = bullets[bi]; bool gone = false;
                    BattleObj near = null; float nd = 1e9f;
                    foreach (var o in objs)
                    {
                        if (o.done || o.kind != ObjKind.Enemy || Untouchable(o)) continue;
                        float sy = Osy(o);
                        if (sy < bu.y && sy > -20 && Math.Abs(o.x - bu.x) < 90) { float d = bu.y - sy; if (d < nd) { nd = d; near = o; } }
                    }
                    if (near != null) bu.vx = Math.Max(-140, Math.Min(140, (near.x - bu.x) * 4));
                    else if (boss != null && boss.y > 0 && bu.y > boss.y) bu.vx = Math.Max(-140, Math.Min(140, (boss.x - bu.x) * 3));
                    else bu.vx *= .9f;
                    bu.y += bu.vy * dt; bu.x += bu.vx * dt; bu.life -= dt;
                    if (bu.y < -12 || bu.x < 0 || bu.x > Field.W || bu.life <= 0) gone = true;

                    for (int ej = eb.Count - 1; ej >= 0 && !gone; ej--)
                    {
                        var e2 = eb[ej];
                        if (!e2.unblock && Math.Abs(bu.x - e2.x) < 10 + e2.r && Math.Abs(bu.y - e2.y) < 12 + e2.r)
                        {
                            gone = true; e2.hp -= Relic(0) ? 99 : 1;
                            if (e2.hp <= 0) { eb.RemoveAt(ej); Emit("block", e2.x, e2.y); } else Emit("chip", e2.x, e2.y);
                        }
                    }
                    if (!gone)
                    {
                        for (int k = 0; k < objs.Count && !gone; k++)
                        {
                            var o2 = objs[k]; if (o2.done || (bu.hits != null && bu.hits.Contains(o2))) continue;
                            if (o2.kind == ObjKind.Enemy && Untouchable(o2)) continue;
                            float sy2 = Osy(o2);
                            if (o2.kind == ObjKind.Enemy)
                            {
                                var T2 = o2.type; float hh2 = 15 * Sc(T2) * (T2.big ? 1 : 1.4f);
                                if (sy2 > -10 && Math.Abs(bu.x - o2.x) < Hw(T2) && bu.y < sy2 + hh2 * .6f && bu.y > sy2 - hh2 * 1.7f)
                                {
                                    Hurt(o2, sy2, bu.dmg); Emit("hit", bu.x, bu.y); if (bu.blast) Explode(bu.x, bu.y, bu.dmg, o2);
                                    if (bu.pierce > 0) { bu.pierce--; (bu.hits ??= new List<BattleObj>()).Add(o2); } else gone = true;
                                }
                            }
                            else if (o2.kind == ObjKind.Barrel || o2.kind == ObjKind.Power)
                            {
                                if (sy2 > -5 && Math.Abs(bu.x - o2.x) < 32 && bu.y < sy2 + 16 && bu.y > sy2 - 26)
                                {
                                    HitBarrel(o2, bu.dmg);
                                    if (bu.pierce > 0) { bu.pierce--; (bu.hits ??= new List<BattleObj>()).Add(o2); } else gone = true;
                                }
                            }
                            else if (o2.kind == ObjKind.Board)
                            {
                                if (sy2 > 0 && Math.Abs(bu.x - o2.x) < 38 && bu.y < sy2 + 14 && bu.y > sy2 - 26)
                                {
                                    o2.v -= .34f; gone = true;
                                    if (o2.v <= .4f) { o2.done = true; AddFloat(o2.x, sy2, Dil.T("Yıkıldı"), "#8be39d"); Emit("board", o2.x, sy2); }
                                }
                            }
                        }
                        if (!gone && boss != null && Math.Abs(bu.x - boss.x) < 12 + 11 * boss.sc && bu.y < boss.y + 8 && bu.y > boss.y - 22 * boss.sc)
                        {
                            float bm = boss.vuln * boss.tired;
                            if (boss.weakT > 0 && Math.Abs(bu.x - (boss.x + boss.weakX)) < 16)
                            {   // zayıf noktaya isabet: ×3
                                bm *= WeakMul; boss.weakHits++;
                                if (boss.weakHits % 6 == 1) { AddFloat(boss.x + boss.weakX, boss.y - 30 * boss.sc * .5f, Dil.T("ZAYIF NOKTA ×3"), "#ffd23f"); Emit("weakhit", bu.x, bu.y); }
                            }
                            boss.hp -= bu.dmg * bm; boss.flash = .08f; boss.acc += bu.dmg * bm; gone = true; Emit("hit", bu.x, bu.y);
                            if (bu.blast) Explode(bu.x, bu.y, bu.dmg, null);
                        }
                    }
                    if (gone) bullets.RemoveAt(bi);
                }

                if (boss != null)
                {
                    if (boss.flash > 0) boss.flash -= dt;
                    if (boss.chip > boss.hp) boss.chip = Math.Max(boss.hp, boss.chip - boss.max * dt * 1.2f);
                    boss.accT += dt; if (boss.acc > 0 && boss.accT > .4f) { AddFloat(boss.x + (Rand - .5f) * 60, boss.y - 22 * boss.sc, Fmt(boss.acc), "#ffe9a8"); boss.acc = 0; boss.accT = 0; }
                    CheckBossDead();
                }

                if (state == BattleState.Play)
                {
                    if (scroll >= endScroll)
                    {
                        var F = L.fin;
                        state = BattleState.Boss;
                        boss = new BossState { x = Field.W / 2, y = -170, hp = F.hp, max = F.hp, chip = F.hp, sc = F.sc, color = F.color, name = F.name, isBoss = F.boss, bossIndex = F.bossIndex, typeId = F.typeId };
                        Emit("bossin", boss.x, 0);
                    }
                }
                else if (boss != null && state == BattleState.Boss)
                {
                    if (boss.y < 170) boss.y += 80 * dt;
                    else
                    {
                        DamageSquad(Math.Max(.3f, n / Balance.SquadTime(lv) * .55f * mods.guard) * dt);
                        BossWeakAndFatigue(dt);
                        // Öfke aşamaları: 50. bölümden itibaren patron %50'de öfkelenir (daha hızlı saldırır ama zırhı çatlar);
                        // 100. bölümün son patronu %25'te son aşamaya geçer.
                        if (boss.isBoss && lv >= 50)
                        {
                            float f = boss.hp / boss.max; int want = f < .25f && lv >= Balance.MaxLevel ? 2 : f < .5f ? 1 : 0;
                            if (want > boss.phase)
                            {
                                boss.phase = want; boss.vuln = want == 2 ? 1.6f : 1.3f;
                                AddFloat(boss.x, boss.y - 60 * boss.sc * .3f, want == 2 ? Dil.T("SON AŞAMA! Zırh kırıldı") : Dil.T("ÖFKELENDİ! Zırhı çatladı"), want == 2 ? "#ff5a4d" : "#ffb02e");
                                Emit("bossin", boss.x, boss.y);
                            }
                        }
                        float rage = boss.phase == 2 ? .55f : boss.phase == 1 ? .75f : 1f;
                        boss.sum += dt; boss.shootT -= dt;
                        if (boss.shootT <= 0 && boss.castT <= 0)
                        {
                            boss.shootT = (boss.isBoss ? 2.6f : 3.4f) * rage;
                            BossFire(rage);
                        }
                        BossSpecial(dt, rage);
                        if (boss.isBoss && boss.bossIndex != 4 && boss.sum >= 7 * rage)   // Mezar Bekçisi ölüleri kendi özel saldırısıyla çağırır
                        {
                            boss.sum = 0;
                            float mhp = Math.Max(4, (float)Math.Ceiling(Balance.DpsOf(.33f * L.efin, lv) * Balance.Tw(lv) * .5f * L.hard * (Relic(4) ? .5f : 1f)));
                            for (int s2 = -1; s2 <= 1; s2 += 2)
                                objs.Add(new BattleObj { kind = ObjKind.Enemy, type = BattleData.Types["walker"], x = boss.x + s2 * 70, wy = boss.y + 40 - scroll,
                                    max = mhp, hp = mhp, chip = mhp, contact = Math.Max(1, (float)Math.Ceiling(L.efin * .04f * Math.Pow(L.hard, .25))), seed = s2 + 3 });
                        }
                    }
                }
                if (Live && n < .5f) { n = 0; Finish(false); }
            }

            foreach (var f in floats) { f.y -= 40 * dt; f.life -= dt * .9f; }
            floats.RemoveAll(f => f.life <= 0);

            UpdateEnemyBullets(dt);
            if (Live) UpdateHazards(dt); else hazards.Clear();
            if (objs.Count > 90) objs.RemoveAll(o => o.done && Osy(o) >= Field.H);
            if (Live && n < .5f) { n = 0; Finish(false); }
        }
    }
}
