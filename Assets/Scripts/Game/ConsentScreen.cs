using SuruSavasi.Core;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>İlk açılışta çıkan gizlilik onay penceresi. Cevap verilmeden kapanmaz.</summary>
    public static class ConsentScreen
    {
        /// <summary>Gizlilik politikası sayfası (mağaza kayıtlarında da bu adres kullanılır).</summary>
        public const string PrivacyUrl = Links.Privacy;

        public static bool Needed => GameServices.Consent != null && !GameServices.Consent.HasAnswered;

        public static void Draw(float VW)
        {
            GUI.DrawTexture(new Rect(0, 0, VW, 800), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .7f), 0, 0);
            float w = Mathf.Min(400, VW - 24), x = VW / 2 - w / 2, h = 470, y = 400 - h / 2;
            GUI.Box(new Rect(x, y, w, h), "", UiSkin.Card);
            GUI.Label(new Rect(x + 18, y + 14, w - 36, 36), Dil.T("<b>Gizliliğin bizim için önemli</b>"), new GUIStyle(UiSkin.Label) { fontSize = Access.Fs(20) });
            GUI.Label(new Rect(x + 18, y + 56, w - 36, 250),
                Dil.T("Sürü Savaşı ücretsizdir ve reklamlarla desteklenir. Reklam ortaklarımız, sana daha ilgili reklamlar göstermek için ") +
                Dil.T("cihaz kimliği gibi verileri kullanabilir.\n\n") +
                Dil.T("<b>Kabul et</b>: Sana göre seçilmiş reklamlar.\n") +
                Dil.T("<b>Reddet</b>: Kişiselleştirilmemiş reklamlar. Oyunun hiçbir özelliği kısıtlanmaz.\n\n") +
                Dil.T("Seçimini istediğin zaman Ayarlar'dan değiştirebilirsin."),
                new GUIStyle(UiSkin.Small) { fontSize = Access.Fs(14), wordWrap = true });
            if (GUI.Button(new Rect(x + 18, y + h - 178, w - 36, 30), Dil.T("<color=#9fe8ff><b>Gizlilik politikasını oku ›</b></color>"), new GUIStyle(UiSkin.Small) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(14) })) Application.OpenURL(PrivacyUrl);
            if (GUI.Button(new Rect(x + 18, y + h - 140, w - 36, 56), Dil.T("Kabul et"), UiSkin.ButtonGold)) { LocalConsent.SetAnswer(true); SoundFx.Play("click"); }
            if (GUI.Button(new Rect(x + 18, y + h - 74, w - 36, 52), Dil.T("Reddet"), UiSkin.Button)) { LocalConsent.SetAnswer(false); SoundFx.Play("click"); }
        }
    }
}
