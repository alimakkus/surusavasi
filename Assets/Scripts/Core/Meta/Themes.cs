namespace SuruSavasi.Core.Meta
{
    public class ThemeDef
    {
        public string id, name, desc;
        public int price;      // elmas; 0 = bedava
        public int[] trees;     // Art.Tree(i) hücreleri; ağaçlar bunlardan karışık seçilir
        public string ground => "base_ground_" + id;
    }

    /// <summary>Üs çevresi temaları. Satın alınan temalar SaveData.ownedThemes'te tutulur.</summary>
    public static class Themes
    {
        public static readonly ThemeDef[] All =
        {
            new ThemeDef { id = "green", name = Dil.T("Yeşil Vadi"), desc = Dil.T("Çiçekli çayırlar ve meşe ağaçları"), price = 0, trees = new[] { 0, 0, 2, 1 } },
            new ThemeDef { id = "winter", name = Dil.T("Kış Kalesi"), desc = Dil.T("Karla kaplı topraklar ve çam ağaçları"), price = 300, trees = new[] { 10, 10, 9 } },
            new ThemeDef { id = "desert", name = Dil.T("Çöl Vahası"), desc = Dil.T("Kum tepeleri ve kaktüsler"), price = 300, trees = new[] { 6, 5, 6 } },
            new ThemeDef { id = "autumn", name = Dil.T("Sonbahar"), desc = Dil.T("Kızıl yapraklar ve altın ışık"), price = 500, trees = new[] { 20, 21, 20, 3 } },
            new ThemeDef { id = "lava", name = Dil.T("Volkan"), desc = Dil.T("Kor çatlakları ve kül rengi toprak"), price = 800, trees = new[] { 13, 13, 12 } },
        };

        public static ThemeDef Get(string id) { foreach (var t in All) if (t.id == id) return t; return All[0]; }
        public static ThemeDef Current(SaveData d) => Get(d.theme);
        public static bool Owned(SaveData d, string id) => id == "green" || (d.ownedThemes != null && d.ownedThemes.Contains(id));
    }
}
