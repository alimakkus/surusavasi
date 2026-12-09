using SuruSavasi.Core;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Dil seçimi: telefonun dili Türkçe ise Türkçe, değilse İngilizce açılır; Ayarlar'dan değiştirilebilir.
    /// Çeviri tablosu Resources/Lang/en.txt. Test için komut satırı: -lang en</summary>
    public static class LangBoot
    {
        const string Key = "suru_lang";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        public static void Init()
        {
            var ta = Resources.Load<TextAsset>("Lang/en");
            Dil.Load(ta != null ? ta.text : null);
            string v = PlayerPrefs.GetString(Key, "");
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-lang");
            if (i >= 0 && i + 1 < args.Length) v = args[i + 1];
            bool en = v == "en" || (v != "tr" && Application.systemLanguage != SystemLanguage.Turkish);
            Dil.Set(en ? Dil.Lang.En : Dil.Lang.Tr);
            Access.Apply();
        }

        public static void Choose(Dil.Lang l)
        {
            PlayerPrefs.SetString(Key, l == Dil.Lang.En ? "en" : "tr"); PlayerPrefs.Save();
            Dil.Set(l);
        }

        public static string Name => Dil.En ? Dil.T("English") : Dil.T("Türkçe");
    }

    /// <summary>Erişilebilirlik ve pil: pil tasarrufu (30 FPS, daha az parçacık), büyük yazı (%15), renk körü modu
    /// (kapılarda kırmızı-yeşil yerine mavi-turuncu). Seçimler cihazda saklanır.</summary>
    public static class Access
    {
        const string KBat = "suru_battery", KBig = "suru_bigtext", KCb = "suru_colorblind";
        public const float BigScale = 1.15f;
        /// <summary>Ayar değişince artar: önbellekli stiller yeniden kurulur.</summary>
        public static int Version { get; private set; }

        public static bool Battery { get => PlayerPrefs.GetInt(KBat, 0) == 1; set { PlayerPrefs.SetInt(KBat, value ? 1 : 0); PlayerPrefs.Save(); Apply(); } }
        public static bool BigText { get => PlayerPrefs.GetInt(KBig, 0) == 1; set { PlayerPrefs.SetInt(KBig, value ? 1 : 0); PlayerPrefs.Save(); Apply(); } }
        public static bool ColorBlind { get => PlayerPrefs.GetInt(KCb, 0) == 1; set { PlayerPrefs.SetInt(KCb, value ? 1 : 0); PlayerPrefs.Save(); Apply(); } }

        static bool big, bat, cb;
        public static void Apply()
        {
            bat = Battery; big = BigText; cb = ColorBlind;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = bat ? 30 : 60;
            Dil.SizeScale = big ? BigScale : 1f;
            Version++;
        }

        /// <summary>Yazı boyutu (büyük yazı açıksa %15 büyük).</summary>
        public static int Fs(int size) => big && size > 0 ? Mathf.RoundToInt(size * BigScale) : size;
        public static bool LowFx => bat;
        /// <summary>Parçacık sayısı: pil tasarrufunda yarısı.</summary>
        public static int Fx(int n) => bat ? (n + 1) / 2 : n;
        public static bool Cb => cb;
    }
}
