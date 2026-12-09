using SuruSavasi.Core;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Ekipman ekranı: kuşanılan 3 yuva, çanta, seçili eşyanın yükseltme/parçalama işlemleri ve elmasla sandık.</summary>
    public static class GearScreen
    {
        static int selId;
        public static int tab;   // 0 Ekipman, 1 Rozetler, 2 Bestiyer
        static readonly string[] Tabs = { Dil.T("Ekipman"), Dil.T("Rozetler"), Dil.T("Bestiyer") };
        static Vector2 scroll;
        static SaveData D => GameServices.Save.Data;
        static Wallet Wl => GameServices.Wallet;
        static Color C(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        public static void Draw(GameFlow flow, float x0, float w)
        {
            var label = UiSkin.Label; var small = UiSkin.Small; var btn = UiSkin.Button; var card = UiSkin.Card;
            if (GUI.Button(new Rect(x0, 48, 90, 40), Dil.T("‹ Geri"), btn)) { tab = 0; flow.Show(GameScreen.Heroes); return; }
            GUI.Label(new Rect(x0 + 100, 48, w - 100, 40), $"<b>{Tabs[tab]}</b>" + (tab == 0 ? Dil.F("   <color=#c07bff>Parça {0}</color>", D.shards) : ""), label);
            // Sekmeler: alınacak ödül varsa kırmızı ünlem
            float tw = (w - 12) / 3;
            for (int t = 0; t < 3; t++)
            {
                bool dot = t == 1 ? BossRelics.AnyClaim(D) : t == 2 && Bestiary.AnyClaim(D);
                string lb = Tabs[t] + (dot ? " <color=#ff5a4d><b>!</b></color>" : "");
                if (GUI.Button(new Rect(x0 + t * (tw + 6), 94, tw, 38), lb, t == tab ? UiSkin.ButtonGold : btn) && t != tab) { tab = t; SoundFx.Play("click"); }
            }
            if (tab == 1) { BadgeScreen.Draw(flow, x0, w, 140); return; }
            if (tab == 2) { BestiaryScreen.Draw(flow, x0, w, 140); return; }

            // Kuşanılan yuvalar
            float sw = (w - 16) / 3, y = 140;
            for (int s = 0; s < 3; s++)
            {
                var g = Gear.Equipped(D, s); var r = new Rect(x0 + s * (sw + 8), y, sw, 110);
                GUI.Box(r, "", card);
                if (g != null) GUI.DrawTexture(new Rect(r.x + 4, r.y + 4, r.width - 8, 5), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, C(Gear.Color(g)), 0, 2);
                GUI.Label(new Rect(r.x + 8, r.y + 10, r.width - 16, 22), $"<b>{Gear.SlotNames[s]}</b>", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
                GUI.Label(new Rect(r.x + 6, r.y + 32, r.width - 12, 46), g != null ? Dil.F("<color={0}><b>{1}</b></color>\nSv. {2}", Gear.Color(g), Gear.Name(g), g.lvl) : Dil.T("<color=#8b97a0>Boş</color>"), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(13) });
                if (g != null && GUI.Button(r, "", GUIStyle.none)) selId = g.id;
                if (g != null) GUI.Label(new Rect(r.x + 4, r.y + 78, r.width - 8, 30), Gear.Describe(g), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(10) });
            }
            y += 120;

            // Seçili eşya
            var sel = Gear.Find(D, selId);
            GUI.Box(new Rect(x0, y, w, 132), "", card);
            if (sel != null && sel.relic > 0) GUI.DrawTexture(new Rect(x0, y, w, 132), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .7f, .2f, .8f), 2, 10);
            if (sel == null) GUI.Label(new Rect(x0 + 14, y + 10, w - 28, 110), Dil.T("Bir eşyaya dokun. Eşyalar savaş ve savunma zaferlerinden düşer; patron bölümleri kesin eşya verir."), small);
            else
            {
                bool eq = Gear.IsEquipped(D, sel);
                GUI.Label(new Rect(x0 + 14, y + 6, w - 28, 26), Dil.F("<color={0}><b>{1}</b></color>  {2} {3} · Sv. {4}/{5}{6}", Gear.Color(sel), Gear.Name(sel), Gear.Kind(sel), Gear.SlotNames[sel.slot], sel.lvl, Gear.MaxLevel, (eq ? Dil.T("  <color=#8be39d>(kuşanılı)</color>") : "")), label);
                GUI.Label(new Rect(x0 + 14, y + 30, w - 28, 34), Gear.Describe(sel), new GUIStyle(small) { fontSize = Access.Fs(12), wordWrap = true });
                float bw = (w - 40) / 3, by = y + 64;
                GUI.enabled = !eq;
                if (GUI.Button(new Rect(x0 + 12, by, bw, 54), Dil.T("Kuşan"), btn)) { D.equipped[sel.slot] = sel.id; GameServices.Save.Save(); SoundFx.Play("power"); }
                int sh = Gear.UpgradeShards(sel), gg = Gear.UpgradeGold(sel);
                GUI.enabled = sel.lvl < Gear.MaxLevel && D.shards >= sh && Wl.CanAfford(Currency.Gold, gg);
                if (GUI.Button(new Rect(x0 + 20 + bw, by, bw, 54), sel.lvl < Gear.MaxLevel ? Dil.F("Yükselt\n<size=11>{0} parça + {1} altın</size>", sh, gg) : Dil.T("En üst"), UiSkin.ButtonGold))
                {
                    if (Wl.Spend(Currency.Gold, gg, "gear_up")) { D.shards -= sh; sel.lvl++; GameServices.Save.Save(); SoundFx.Play("power"); flow.ShowToast(Dil.F("{0} Sv. {1}!", Gear.Name(sel), sel.lvl)); }
                }
                GUI.enabled = !eq && sel.relic == 0;
                if (GUI.Button(new Rect(x0 + 28 + bw * 2, by, bw, 54), sel.relic > 0 ? Dil.T("Parçalanmaz") : Dil.F("Parçala\n<size=11>+{0} parça</size>", Gear.DismantleShards(sel)), btn)) { Gear.Dismantle(D, sel); selId = 0; GameServices.Save.Save(); SoundFx.Play("board"); }
                GUI.enabled = true;
            }
            y += 142;

            // Sandık
            if (GUI.Button(new Rect(x0, y, w, 46), Dil.F("Ekipman sandığı aç: {0} elmas  (Nadir ve üstü şansı yüksek)", Gear.ChestGems), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(14) }))
            {
                if (D.gear.Count >= Gear.BagSize && D.gear.TrueForAll(x => Gear.IsEquipped(D, x))) flow.ShowToast(Dil.T("Çanta dolu"));
                else if (Wl.Spend(Currency.Diamonds, Gear.ChestGems, "gear_chest"))
                {
                    var g = Gear.Roll(D, new System.Random(), 2); Gear.AddToBag(D, g); selId = g.id; GameServices.Save.Save(); SoundFx.Play("power");
                    flow.ShowToast($"{Gear.RarityNames[g.rarity]}: {Gear.Name(g)}!");
                    GameServices.Analytics?.LogEvent("gear_chest", new System.Collections.Generic.Dictionary<string, object> { { "rarity", g.rarity } });
                }
                else flow.ShowToast(Dil.T("Yeterli elmas yok"));
            }
            // Olasılıklar açmadan önce görünür (mağaza kuralı); yuva (Silah/Zırh/Muska) eşit şansla seçilir
            GUI.Label(new Rect(x0, y + 47, w, 20), Dil.F("<size=11><color=#c3ccd4>Olasılık: {0} · yuva eşit şans</color></size>", Gear.OddsText(D, 2)), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, wordWrap = false });
            y += 72;

            // Çanta
            GUI.Label(new Rect(x0, y, w, 24), Dil.F("<b>Çanta</b>  {0}/{1}", D.gear.Count, Gear.BagSize), small);
            y += 26;
            int cols = 4; float cw = (w - (cols - 1) * 6) / cols, ch = 58;
            int rows = (D.gear.Count + cols - 1) / cols;
            scroll = GUI.BeginScrollView(new Rect(x0, y, w + 16, 800 - y - 8), scroll, new Rect(0, 0, w, Mathf.Max(1, rows * (ch + 6))));
            for (int i = 0; i < D.gear.Count; i++)
            {
                var g = D.gear[i]; var r = new Rect((i % cols) * (cw + 6), (i / cols) * (ch + 6), cw, ch);
                GUI.Box(r, "", card);
                GUI.DrawTexture(new Rect(r.x + 3, r.y + 3, 5, r.height - 6), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, C(Gear.Color(g)), 0, 2);
                if (g.relic > 0) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .7f, .2f, .7f), 1.5f, 8);
                if (g.id == selId) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .9f, .3f, .18f), 0, 8);
                GUI.Label(new Rect(r.x + 10, r.y + 2, r.width - 12, r.height - 4), Dil.F("<color={0}><b>{1}</b></color>\n<size=11>Sv. {2}{3}</size>", Gear.Color(g), (g.relic > 0 ? Dil.T("Patron") : Gear.SlotNames[g.slot]), g.lvl, (Gear.IsEquipped(D, g) ? " ✓" : "")), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(13) });
                if (GUI.Button(r, "", GUIStyle.none)) { selId = g.id; SoundFx.Play("click"); }
            }
            GUI.EndScrollView();
        }
    }
}
