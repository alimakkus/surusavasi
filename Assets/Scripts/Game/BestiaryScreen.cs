using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Bestiyer (zombi rehberi): 12 tür. Görülmeyenler gölge. Kendiliğinden dolar; oyuncunun yapacağı tek şey
    /// istediği zaman "Ödülleri al" demek. Seçilen türün yeteneği, nasıl yenileceği ve ustalık ilerlemesi.</summary>
    public static class BestiaryScreen
    {
        static int sel = -1;
        static SaveData D => GameServices.Save.Data;

        /// <summary>Hücreden karakterin çevresini kesip çizer (boyu küçük türler de kartı doldursun).</summary>
        public static void DrawEnemy(Rect r, string id, int map, int frame, Color tint)
        {
            var s = Art.Enemy(map, id, frame); if (s == null) return;
            var t = s.texture; var tr = s.textureRect; float k = tr.width / 256f;
            float h = BattleView.TypeH.TryGetValue(id, out var hh) ? hh : 104;
            float win = Mathf.Clamp(h * 1.3f, 118, 240), x0 = 128 - win / 2, y0 = 210 - win;
            var uv = new Rect((tr.x + x0 * k) / t.width, (tr.y + (256 - (y0 + win)) * k) / t.height, win * k / t.width, win * k / t.height);
            var old = GUI.color; GUI.color = tint; GUI.DrawTextureWithTexCoords(r, t, uv, true); GUI.color = old;
        }

        static int MapOf(int i)
        {
            var T = BattleData.Types[Bestiary.Order[i]];
            return T.maps != null && T.maps.Length > 0 ? T.maps[0] : BattleData.MapOf(Mathf.Max(1, T.unlock));
        }

        static void Dots(float x, float y, int have, int max, float sz)
        {
            for (int j = 0; j < max; j++)
                GUI.DrawTexture(new Rect(x + j * (sz + 4), y, sz, sz), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                    j < have ? new Color(1, .82f, .2f) : new Color(1, 1, 1, .18f), 0, sz / 2);
        }

        public static void Draw(GameFlow flow, float x0, float w, float y)
        {
            var small = UiSkin.Small; var card = UiSkin.Card;
            int n = Bestiary.Count;
            GUI.Label(new Rect(x0, y, w, 40), Dil.F("<b>Bestiyer</b>  Keşfedilen {0}/{1} · Ustalık {2}/{3}\n<size=12><color=#c3ccd4>Kendiliğinden dolar: zombiyi görmen ve öldürmen yeter. Ustalık o türe kalıcı hasar verir.</color></size>", Bestiary.SeenCount(D), n, Bestiary.StarCount(D), n * 3),
                new GUIStyle(small) { fontSize = Access.Fs(15), wordWrap = true });
            y += 46;
            int pg = Bestiary.PendingGems(D);
            if (pg > 0)
            {
                if (GUI.Button(new Rect(x0, y, w, 40), Dil.F("Ödülleri al: +{0} elmas", pg), UiSkin.ButtonGold))
                {
                    int g = Bestiary.ClaimAll(D);
                    if (g > 0) { GameServices.Wallet?.Add(Currency.Diamonds, g, "bestiary"); GameServices.Save.Save(); SoundFx.Play("chest"); flow.ShowToast(Dil.F("+{0} elmas", g)); }
                }
                y += 46;
            }
            if (sel < 0) { sel = 0; for (int i = 0; i < n; i++) if (Bestiary.PendingGems(D, i) > 0) { sel = i; break; } }

            int cols = 4; float cw = (w - (cols - 1) * 6) / cols, ch = cw * 1.08f;
            int frame = Mathf.FloorToInt(Time.unscaledTime * 3) & 1;
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x0 + (i % cols) * (cw + 6), y + (i / cols) * (ch + 6), cw, ch);
                bool seen = Bestiary.Seen(D, i);
                GUI.Box(r, "", card);
                if (i == sel) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .85f, .3f, .22f), 0, 8);
                DrawEnemy(new Rect(r.x + 4, r.y + 2, r.width - 8, r.width - 8), Bestiary.Order[i], MapOf(i), i == sel ? frame : 0, seen ? Color.white : new Color(.06f, .06f, .1f, .9f));
                if (!seen) GUI.Label(new Rect(r.x, r.y + r.width * .25f, r.width, 30), "<b>?</b>", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(22) });
                if (seen) Dots(r.x + r.width / 2 - 23, r.yMax - 13, Bestiary.Mastery(D, i), 3, 10);
                else GUI.Label(new Rect(r.x, r.yMax - 18, r.width, 16), Dil.F("<size=10>Bölüm {0}</size>", Bestiary.FirstLevel(i)), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
                if (Bestiary.PendingGems(D, i) > 0) GUI.DrawTexture(new Rect(r.xMax - 14, r.y + 4, 10, 10), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .3f, .25f, 1), 0, 5);
                if (GUI.Button(r, "", GUIStyle.none)) { sel = i; SoundFx.Play("click"); }
            }
            y += 3 * (ch + 6) + 4;

            // Seçilen tür
            int b = Mathf.Clamp(sel, 0, n - 1); var T = BattleData.Types[Bestiary.Order[b]]; bool sn = Bestiary.Seen(D, b);
            float dh = Mathf.Min(196, 800 - y - 6);
            GUI.Box(new Rect(x0, y, w, dh), "", card);
            DrawEnemy(new Rect(x0 + 6, y + 6, 96, 96), T.id, MapOf(b), frame, sn ? Color.white : new Color(.06f, .06f, .1f, .9f));
            if (!sn)
            {
                GUI.Label(new Rect(x0 + 110, y + 10, w - 120, 90), Dil.F("<b>???</b>\n<size=13>Henüz karşılaşmadın. Bölüm {0} civarında karşına çıkar.</size>", Bestiary.FirstLevel(b)), new GUIStyle(small) { fontSize = Access.Fs(15), wordWrap = true });
                return;
            }
            int k = Bestiary.Kills(D, b), m = Bestiary.Mastery(D, b);
            BattleSim.AbilityText.TryGetValue(T.id, out var ab);
            GUI.Label(new Rect(x0 + 110, y + 6, w - 118, 96), $"<b>{T.nameTr}</b>\n<size=12><color=#ffb02e>{ab}</color></size>", new GUIStyle(small) { fontSize = Access.Fs(15), wordWrap = true });
            Dots(x0 + 112, y + 84, m, 3, 12);
            GUI.Label(new Rect(x0 + 164, y + 80, w - 172, 20), m > 0 ? Dil.F("<size=12>Bu türe +%{0} hasar</size>", Mathf.RoundToInt(m * Bestiary.TierDmg * 100)) : Dil.T("<size=12>Ustalık yok</size>"), small);
            GUI.Label(new Rect(x0 + 12, y + 106, w - 24, 44), Dil.F("<size=12><b>Nasıl yenilir:</b> {0}</size>", Bestiary.Tips[b]), new GUIStyle(small) { wordWrap = true });
            // ustalık çubuğu
            float by = y + 152, bw = w - 24;
            if (m < Bestiary.KillAt.Length)
            {
                int from = m == 0 ? 0 : Bestiary.KillAt[m - 1], to = Bestiary.KillAt[m];
                float f = Mathf.Clamp01((k - from) / (float)(to - from));
                GUI.DrawTexture(new Rect(x0 + 12, by, bw, 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .4f), 0, 6);
                GUI.DrawTexture(new Rect(x0 + 12, by, Mathf.Max(12, bw * f), 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .78f, .2f), 0, 6);
                GUI.Label(new Rect(x0 + 12, by + 14, bw, 20), Dil.F("<size=12>Öldürülen {0} / {1} → {2}. kademe: +%3 hasar ve {3} elmas</size>", k, to, m + 1, Bestiary.TierGems[m]), small);
            }
            else GUI.Label(new Rect(x0 + 12, by, bw, 30), Dil.F("<size=12><color=#ffd23f>Usta! Öldürülen {0}. Bütün kademeler tamam.</color></size>", k), small);
        }
    }
}
