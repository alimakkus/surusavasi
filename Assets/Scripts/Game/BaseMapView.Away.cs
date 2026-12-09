using System.Collections.Generic;
using SuruSavasi.Core;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Oyuncunun ne zamandan beri uzakta olduğunu izler: açılışta son kayıt anı, arka plandan dönüşte uygulamanın
    /// arka plana geçtiği an.</summary>
    public static class AwayTracker
    {
        static long from = -1, pausedAt;
        static bool pending = true;

        public static void OnPause() => pausedAt = GameClock.UnixMs;
        public static void OnResume() { if (pausedAt > 0) { from = pausedAt; pending = true; } }

        /// <summary>Bir kez döner; sonraki çağrılar (yeni dönüşe kadar) null.</summary>
        public static AwayReport Take(SaveData d)
        {
            if (!pending || d == null) return null;
            pending = false;
            long f = from > 0 ? from : d.loadedSavedAt;
            return Away.Build(d, f, GameClock.UnixMs);
        }
    }

    /// <summary>"Sen yokken" penceresi: biriken üretim, biten inşaatlar, hazır askerler, dönen seferler ve hoş geldin hediyesi.
    /// "Hepsini topla" üretimi, dönen seferleri ve hediyeyi tek dokunuşta verir.</summary>
    public partial class BaseMapView
    {
        AwayReport away;

        /// <summary>Üretim/inşaat işlenmeden önce çağrılır ki biten inşaatlar özete girsin.</summary>
        void AwaySnapshot()
        {
            if (away != null && awayShown && popup != Popup.Away) away = null;   // X ile kapatıldı (hediye sonraki dönüşe kalır)
            if (away == null) { away = AwayTracker.Take(D); if (away != null) awayShown = false; }
            if (away != null && !awayShown && popup == Popup.None && !ConsentScreen.Needed && previewTheme == null && def == null)
            {
                awayShown = true; popup = Popup.Away; SoundFx.Play("power");
                GameServices.Analytics?.LogEvent("welcome_back", new Dictionary<string, object> { { "hours", (int)(away.awayMs / 3600000) }, { "gift", away.HasGift } });
            }
        }
        bool awayShown;

        static string Res(int g, int i, int f)
        {
            var l = new List<string>();
            if (g > 0) l.Add(Dil.F("<color=#ffd23f>+{0} altın</color>", g));
            if (i > 0) l.Add(Dil.F("<color=#b0bec5>+{0} demir</color>", i));
            if (f > 0) l.Add(Dil.F("<color=#8be39d>+{0} yiyecek</color>", f));
            return string.Join("  ", l);
        }

        float AwayHeight()
        {
            var r = away; if (r == null) return 300;
            float hh = 80 + 90;
            if (r.HasLoot) hh += r.storageFull ? 54 : 44;
            if (r.builds.Count > 0) hh += 44;
            if (r.troopsReady > 0) hh += 34;
            if (r.marchesBack > 0) hh += 44;
            if (r.HasGift) hh += 90;
            return Mathf.Max(300, hh);
        }

        void AwayPopup(float x, float y, float w, float h, GUIStyle head)
        {
            var r = away; if (r == null) { popup = Popup.None; return; }
            GUI.Label(new Rect(x + 16, y + 10, w - 70, 36), Dil.T("Tekrar hoş geldin!"), head);
            var sm = new GUIStyle(small) { wordWrap = true, richText = true, fontSize = Access.Fs(14) };
            GUI.Label(new Rect(x + 18, y + 48, w - 36, 24), Dil.F("<color=#9fe8ff>{0} uzaktaydın. Sen yokken:</color>", Away.Duration(r.awayMs)), sm);

            float ly = y + 80;
            void Line(string icon, string text, float hh = 44)
            {
                var ic = UiSkin.Icon(icon);
                if (ic != null) GUI.DrawTexture(new Rect(x + 18, ly + 4, 28, 28), ic);
                GUI.Label(new Rect(x + 54, ly, w - 74, hh), text, sm);
                ly += hh + 4;
            }
            if (r.HasLoot)
                Line("gold", Dil.T("Depolarda birikti: ") + Res(r.gold, r.iron, r.food)
                    + (r.storageFull ? Dil.T("\n<size=12><color=#ff8a80>Depolar doldu, üretim durmuştu (en çok 8 saat birikir)</color></size>") : ""), r.storageFull ? 50 : 40);
            if (r.builds.Count > 0)
            {
                var names = new List<string>(); foreach (var b in r.builds) names.Add(Dil.F("{0} Sv. {1}", BaseLogic.Def(b.kind).name, b.level));
                Line("up", Dil.T("İnşaat bitti: <b>") + string.Join(", ", names) + "</b>", 40);
            }
            if (r.troopsReady > 0) Line("energy", Dil.F("Askerler hazır: <b>{0}</b> yeni asker", r.troopsReady), 30);
            if (r.marchesBack > 0) Line("star", Dil.F("Seferden dönen birlik: <b>{0}</b> (ganimetleri birlikte toplanır)", r.marchesBack), 40);
            if (r.HasGift)
            {
                ly += 4;
                var gr = new Rect(x + 14, ly, w - 28, 78);
                GUI.Box(gr, "", card);
                GUI.DrawTexture(new Rect(gr.x + 3, gr.y + 3, gr.width - 6, gr.height - 6), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, .82f, .25f, .16f), 0, 8);
                GUI.Label(new Rect(gr.x + 12, gr.y + 6, gr.width - 24, 26), Dil.T("<b><color=#ffd23f>Hoş geldin hediyesi</color></b>"), new GUIStyle(sm) { fontSize = Access.Fs(16) });
                GUI.Label(new Rect(gr.x + 12, gr.y + 32, gr.width - 24, 44), Dil.F("<color=#9fe8ff>+{0} elmas</color>  <color=#ffd23f>+{1} altın</color>  <color=#b0bec5>+{2} demir</color>  <color=#8be39d>+{3} yiyecek</color>", r.giftGems, r.giftGold, r.giftIron, r.giftFood), sm);
                ly += 86;
            }

            bool any = r.HasLoot || r.HasGift || r.marchesBack > 0;
            if (GUI.Button(new Rect(x + 20, y + h - 70, w - 40, 54), any ? Dil.T("Hepsini topla") : Dil.T("Tamam"), UiSkin.ButtonGold))
            {
                if (any) CollectAway(r); else SoundFx.Play("click");
                away = null; popup = Popup.None;
                founderCheckAt = Time.unscaledTime + 1.5f;
            }
        }

        void CollectAway(AwayReport r)
        {
            var hp = Pos[BuildingKind.Headquarters];
            var (g, i, f) = BaseLogic.Collect(D);
            int kinds = 0;
            if (g > 0) { Wl.Add(Currency.Gold, g, "production"); kinds++; }
            if (i > 0) { Wl.Add(Currency.Iron, i, "production"); kinds++; }
            if (f > 0) { Wl.Add(Currency.Food, f, "production"); kinds++; }
            for (int k = 0; k < kinds; k++) { Daily.Add(D, "gather"); Quests.Add(D, "gather"); }
            if (r.marchesBack > 0)
            {
                var rw = Expedition.Collect(D, out int cnt);
                if (cnt > 0) { ModeUi.Grant(rw, "map_gather"); Daily.Add(D, "map_gather", cnt); Daily.Add(D, "gather", cnt); }
            }
            if (r.HasGift)
            {
                Wl.Add(Currency.Diamonds, r.giftGems, Away.GiftReason);
                Wl.Add(Currency.Gold, r.giftGold, Away.GiftReason); Wl.Add(Currency.Iron, r.giftIron, Away.GiftReason); Wl.Add(Currency.Food, r.giftFood, Away.GiftReason);
                Away.MarkGift(D, BaseLogic.Now);
                AddFloat(hp.x, hp.y - 120, Dil.F("+{0} elmas", r.giftGems), Gem);
            }
            GameServices.Save.Save();
            SoundFx.Play("chest");
            AddFloat(hp.x, hp.y - 94, Dil.F("+{0} altın  +{1} demir  +{2} yiyecek", g + r.giftGold, i + r.giftIron, f + r.giftFood), Gold);
            Burst(hp.x, hp.y - 60, 40, new[] { Gold, Color.white, Gem, Food }, 160, 80);
        }
    }
}
