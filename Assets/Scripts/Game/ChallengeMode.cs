using System.Collections.Generic;
using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Haftalık meydan okuma: oyuncunun seviyesinde kampanya benzeri koşu, haftanın kuralıyla (WeeklyChallenge.Current).
    /// Puan ekranda canlı görünür; bitince haftanın en iyisi güncellenir, yeni kademe ödülleri verilir.</summary>
    public class ChallengeMode : IBattleMode
    {
        static SaveData D => GameServices.Save.Data;
        readonly WeeklyChallenge.Twist tw = WeeklyChallenge.Current(GameClock.UtcNow);
        public string Id => "weekly";
        public string Title => Dil.F("Haftalık: {0}", tw.name);
        public string Intro => Dil.T("MEYDAN OKUMA!");
        public int Level => WeeklyChallenge.Level(D);
        public float HardMul => 1;
        public float TimeLimit => 0;

        public void Configure(BattleMods m)
        {
            m.heroHpMul *= tw.heroHp; m.dmgMul *= tw.dmg; m.fireMul *= tw.fire; m.guard *= tw.guard;
            m.barrelMul *= tw.barrel; m.gateBoost += tw.gate; m.skillCd *= tw.skillCd;
        }

        public void Setup(BattleSim s)
        {
            s.enemySlow = tw.enemySpeed;
            if (tw.enemyHp != 1f)
            {
                foreach (var o in s.objs) if (o.kind == ObjKind.Enemy) { o.hp *= tw.enemyHp; o.max *= tw.enemyHp; }
                s.L.fin.hp *= tw.enemyHp;
            }
            s.AddFloat(Field.W / 2, Field.SQY - 100, tw.desc, "#d7b8ff");
        }

        static int Live(BattleSim s) => WeeklyChallenge.Score(s.scroll / Mathf.Max(1, s.endScroll), s.kills, false, 0, 0);
        public string Hud(BattleSim s) => Dil.F("<color=#d7b8ff>{0}</color>   Puan <b>{1}</b>", tw.name, Live(s));
        public void Tick(BattleSim s, float dt) { }
        public bool Paused => false;
        public bool DrawOverlay(BattleView v, float VW) => false;

        bool won; int score; bool record; string text = "";
        public void OnEnd(BattleSim s)
        {
            var d = D;
            won = s.state == BattleState.Won;
            score = WeeklyChallenge.Score(s.scroll / Mathf.Max(1, s.endScroll), s.kills, won, won ? s.stars : 0, s.n);
            int before = d.weeklyWeek == WeeklyChallenge.Week(GameClock.UtcNow) ? d.weeklyBest : 0;
            var got = WeeklyChallenge.Submit(d, score, GameClock.UtcNow);
            record = score > before;
            var lines = new List<string>();
            var w = GameServices.Wallet;
            foreach (int t in got)
            {
                int gems = WeeklyChallenge.TierGems[t], gold = WeeklyChallenge.TierGold(d, t);
                w.Add(Currency.Diamonds, gems, WeeklyChallenge.Reason); w.Add(Currency.Gold, gold, WeeklyChallenge.Reason);
                lines.Add(Dil.F("<color=#ffd23f><b>{0} kademesi!</b></color> +{1} elmas  +{2} altın", WeeklyChallenge.TierNames[t], gems, gold));
            }
            if (won) { Daily.Add(d, "clear"); League.Add(d, League.PtsTowerBase); }
            text = string.Join("\n", lines);
            GameServices.Save.Save();
            GameServices.Analytics?.LogEvent("weekly_end", new Dictionary<string, object> { { "twist", tw.id }, { "score", score }, { "win", won } });
        }

        public void DrawResult(BattleView v, float VW)
        {
            var d = D;
            float pw = Mathf.Min(380, VW - 20), px = VW / 2 - pw / 2, py = 170;
            GUI.Box(new Rect(px, py, pw, 400), "", record ? UiSkin.CardGold : UiSkin.Card);
            GUI.Label(new Rect(px, py + 12, pw, 36), Dil.T("<color=#d7b8ff>Haftalık meydan okuma</color>"), ModeUi.CenterBig);
            GUI.Label(new Rect(px, py + 50, pw, 30), Dil.F("Puan: <b><size=24>{0}</size></b>", score), ModeUi.Center);
            GUI.Label(new Rect(px, py + 82, pw, 24), (record ? Dil.T("<color=#ffd23f>Haftanın yeni rekoru!</color>  ") : "") + Dil.F("En iyin: <b>{0}</b>", d.weeklyBest), ModeUi.Center);
            // kademe çubuğu
            float bx = px + 24, bw = pw - 48, by = py + 116;
            float top = WeeklyChallenge.TierScore[2];
            GUI.DrawTexture(new Rect(bx, by, bw, 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(.05f, .07f, .1f, .9f), 0, 6);
            GUI.DrawTexture(new Rect(bx, by, Mathf.Max(6, bw * Mathf.Clamp01(d.weeklyBest / top)), 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ModeUi.C("#b48cff"), 0, 6);
            for (int t = 0; t < 3; t++)
            {
                float tx = bx + bw * WeeklyChallenge.TierScore[t] / top;
                bool ok = d.weeklyBest >= WeeklyChallenge.TierScore[t];
                GUI.Label(new Rect(tx - 50, by + 14, 60, 30), $"<size=11><color={(ok ? "#ffd23f" : "#9aa6b8")}>{WeeklyChallenge.TierNames[t]}\n{WeeklyChallenge.TierScore[t]}</color></size>", ModeUi.Center);
            }
            GUI.Label(new Rect(px + 14, py + 160, pw - 28, 70), text, ModeUi.Small);
            float y = py + 236;
            if (GUI.Button(new Rect(px + 20, y, pw - 40, 50), Dil.T("Tekrar dene"), UiSkin.ButtonGreen)) { v.StartMode(new ChallengeMode()); return; }
            y += 58;
            if (PlayGames.Available && GUI.Button(new Rect(px + 20, y, pw - 40, 40), Dil.T("Haftalık sıralama ›"), new GUIStyle(UiSkin.Button) { fontSize = Access.Fs(14) }))
                PlayLeaderboards.Show("weekly", null, weekly: true);
            y += 48;
            if (GUI.Button(new Rect(px + 20, y, (pw - 50) / 2, 46), Dil.T("Modlar"), UiSkin.Button)) ModeUi.ToModes(v);
            if (GUI.Button(new Rect(px + 30 + (pw - 50) / 2, y, (pw - 50) / 2, 46), Dil.T("Üsse dön"), UiSkin.Button)) v.GoMenu();
        }
    }
}
