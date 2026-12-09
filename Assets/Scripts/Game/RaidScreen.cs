using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Köy Yağması ekranı: arena ve kupa, ordu durumu, 3 rakip köy (ganimet, kupa, zorluk, SALDIR), yeni rakipler;
    /// Savunma sekmesi: bot köylerin saldırıları, kalkan, intikam.</summary>
    public static class RaidScreen
    {
        static SaveData D => GameServices.Save.Data;
        static int tab; // 0 rakipler, 1 savunma
        static float scroll;
        static GUIStyle sm, lb, tiny;
        static GUIStyle Sm => sm ??= new GUIStyle(UiSkin.Small) { richText = true, wordWrap = true, fontSize = Access.Fs(13) };
        static GUIStyle Lb => lb ??= new GUIStyle(UiSkin.Label) { richText = true, wordWrap = true };
        static GUIStyle Tiny => tiny ??= new GUIStyle(UiSkin.Small) { richText = true, alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(11), normal = { textColor = Color.white } };

        public static void Open(GameFlow flow, int t = 0)
        {
            tab = t; scroll = 0;
            Raid.Tick(D); GameServices.Save.Save();
            flow.Show(GameScreen.Raid);
        }

        static void Fill(Rect r, Color c, float rad = 0) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, rad);
        static void Bar(Rect r, float f, Color c)
        {
            Fill(r, new Color(0, 0, 0, .5f), r.height / 2);
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(f), r.height), c, r.height / 2);
        }

        public static void Draw(GameFlow flow, float x0, float w)
        {
            var d = D;
            if (GUI.Button(new Rect(x0, 48, 90, 40), Dil.T("‹ Geri"), UiSkin.Button)) { flow.Show(GameScreen.Base); return; }
            GUI.Label(new Rect(x0 + 100, 48, w - 100, 40), Dil.T("<b>Köy Yağması</b>"), new GUIStyle(Lb) { fontSize = Access.Fs(22), alignment = TextAnchor.MiddleLeft });

            // --- Arena kartı ---
            float y = 96;
            var ac = new Rect(x0, y, w, 112);
            GUI.Box(ac, "", UiSkin.CardGold);
            int ar = Raid.ArenaOf(d); var (cur, need) = Raid.ArenaProgress(d);
            GUI.Label(new Rect(ac.x + 14, ac.y + 8, w - 28, 26), Dil.F("<b><color={0}>{1}</color></b>   <size=14>{2} kupa</size>  <size=11>(en iyi {3})</size>", Raid.ArenaColors[ar], Raid.ArenaNames[ar], d.raidTrophies, d.raidBest), Lb);
            Bar(new Rect(ac.x + 14, ac.y + 40, w - 28, 12), need > 0 ? cur / (float)need : 1, ModeUi.C(Raid.ArenaColors[ar]));
            GUI.Label(new Rect(ac.x + 14, ac.y + 54, w - 28, 20), need > 0 ? Dil.F("<size=11>{0}: {1} kupa kaldı · galibiyet bonusu {2} altın</size>", Raid.ArenaNames[ar + 1], need - cur, UiSkin.Short(Raid.WinBonus(d))) : Dil.F("<size=11>En üst arena · galibiyet bonusu {0} altın</size>", UiSkin.Short(Raid.WinBonus(d))), Sm);
            int cap = Troops.Capacity(d);
            string army = cap <= 0 ? Dil.T("<color=#ffb02e>Kışla yok</color>") : Dil.F("Ordu <b>{0}/{1}</b>", d.troops, cap) + (d.trainQueue > 0 ? Dil.F(" <size=11>(+{0} eğitimde)</size>", d.trainQueue) : "");
            string shield = Raid.Shielded(d) ? Dil.F("  ·  <color=#7fe8ff>Kalkan {0}sa {1}dk</color>", Raid.ShieldLeft(d).Hours, Raid.ShieldLeft(d).Minutes) : "";
            GUI.Label(new Rect(ac.x + 14, ac.y + 78, w - 28, 26), $"<size=13>{army}{shield}</size>", Sm);
            y += 120;

            // --- Sekmeler ---
            int unseen = Raid.Unseen(d);
            float tw = (w - 8) / 2;
            if (GUI.Button(new Rect(x0, y, tw, 40), Dil.T("Rakipler"), tab == 0 ? UiSkin.ButtonGold : UiSkin.Button)) { tab = 0; scroll = 0; }
            var sr = new Rect(x0 + tw + 8, y, tw, 40);
            if (GUI.Button(sr, unseen > 0 ? Dil.F("Savunma ({0})", unseen) : Dil.T("Savunma"), tab == 1 ? UiSkin.ButtonGold : UiSkin.Button)) { tab = 1; scroll = 0; Raid.MarkSeen(d); GameServices.Save.Save(); }
            if (unseen > 0 && tab != 1) { float pu = 1 + .15f * Mathf.Sin(Time.time * 6); Fill(new Rect(sr.xMax - 10 - 6 * pu, sr.y - 4 - 6 * pu, 14 * pu, 14 * pu), new Color(.88f, .27f, .23f), 7 * pu); }
            y += 48;
            if (tab == 1 && unseen > 0) { Raid.MarkSeen(d); GameServices.Save.Save(); }
            if (tab == 0) Opponents(flow, d, x0, y, w); else Defense(flow, d, x0, y, w);
        }

        static string Difficulty(float hard) => hard < .95f ? Dil.T("<color=#8be39d>Kolay</color>") : hard < 1.07f ? Dil.T("<color=#ffd23f>Dengeli</color>") : Dil.T("<color=#ff8a65>Güçlü</color>");

        static void VillageCard(GameFlow flow, SaveData d, Raid.Village v, Rect r)
        {
            GUI.Box(r, "", v.revenge ? UiSkin.CardGold : UiSkin.Card);
            var sp = Art.Building(BuildingKind.Headquarters, Mathf.Clamp(v.hq, 1, 10));
            if (sp != null) DialogBox.DrawSprite(new Rect(r.x + 4, r.y + 6, 96, r.height - 12), sp);
            float x = r.x + 106, w = r.width - 116;
            GUI.Label(new Rect(x, r.y + 6, w, 24), $"<b>[{v.tag}] {v.name}</b>" + (v.revenge ? Dil.T("  <color=#ff8a65><size=12>İNTİKAM +%50</size></color>") : ""), Lb);
            GUI.Label(new Rect(x, r.y + 30, w, 20), Dil.F("<size=12>{0} · Karargâh Sv.{1} · güç {2:N0} · {3} kupa · {4}</size>", v.owner, v.hq, v.power, v.trophies, Difficulty(v.hard)), Sm);
            float ix = x;
            ix += UiSkin.IconValue(ix, r.y + 52, 24, "gold", UiSkin.Short(v.LootGold), new Color(1, .86f, .3f)) + 8;
            ix += UiSkin.IconValue(ix, r.y + 52, 24, "iron", UiSkin.Short(v.LootIron), new Color(.8f, .85f, .9f)) + 8;
            UiSkin.IconValue(ix, r.y + 52, 24, "food", UiSkin.Short(v.LootFood), new Color(.6f, .9f, .6f));
            int win = Raid.TrophyGain(d, v, 3), lose = Raid.TrophyGain(d, v, 0);
            GUI.Label(new Rect(x, r.y + 80, w - 120, 36), Dil.F("<size=11>Kupa: <color=#8be39d>+{0}</color> / <color=#ff8a65>{1}</color>\nGanimet yıkım yüzdesi kadar</size>", win, lose), Sm);
            string err = Raid.CanAttack(d);
            if (GUI.Button(new Rect(r.xMax - 118, r.yMax - 52, 108, 44), Dil.T("SALDIR"), err == null ? UiSkin.ButtonRed : UiSkin.ButtonGray))
            {
                if (err != null) { flow.ShowToast(err); return; }
                SoundFx.Play("promote"); GameServices.Save.Save(); flow.PlayMode(new RaidMode(v));
            }
        }

        static void Opponents(GameFlow flow, SaveData d, float x0, float y, float w)
        {
            string err = Raid.CanAttack(d);
            if (err != null)
            {
                GUI.Label(new Rect(x0, y, w, 40), $"<color=#ffb02e>{err}</color>", new GUIStyle(Sm) { alignment = TextAnchor.MiddleCenter });
                y += 40;
            }
            foreach (var v in Raid.Opponents(d)) { VillageCard(flow, d, v, new Rect(x0, y, w, 124)); y += 132; }
            int nc = Raid.NextCost(d);
            if (GUI.Button(new Rect(x0, y, w, 46), Dil.F("Yeni rakipler  <size=12>({0} altın)</size>", UiSkin.Short(nc)), new GUIStyle(UiSkin.Button) { richText = true }))
            {
                if (GameServices.Wallet.Spend(Currency.Gold, nc, "raid_next")) { Raid.NextOpponents(d); GameServices.Save.Save(); SoundFx.Play("click"); }
                else flow.ShowToast(Dil.T("Yeterli altın yok"));
            }
            y += 52;
            GUI.Label(new Rect(x0, y, w, 50), Dil.T("<size=11>Saldırınca eğitimli askerlerinin hepsi savaşa katılır. Köyün muhafızını yenersen 2 yıldız, ordunun yarısı ayaktayken yenersen 3 yıldız.</size>"), Sm);
        }

        static string Ago(long at)
        {
            var s = System.TimeSpan.FromMilliseconds(Mathf.Max(0, Raid.Clock() - at));
            return s.TotalHours >= 24 ? Dil.F("{0} gün önce", (int)s.TotalDays) : s.TotalHours >= 1 ? Dil.F("{0} sa önce", (int)s.TotalHours) : Dil.F("{0} dk önce", s.Minutes);
        }

        static void Defense(GameFlow flow, SaveData d, float x0, float y, float w)
        {
            GUI.Label(new Rect(x0, y, w, 44), Dil.F("<size=12>Savunma gücün: <b>%{0:0}</b> (Kale Duvarı + Gözetleme Kulesi). Her kaynaktan <b>{1}</b> korunur. Yağmalanırsan {2} saat kalkan.</size>", Raid.DefenseChance(d) * 100, UiSkin.Short(Raid.Protected(d)), Raid.ShieldHours), Sm);
            y += 48;
            var log = Raid.Log(d);
            if (log.Count == 0)
            {
                GUI.Label(new Rect(x0, y, w, 60), d.raidCount == 0 ? Dil.T("İlk yağmanı yaptıktan sonra başka köyler de sana saldırmaya başlar.") : Dil.T("Henüz kimse saldırmadı."), new GUIStyle(Sm) { alignment = TextAnchor.MiddleCenter });
                return;
            }
            float viewH = 800 - y - 12, rowH = 92;
            var view = new Rect(x0, y, w, viewH);
            GUI.BeginGroup(view);
            float yy = -scroll;
            foreach (var e in log)
            {
                var r = new Rect(0, yy, w, rowH - 8);
                if (r.yMax > 0 && r.y < viewH)
                {
                    GUI.Box(r, "", e.held ? UiSkin.Card : UiSkin.CardDark);
                    GUI.Label(new Rect(r.x + 12, r.y + 6, w - 140, 22), $"<b>{e.name}</b> <size=11>{e.owner} · {Ago(e.at)}</size>", Lb);
                    string res = e.held ? Dil.F("<color=#8be39d>Savunma tuttu</color>  <size=12>+{0} kupa</size>", e.trophies)
                                        : Dil.F("<color=#ff8a65>Yağmalandın</color>  <size=12>−{0} altın −{1} demir −{2} yiyecek · {3} kupa</size>", UiSkin.Short(e.gold), UiSkin.Short(e.iron), UiSkin.Short(e.food), e.trophies);
                    GUI.Label(new Rect(r.x + 12, r.y + 32, w - 140, 44), res, Sm);
                    var rv = Raid.Revenge(d, e);
                    if (rv != null && GUI.Button(new Rect(r.xMax - 120, r.y + 18, 110, 44), Dil.T("İNTİKAM"), Raid.CanAttack(d) == null ? UiSkin.ButtonRed : UiSkin.ButtonGray))
                    {
                        string err = Raid.CanAttack(d);
                        if (err != null) flow.ShowToast(err); else { SoundFx.Play("promote"); GameServices.Save.Save(); flow.PlayMode(new RaidMode(rv)); }
                    }
                    else if (!e.held && e.revenged) GUI.Label(new Rect(r.xMax - 120, r.y + 18, 110, 44), Dil.T("<size=12>İntikam alındı</size>"), Tiny);
                }
                yy += rowH;
            }
            GUI.EndGroup();
            float maxS = Mathf.Max(0, log.Count * rowH - viewH);
            var ev = Event.current;
            if (ev.type == EventType.MouseDrag && view.Contains(ev.mousePosition)) { scroll = Mathf.Clamp(scroll - ev.delta.y, 0, maxS); ev.Use(); }
            if (ev.type == EventType.ScrollWheel && view.Contains(ev.mousePosition)) { scroll = Mathf.Clamp(scroll + ev.delta.y * 20, 0, maxS); ev.Use(); }
        }

        public static bool Todo(SaveData d) => Raid.AnyTodo(d);
    }

    // =====================================================================
    /// <summary>Köy yağması savaşı: köyün önündeki yol (kapılar, fıçılar) + köy muhafızı. Eğitimli askerler orduya katılır.
    /// Yıkım kadar ganimet, yıldıza göre kupa.</summary>
    public class RaidMode : IBattleMode
    {
        static SaveData D => GameServices.Save.Data;
        readonly Raid.Village v; Raid.Result res; int troops;
        public RaidMode(Raid.Village v) { this.v = v; }
        public string Id => "raid";
        public string Title => $"[{v.tag}] {v.name}";
        public string Intro => v.revenge ? Dil.T("İNTİKAM!") : Dil.T("YAĞMA!");
        public int Level => Raid.BattleLevel(D);
        public float HardMul => v.hard;
        public float TimeLimit => 0;
        public void Configure(BattleMods m)
        {
            var d = D; Troops.Tick(d, BaseLogic.Now); troops = Troops.TakeForBattle(d); m.startBonus += troops; GameServices.Save.Save();
        }
        public void Setup(BattleSim s)
        {
            Raid.SetupBattle(s, v);
            if (troops > 0) s.AddFloat(Field.W / 2, Field.SQY - 90, Dil.F("+{0} eğitimli asker", troops), "#8be39d");
        }
        public void Tick(BattleSim s, float dt) { }
        public bool Paused => false;
        public bool DrawOverlay(BattleView view, float VW) => false;
        public string Hud(BattleSim s) { float de = Raid.Destruction(s); int st = Raid.Stars(s, de); return Dil.F("Yıkım %{0:0}", de * 100) + (st > 0 ? "  " + new string('★', st) : ""); }
        public void OnEnd(BattleSim s)
        {
            var d = D; float de = Raid.Destruction(s); int st = Raid.Stars(s, de);
            res = Raid.Finish(d, v, de, st);
            ModeUi.Grant(res.loot, "raid"); Daily.Add(d, "raid");
            GameServices.Save.Save();
        }
        public void DrawResult(BattleView view, float VW)
        {
            float pw = Mathf.Min(380, VW - 20), px = VW / 2 - pw / 2, py = 200;
            GUI.Box(new Rect(px, py, pw, 330), "", res.stars > 0 ? UiSkin.CardGold : UiSkin.Card);
            GUI.Label(new Rect(px, py + 10, pw, 40), res.stars > 0 ? Dil.F("{0} yağmalandı!", v.name) : Dil.T("Saldırı püskürtüldü"), ModeUi.CenterBig);
            string stars = "";
            for (int i = 0; i < 3; i++) stars += i < res.stars ? "<color=#ffd23f>★</color>" : "<color=#555b66>★</color>";
            GUI.Label(new Rect(px, py + 52, pw, 44), $"<size=36>{stars}</size>", ModeUi.Center);
            string t = Dil.F("Yıkım <b>%{0:0}</b>\n{1}", res.destr * 100, ModeUi.RewardLine(res.loot)) + (res.bonus > 0 ? Dil.F("\n<size=12>(galibiyet bonusu {0} altın dahil)</size>", UiSkin.Short(res.bonus)) : "") +
                       Dil.F("\n\n<b>{0}{1} kupa</b> → {2}  <color={3}>{4}</color>", (res.trophies >= 0 ? "+" : ""), res.trophies, D.raidTrophies, Raid.ArenaColors[Raid.ArenaOf(D)], Raid.ArenaNames[Raid.ArenaOf(D)]);
            GUI.Label(new Rect(px + 12, py + 100, pw - 24, 150), t, ModeUi.Small);
            float by = py + 262, bw = (pw - 50) / 2;
            if (GUI.Button(new Rect(px + 20, by, bw, 50), Dil.T("Yağmaya dön"), UiSkin.ButtonGold)) { view.GoMenu(); RaidScreen.Open(GameFlow.I); }
            if (GUI.Button(new Rect(px + 30 + bw, by, bw, 50), Dil.T("Üsse dön"), UiSkin.Button)) view.GoMenu();
        }
    }
}
