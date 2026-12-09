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
            GUI.Label(new Rect(x + 16, y + 10, w - 70, 36), "Yardım ve destek", head);
            var sm = new GUIStyle(small) { wordWrap = true, richText = true };
            string pid = Cloud.CloudSync.PlayerId;
            GUI.Label(new Rect(x + 20, y + 52, w - 140, 48), "<size=12>Oyuncu kimliğin</size>\n<b><size=12>" + (pid ?? "internete bağlanınca görünür") + "</size></b>", sm);
            GUI.enabled = pid != null;
            if (GUI.Button(new Rect(x + w - 112, y + 56, 92, 38), "Kopyala", new GUIStyle(btn) { fontSize = 14 }))
            { GUIUtility.systemCopyBuffer = pid; flow.ShowToast("Kimlik kopyalandı"); SoundFx.Play("click"); }
            GUI.enabled = true;

            var two = new GUIStyle(UiSkin.ButtonGold) { richText = true, fontSize = 16 };
            if (GUI.Button(new Rect(x + 20, y + 108, w - 40, 58), "Sorun bildir\n<size=11>" + (Support.HasEmail ? "Oyun bilgilerin e-postaya hazır eklenir" : "Oyun bilgilerin panoya kopyalanır") + "</size>", two))
            { SoundFx.Play("click"); Support.ReportProblem(flow.ShowToast); }
            if (GUI.Button(new Rect(x + 20, y + 176, w - 40, 58), "Satın alımları geri yükle\n<size=11>Reklamsız ve Başlangıç paketi gibi kalıcı alımlar</size>", new GUIStyle(btn) { richText = true, fontSize = 16 }))
            { SoundFx.Play("click"); Support.RestorePurchases(flow.ShowToast); }

            GUI.Label(new Rect(x + 20, y + 246, w - 40, 150),
                "<size=13><color=#ffd23f><b>Elmasın gelmediyse:</b></color> ödeme bazen birkaç dakika sürer. Önce \"Satın alımları geri yükle\"ye dokun. " +
                "Hâlâ gelmediyse \"Sorun bildir\"e dokun ve Google Play e-postandaki sipariş numarasını (GPA. ile başlar) ekle.\n\n" +
                "<color=#ffd23f><b>Telefon değiştirdiysen:</b></color> Ayarlar > Hesap ekranından giriş yap; ilerlemen ve elmasların geri gelir.</size>", sm);
            if (GUI.Button(new Rect(x + 20, y + h - 64, w - 40, 46), "< Ayarlar", btn)) { popup = Popup.Settings; SoundFx.Play("click"); }
        }

        /// <summary>Otomatik ekran görüntüsü için: 1 Ayarlar, 2 Destek, 0 kapalı.</summary>
        internal void ShotPopup(int which)
        {
            if (which == 3) { away = Away.Build(D, BaseLogic.Now - 4L * 24 * 3600 * 1000, BaseLogic.Now); awayShown = true; popup = away != null ? Popup.Away : Popup.None; return; }
            popup = which == 1 ? Popup.Settings : which == 2 ? Popup.Support : Popup.None;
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
