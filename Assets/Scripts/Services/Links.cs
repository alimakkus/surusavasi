namespace SuruSavasi.Services
{
    /// <summary>Oyunun web sayfaları (depodaki docs/ klasörü, GitHub Pages ile yayınlanır) ve destek e-postası.
    /// Mağaza kaydında da aynı adresler kullanılır: gizlilik politikası ve hesap silme talebi.</summary>
    public static class Links
    {
        public const string Site = "https://alimakkus.github.io/surusavasi-site/";
        public const string Privacy = Site + "gizlilik.html";
        public const string DeleteAccount = Site + "hesap-silme.html";
        /// <summary>Uygulama içi duyurular (docs/news.json). Değiştirmek için site deposundaki news.json'u düzenle.</summary>
        public const string News = Site + "news.json";
        /// <summary>Destek ve silme talepleri. Boşsa e-posta düğmeleri gizlenir (yalnızca web sayfası gösterilir).</summary>
        public const string SupportEmail = "";
    }
}
