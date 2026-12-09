using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Kâbus: rozeti alınmış patronla daha zor tekrar savaş. Hak sınırı, bedeli, süre sınırı yok;
    /// ilk zafer ganimeti Efsanevi yapar ve elmas verir. Rozetler ekranından açılır.</summary>
    public class NightmareMode : IBattleMode
    {
        readonly int b;
        public NightmareMode(int boss) { b = Mathf.Clamp(boss, 0, BossRelics.Count - 1); }
        static SaveData D => GameServices.Save.Data;
        public string Id => "nightmare";
        public string Title => Dil.T("Kâbus · ") + BattleData.BossNames[b];
        public string Intro => Dil.T("KÂBUS");
        public int Level => Nightmare.Level(b);
        public float HardMul => 1;
        public float TimeLimit => 0;
        public void Configure(BattleMods m) { }
        public void Setup(BattleSim s) => Nightmare.Setup(s, b);
        public void Tick(BattleSim s, float dt) { }
        public bool Paused => false;
        public bool DrawOverlay(BattleView v, float VW) => false;

        public string Hud(BattleSim s) =>
            s.boss != null ? Dil.F("<color=#c07bff>Kâbus</color>   Patron: %{0:0}", Mathf.Max(0, s.boss.hp / s.boss.max) * 100) : Dil.T("<color=#c07bff>Kâbus</color>");

        bool won; int gems; float frac; string text = "";
        public void OnEnd(BattleSim s)
        {
            var d = D;
            won = s.state == BattleState.Won;
            frac = won ? 1 : s.boss == null ? 0 : Mathf.Clamp01(1 - s.boss.hp / s.boss.max);
            gems = 0;
            if (won)
            {
                gems = Nightmare.OnWin(d, b);
                if (gems > 0)
                {
                    ModeUi.Grant(new LevelReward { gems = gems }, "nightmare");
                    var rel = BossRelics.All[b];
                    text = Dil.F("<color=#ffb02e><b>{0} artık Efsanevi!</b></color>\n{1}\n<color=#9fe8ff>+{2} elmas</color>", rel.name, (BossRelics.Claimed(d, b) ? Dil.T("Ekipmandaki ganimetin güçlendi.") : Dil.T("Ganimeti Rozetler'den alınca Efsanevi gelir.")), gems);
                }
                else text = Dil.T("Bu Kâbus'u daha önce yendin. Ödülü bir kez verilir; istediğin kadar tekrar oynayabilirsin.");
            }
            else text = Dil.F("Patronun %{0:0} canını indirdin.\nAcele yok: ordunu ve ekipmanını güçlendirip istediğin zaman tekrar dene.", frac * 100);
            GameServices.Save.Save();
        }

        public void DrawResult(BattleView v, float VW)
        {
            float pw = Mathf.Min(380, VW - 20), px = VW / 2 - pw / 2, py = 200;
            GUI.Box(new Rect(px, py, pw, 330), "", won ? UiSkin.CardGold : UiSkin.Card);
            GUI.Label(new Rect(px, py + 12, pw, 40), won ? Dil.T("<color=#8be39d>Kâbus yenildi!</color>") : Dil.T("Kâbus kazandı"), ModeUi.CenterBig);
            GUI.Label(new Rect(px, py + 54, pw, 26), $"<color={BattleData.BossColors[b]}>{BattleData.BossNames[b]}</color>", ModeUi.Center);
            GUI.Label(new Rect(px + 14, py + 86, pw - 28, 100), text, ModeUi.Small);
            if (GUI.Button(new Rect(px + 20, py + 196, pw - 40, 54), Dil.T("Tekrar dene"), UiSkin.ButtonGreen)) { v.StartMode(new NightmareMode(b)); return; }
            if (GUI.Button(new Rect(px + 20, py + 258, pw - 40, 50), Dil.T("Rozetlere dön"), UiSkin.Button))
            {
                v.GoMenu(); GearScreen.tab = 1; GameFlow.I?.Show(GameScreen.Gear);
            }
        }
    }
}
