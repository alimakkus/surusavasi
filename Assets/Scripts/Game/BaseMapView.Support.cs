using SuruSavasi.Core;
using SuruSavasi.Core.Meta;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Ayarlar > Yardım ve destek penceresi; sandıkların binalarla çakışmayan yere düşmesi.</summary>
    public partial class BaseMapView
    {
        void SupportPopup(float x, float y, float w, float h, GUIStyle head)
        {
            GUI.Label(new Rect(x + 16, y + 10, w - 70, 36), Dil.T("Yardım ve destek"), head);
            var sm = new GUIStyle(small) { wordWrap = true, richText = true };
            string pid = Cloud.CloudSync.PlayerId;
            GUI.Label(new Rect(x + 20, y + 52, w - 140, 48), Dil.T("<size=12>Oyuncu kimliğin</size>\n<b><size=12>") + (pid ?? Dil.T("internete bağlanınca görünür")) + "</size></b>", sm);
            GUI.enabled = pid != null;
            if (GUI.Button(new Rect(x + w - 112, y + 56, 92, 38), Dil.T("Kopyala"), new GUIStyle(btn) { fontSize = Access.Fs(14) }))
            { GUIUtility.systemCopyBuffer = pid; flow.ShowToast(Dil.T("Kimlik kopyalandı")); SoundFx.Play("click"); }
            GUI.enabled = true;

            var two = new GUIStyle(UiSkin.ButtonGold) { richText = true, fontSize = Access.Fs(16) };
            if (GUI.Button(new Rect(x + 20, y + 108, w - 40, 58), Dil.T("Sorun bildir\n<size=11>") + (Support.HasEmail ? Dil.T("Oyun bilgilerin e-postaya hazır eklenir") : Dil.T("Oyun bilgilerin panoya kopyalanır")) + "</size>", two))
            { SoundFx.Play("click"); Support.ReportProblem(flow.ShowToast); }
            if (GUI.Button(new Rect(x + 20, y + 176, w - 40, 58), Dil.T("Satın alımları geri yükle\n<size=11>Reklamsız ve Başlangıç paketi gibi kalıcı alımlar</size>"), new GUIStyle(btn) { richText = true, fontSize = Access.Fs(16) }))
            { SoundFx.Play("click"); Support.RestorePurchases(flow.ShowToast); }

            GUI.Label(new Rect(x + 20, y + 246, w - 40, 150),
                Dil.T("<size=13><color=#ffd23f><b>Elmasın gelmediyse:</b></color> ödeme bazen birkaç dakika sürer. Önce \"Satın alımları geri yükle\"ye dokun. ") +
                Dil.T("Hâlâ gelmediyse \"Sorun bildir\"e dokun ve Google Play e-postandaki sipariş numarasını (GPA. ile başlar) ekle.\n\n") +
                Dil.T("<color=#ffd23f><b>Telefon değiştirdiysen:</b></color> Ayarlar > Hesap ekranından giriş yap; ilerlemen ve elmasların geri gelir.</size>"), sm);
            if (GUI.Button(new Rect(x + 20, y + h - 64, w - 40, 46), Dil.T("< Ayarlar"), btn)) { popup = Popup.Settings; SoundFx.Play("click"); }
        }

        void ToggleLang()
        {
            LangBoot.Choose(Dil.En ? Dil.Lang.Tr : Dil.Lang.En);
            flow.ShowToast(Dil.T("Dil değişti. Bazı adlar oyun yeniden açılınca değişir."));
        }

        void AccessPopup(float x, float y, float w, float h, GUIStyle head)
        {
            GUI.Label(new Rect(x + 16, y + 10, w - 70, 36), Dil.T("Erişilebilirlik ve pil"), head);
            var two = new GUIStyle(btn) { richText = true, fontSize = Access.Fs(16) };
            string On(bool b) => b ? Dil.T("<color=#8be39d>Açık</color>") : Dil.T("<color=#ff8a80>Kapalı</color>");
            float by = y + 60;
            if (GUI.Button(new Rect(x + 20, by, w - 40, 64), Dil.F("Pil tasarrufu: {0}\n<size=11>30 FPS, daha az parçacık efekti. Telefon daha az ısınır.</size>", On(Access.Battery)), two))
            { Access.Battery = !Access.Battery; SoundFx.Play("click"); }
            by += 74;
            if (GUI.Button(new Rect(x + 20, by, w - 40, 64), Dil.F("Büyük yazı: {0}\n<size=11>Yazılar %15 büyür. Bazı ekranlar yeniden açılınca güncellenir.</size>", On(Access.BigText)), two))
            { Access.BigText = !Access.BigText; SoundFx.Play("click"); }
            by += 74;
            if (GUI.Button(new Rect(x + 20, by, w - 40, 64), Dil.F("Renk körü modu: {0}\n<size=11>Kapılarda kırmızı-yeşil yerine mavi-turuncu.</size>", On(Access.ColorBlind)), two))
            { Access.ColorBlind = !Access.ColorBlind; SoundFx.Play("click"); }
            by += 80;
            if (Access.ColorBlind)
            {
                GUI.DrawTexture(new Rect(x + 40, by, (w - 100) / 2, 22), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Hex("#3aa0ff"), 0, 6);
                GUI.DrawTexture(new Rect(x + 60 + (w - 100) / 2, by, (w - 100) / 2, 22), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Hex("#ff9a1a"), 0, 6);
                GUI.Label(new Rect(x + 40, by, (w - 100) / 2, 22), Dil.T("iyi kapı"), new GUIStyle(tiny) { alignment = TextAnchor.MiddleCenter });
                GUI.Label(new Rect(x + 60 + (w - 100) / 2, by, (w - 100) / 2, 22), Dil.T("kötü kapı"), new GUIStyle(tiny) { alignment = TextAnchor.MiddleCenter });
            }
            if (GUI.Button(new Rect(x + 20, y + h - 64, w - 40, 46), Dil.T("< Ayarlar"), btn)) { popup = Popup.Settings; SoundFx.Play("click"); }
        }

        /// <summary>Otomatik ekran görüntüsü için: 1 Ayarlar, 2 Destek, 0 kapalı.</summary>
        internal void ShotPopup(int which)
        {
            if (which == 5)
            {
                News.SetForTest("{\"items\":[{\"id\":\"t1\",\"date\":\"2026-12-12\",\"action\":\"modes\",\"tr\":{\"title\":\"Kar Fırtınası başlıyor!\",\"body\":\"Bu hafta sonu fırtınaya gir, her zaferde sezon puanı ve elmas kazan.\"},\"en\":{\"title\":\"The Snowstorm is coming!\",\"body\":\"Enter the storm this weekend and earn season points and diamonds with every victory.\"}},{\"id\":\"t0\",\"date\":\"2026-12-01\",\"tr\":{\"title\":\"Sürü Savaşı'na hoş geldin\",\"body\":\"Duyurular burada görünür. İyi savaşlar komutan!\"},\"en\":{\"title\":\"Welcome to Sürü Savaşı\",\"body\":\"Announcements show up here. Good luck, commander!\"}}]}"); // l10n:skip
                popup = Popup.News; return;
            }
            if (which == 6) { D.refCode = "K7MPX4"; D.refSeen = 2; popup = Popup.Invite; return; } // l10n:skip
            if (which == 3) { away = Away.Build(D, BaseLogic.Now - 4L * 24 * 3600 * 1000, BaseLogic.Now); awayShown = true; popup = away != null ? Popup.Away : Popup.None; return; }
            popup = which == 1 ? Popup.Settings : which == 2 ? Popup.Support : which == 4 ? Popup.Access : Popup.None;
        }

        /// <summary>Sandık için boş yer: bina, bina adı ve diğer sandıklarla çakışmayan rastgele nokta.</summary>
        Vector2 ChestSpot()
        {
            Vector2 best = RandomInside(); float bestD = -1;
            for (int i = 0; i < 24; i++)
            {
                var q = RandomInside(); float dmin = float.MaxValue;
                foreach (var kv in Pos)
                {
                    var p = kv.Value; float dx = Mathf.Abs(q.x - p.x), dy = q.y - p.y;
                    // bina görseli yukarı (-y), adı aşağıda (+y) durur
                    float d = dx < 90 && dy > -140 && dy < 70 ? 0 : Mathf.Max(dx - 90, dy < -140 ? -140 - dy : dy - 70);
                    dmin = Mathf.Min(dmin, d);
                }
                foreach (var e in events) if (e.chest) dmin = Mathf.Min(dmin, Vector2.Distance(q, new Vector2(e.x, e.y)) - 60);
                if (dmin > bestD) { bestD = dmin; best = q; }
                if (dmin >= 10) break;
            }
            return best;
        }
    }
}
