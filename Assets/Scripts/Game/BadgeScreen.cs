using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Patron rozetleri: 10 patron, yenilenler renkli, yenilmeyenler gölge. Seçilen patronun özel saldırısı,
    /// ganimeti ve ganimetin etkisi; rozeti olup ganimeti alınmamışsa "Ganimeti al".</summary>
    public static class BadgeScreen
    {
        static int sel = -1;
        static SaveData D => GameServices.Save.Data;
        static Color C(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        static void DrawSprite(Rect r, Sprite s, Color tint)
        {
            if (s == null) return;
            var t = s.texture; var tr = s.textureRect;
            var uv = new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height);
            var old = GUI.color; GUI.color = tint;
            GUI.DrawTextureWithTexCoords(r, t, uv, true);
            GUI.color = old;
        }

        public static void Draw(GameFlow flow, float x0, float w, float y)
        {
            var small = UiSkin.Small; var card = UiSkin.Card;
            int have = BossRelics.Badges(D);
            if (sel < 0) { sel = 0; for (int i = 0; i < BossRelics.Count; i++) if (BossRelics.CanClaim(D, i)) { sel = i; break; } }
            GUI.Label(new Rect(x0, y, w, 40), Dil.F("<b>Patron Rozetleri {0}/{1}</b>\n<size=12><color=#c3ccd4>Her rozet kalıcı +%1 hasar. İlk zafer patrona özel ganimet verir.</color></size>", have, BossRelics.Count), new GUIStyle(small) { fontSize = Access.Fs(15) });
            y += 46;

            int cols = 5; float cw = (w - (cols - 1) * 8) / cols, chh = cw * 1.25f;
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 6);
            for (int i = 0; i < BossRelics.Count; i++)
            {
                var r = new Rect(x0 + (i % cols) * (cw + 8), y + (i / cols) * (chh + 8), cw, chh);
                bool has = BossRelics.Has(D, i), claim = BossRelics.CanClaim(D, i);
                GUI.Box(r, "", card);
                if (i == sel) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .85f, .3f, .22f), 0, 8);
                if (has) GUI.DrawTexture(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .75f, .2f, .9f), 2.5f, 8);
                DrawSprite(new Rect(r.x + 2, r.y + 2, r.width - 4, r.width - 4), Art.Boss(i, 0), has ? Color.white : new Color(.08f, .08f, .12f, .9f));
                if (!has) GUI.Label(new Rect(r.x, r.y + r.width * .3f, r.width, 30), "<b>?</b>", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(22) });
                GUI.Label(new Rect(r.x, r.y + r.width - 2, r.width, chh - r.width), claim ? Dil.T("<color=#ffd23f><b>GANİMET</b></color>") : Dil.F("<size=11>Bölüm {0}</size>", (i + 1) * 10),
                    new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(12) });
                if (claim) GUI.DrawTexture(new Rect(r.xMax - 16, r.y + 4, 12, 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .3f, .25f, .6f + .4f * pulse), 0, 6);
                if (GUI.Button(r, "", GUIStyle.none)) { sel = i; SoundFx.Play("click"); }
            }
            y += 2 * (chh + 8) + 6;

            // Seçilen patron
            int b = Mathf.Clamp(sel, 0, BossRelics.Count - 1);
            var rel = BossRelics.All[b]; bool hb = BossRelics.Has(D, b), cl = BossRelics.CanClaim(D, b);
            float ch = hb ? 270 : 214;
            GUI.Box(new Rect(x0, y, w, ch), "", card);
            DrawSprite(new Rect(x0 + 6, y + 8, 110, 110), Art.Boss(b, Mathf.FloorToInt(Time.unscaledTime * 3) & 1), hb ? Color.white : new Color(.08f, .08f, .12f, .9f));
            string bossName = hb ? BattleData.BossNames[b] : "???";
            GUI.Label(new Rect(x0 + 124, y + 8, w - 132, 112),
                Dil.F("<b><color={0}>{1}</color></b>\n<size=12>Bölüm {2} patronu</size>\n<size=13><color=#ffb02e>Özel saldırı:</color> {3}</size>", BattleData.BossColors[b], bossName, (b + 1) * 10, Specials[b]),
                new GUIStyle(small) { fontSize = Access.Fs(15), wordWrap = true });
            GUI.Label(new Rect(x0 + 12, y + 122, w - 24, 50),
                Dil.F("<color=#ffb02e><b>Ganimet: {0}</b></color> <size=11>({1}, Epik)</size>\n<size=12>{2}</size>", rel.name, Gear.SlotNames[rel.slot], rel.perk),
                new GUIStyle(small) { fontSize = Access.Fs(14), wordWrap = true });
            var br = new Rect(x0 + 12, y + 174, w - 24, 38);
            if (hb)
            {
                // Kâbus: aynı patron daha zor; sınırsız deneme, ilk zafer ganimeti Efsanevi yapar
                bool nw = Nightmare.Won(D, b);
                var kr = new Rect(x0 + 12, y + ch - 50, w - 24, 44);
                string kl = nw ? Dil.T("<color=#ffd23f>Kâbus yenildi</color>  <size=11>(tekrar oyna)</size>") : Dil.F("Kâbus Savaşı  <size=11>İlk zafer: ganimet Efsanevi + {0} elmas</size>", Nightmare.WinGems);
                if (GUI.Button(kr, kl, new GUIStyle(UiSkin.Button) { richText = true, fontSize = Access.Fs(15) })) { SoundFx.Play("click"); flow.PlayMode(new NightmareMode(b)); return; }
            }
            if (cl)
            {
                if (GUI.Button(br, Dil.T("Ganimeti al"), UiSkin.ButtonGold))
                {
                    var g = BossRelics.Claim(D, b);
                    if (g != null) { GameServices.Save.Save(); SoundFx.Play("chest"); flow.ShowToast(Dil.F("{0} çantada!", Gear.Name(g))); }
                }
            }
            else GUI.Label(br, hb ? Dil.T("<color=#8be39d><b>Rozet ve ganimet alındı</b></color>  <size=11>(Ekipman'dan kuşan)</size>") : Dil.F("<color=#c3ccd4>Bölüm {0}'u geçince rozet ve ganimet senin</color>", (b + 1) * 10),
                new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(13) });
        }

        static readonly string[] Specials =
        {
            Dil.T("Şapka Bumerangı: döner gelir, iki kez vurabilir"), Dil.T("Yer Yarığı: kırmızı şeritten çık"), Dil.T("Zehir Yağmuru: dairelerden uzak dur"),
            Dil.T("Buz Nefesi: buz parçaları ateşini yavaşlatır"), Dil.T("Ölüleri Çağır: mezarlardan zombi kalkar"), Dil.T("Ateş Duvarı: tek boşluktan geç"),
            Dil.T("Kara Kılıç: durdurulamaz kılıç dalgaları"), Dil.T("Kusma: asit birikintileri bırakır"), Dil.T("Gölge Adımı: ışınlanır, hançer atar"), Dil.T("Kara Delik: orduyu içine çeker")
        };
    }
}
