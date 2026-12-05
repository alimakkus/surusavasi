using System;
using System.Collections.Generic;
using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;

/// <summary>Harita savaşlarının dengesi: ortalama oyuncunun ilerleyişinden (BalanceModel) her 10 bölümde bir oyuncu gücü alınır;
/// bot (AutoPilot) harita zombilerini ve patron toplu saldırılarını oynar. Kazanma oranı ve indirilen can yüzdesi yazılır.
/// Hedef: en güçlü saldırılabilir zombi %55–80, iki seviye altı %85+; patron tek başına %30–60, 4–5 üyeyle (~25 asker) devrilir.</summary>
public static class BattleBalance
{
    const float Dt = 1f / 30f;

    static bool Zombie(int lvl, BattleMods mods, int seed)
    {
        var s = new BattleSim(WorldMap.CampaignLevel(lvl), mods, 0, seed);
        WorldMap.SetupZombieBattle(s);
        var bot = new AutoPilot(seed) { skill = .7f };
        while (s.Live && s.t < WorldMap.ZombieTime) { bot.Tick(s, Dt); s.Step(Dt); }
        return s.state == BattleState.Won;
    }

    static float Rally(int lvl, BattleMods mods, int troops, int seed)
    {
        var s = new BattleSim(WorldMap.CampaignLevel(lvl), mods, 0, seed);
        WorldMap.SetupRallyBattle(s, lvl, 1000, troops, "Test");
        var bot = new AutoPilot(seed) { skill = .7f };
        while (s.Live && s.t < WorldMap.RallyTime) { bot.Tick(s, Dt); s.Step(Dt); }
        if (s.state == BattleState.Won) return 1;
        return s.boss == null ? 0 : Math.Max(0, Math.Min(1, 1 - s.boss.hp / s.boss.max));
    }

    /// <summary>Köy yağması: kampanya ilerlemesinin 2 gerisi, köy gücü (zorluk) .86 / 1.0 / 1.16, orduya eğitimli asker eklenir.</summary>
    static (float destr, int stars) RaidOne(int U, BattleMods mods0, float hard, int troops, int seed)
    {
        var mods = (BattleMods)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(mods0, null); mods.startBonus += troops;
        var s = new BattleSim(Raid.BattleLevel(new SaveData { unlocked = U }), mods, 0, seed, hard);
        Raid.SetupBattle(s, new Raid.Village { seed = seed, name = "Test" });
        var bot = new AutoPilot(seed) { skill = .7f };
        while (s.Live && s.t < 150) { bot.Tick(s, Dt); s.Step(Dt); }
        float d = Raid.Destruction(s); return (d, Raid.Stars(s, d));
    }

    public static int Main()
    {
        var snaps = new SortedDictionary<int, BattleMods>();
        var o = new BalanceModel.Options { skill = .7f, onLevel = (lv, d) => { if (lv % 10 == 0 || lv == 9) snaps[lv] = Progress.BuildMods(d); } };
        BalanceModel.Run(o);
        int seeds = 6;
        Console.WriteLine("ZOMBI kazanma % (max-2 | max)      PATRON indirilen can % (0 / 12 / 24 / 36 asker)");
        foreach (var kv in snaps)
        {
            int U = kv.Key + 1, maxA = WorldMap.MaxAttack(new SaveData { unlocked = U }), a = 0, b = 0;
            for (int s = 0; s < seeds; s++) { if (Zombie(Math.Max(1, maxA - 2), kv.Value, 100 + s * 17)) a++; if (Zombie(maxA, kv.Value, 300 + s * 17)) b++; }
            int bl = Math.Min(30, maxA + 2); var v = new List<string>();
            foreach (int tr in new[] { 0, 12, 24, 36 }) { float f = 0; for (int s = 0; s < 4; s++) f += Rally(bl, kv.Value, tr, 500 + s * 13 + tr); v.Add($"{f / 4 * 100:0}"); }
            Console.WriteLine($"  bolum {U,3}  zombi Sv{maxA,2}: {a * 100 / seeds,3} | {b * 100 / seeds,3}     patron Sv{bl,2}: {string.Join(" / ", v)}");
        }
        bool quick = Environment.GetCommandLineArgs().Length > 1;
        foreach (float bm in quick ? new[] { .8f, 1f, 1.25f } : new[] { Raid.BossHpMul })
        {
        Raid.BossHpMul = bm;
        Console.WriteLine($"YAGMA (asker = kisla dolu, muhafiz x{bm}): zorluk .86 / 1.0 / 1.16 -> ort. yikim % ve 2+ yildiz %");
        foreach (var kv in snaps)
        {
            int U = kv.Key + 1; if (U < Raid.Unlock) continue; var v = new List<string>();
            foreach (float hd in new[] { .86f, 1f, 1.16f })
            {
                float sd = 0; int w = 0, n = 6;
                for (int s = 0; s < n; s++) { var (dd, st) = RaidOne(U, kv.Value, hd, 5 + 3 * Math.Min(20, U / 5), 700 + s * 19); sd += dd; if (st >= 2) w++; }
                v.Add($"{sd / n * 100:0}%/{w * 100 / n}%");
            }
            Console.WriteLine($"  bolum {U,3}  {string.Join("   ", v)}");
        }
        }
        return 0;
    }
}