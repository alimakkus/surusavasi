using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SuruSavasi.Core;
using SuruSavasi.Services;
using UnityEngine;
using UnityEngine.Networking;

namespace SuruSavasi.Game
{
    /// <summary>Uygulama içi duyurular. Sitedeki news.json (docs/news.json, Links.News) okunur; güncelleme gerekmeden değişir.
    /// Açılışta ve 3 saatte bir indirilir, son başarılı kopya cihazda saklanır (internet yoksa o gösterilir).
    /// Okunan duyurular hatırlanır; okunmamış varsa ana ekrandaki "Duyurular" düğmesinde kırmızı nokta çıkar.</summary>
    public static class News
    {
        [Serializable] public class Text { public string title = "", body = ""; }
        [Serializable] public class Item
        {
            public string id = "", date = "", until = "", action = "";
            public Text tr = new Text(), en = new Text();
            public Text Local => Dil.En ? (string.IsNullOrEmpty(en?.title) ? tr : en) : (string.IsNullOrEmpty(tr?.title) ? en : tr);
        }
        [Serializable] class Feed { public List<Item> items = new List<Item>(); }

        const string KeyCache = "suru_news_cache", KeySeen = "suru_news_seen";
        static List<Item> items;
        static HashSet<string> seen;
        static float nextFetch;
        static bool busy;

        /// <summary>Şu an gösterilecek duyurular (en yenisi önce). Tarih aralığı dışındakiler gizlenir.</summary>
        public static List<Item> Visible
        {
            get
            {
                if (items == null) Parse(PlayerPrefs.GetString(KeyCache, ""));
                string today = GameClock.UtcNow.ToString("yyyy-MM-dd"); // l10n:skip
                var r = new List<Item>();
                foreach (var it in items)
                {
                    if (string.IsNullOrEmpty(it.id) || it.Local == null || string.IsNullOrEmpty(it.Local.title)) continue;
                    if (!string.IsNullOrEmpty(it.date) && string.CompareOrdinal(it.date, today) > 0) continue;
                    if (!string.IsNullOrEmpty(it.until) && string.CompareOrdinal(it.until, today) < 0) continue;
                    r.Add(it);
                }
                r.Sort((a, b) => string.CompareOrdinal(b.date, a.date));
                return r;
            }
        }

        static HashSet<string> Seen => seen ??= new HashSet<string>(PlayerPrefs.GetString(KeySeen, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
        public static int Unread { get { int n = 0; foreach (var it in Visible) if (!Seen.Contains(it.id)) n++; return n; } }
        public static bool IsNew(Item it) => !Seen.Contains(it.id);

        public static void MarkAllRead()
        {
            bool ch = false;
            foreach (var it in Visible) ch |= Seen.Add(it.id);
            if (ch) { PlayerPrefs.SetString(KeySeen, string.Join("|", Seen)); PlayerPrefs.Save(); }
        }

        static void Parse(string json)
        {
            items = new List<Item>();
            if (string.IsNullOrEmpty(json)) return;
            try { var f = JsonUtility.FromJson<Feed>(json); if (f?.items != null) items = f.items; }
            catch (Exception e) { Debug.LogWarning("[Duyuru] okunamadı: " + e.Message); }
        }

        /// <summary>Ana ekran her karede çağırır; 3 saatte bir indirir.</summary>
        public static void Tick()
        {
            if (busy || Time.unscaledTime < nextFetch) return;
            nextFetch = Time.unscaledTime + 3 * 3600;
            Fetch();
        }

        static async void Fetch()
        {
            busy = true;
            try
            {
                using (var req = UnityWebRequest.Get(Links.News + "?t=" + GameClock.UnixSec / 600))
                {
                    req.timeout = 10;
                    var op = req.SendWebRequest();
                    while (!op.isDone) await Task.Yield();
                    if (req.result != UnityWebRequest.Result.Success) { nextFetch = Time.unscaledTime + 600; return; }
                    string json = req.downloadHandler.text;
                    Parse(json);
                    PlayerPrefs.SetString(KeyCache, json); PlayerPrefs.Save();
                }
            }
            catch (Exception e) { Debug.LogWarning("[Duyuru] " + e.Message); }
            finally { busy = false; }
        }

        /// <summary>Otomatik ekran görüntüsü ve test için.</summary>
        public static void SetForTest(string json) { Parse(json); nextFetch = float.MaxValue; }

        /// <summary>Duyurudaki "Git" düğmesinin hedefi.</summary>
        public static bool Go(GameFlow flow, string action)
        {
            switch (action)
            {
                case "modes": flow.Show(GameScreen.Modes); return true;
                case "shop": flow.Show(GameScreen.Shop); return true;
                case "season": flow.Show(GameScreen.Season); return true;
                case "levels": flow.Show(GameScreen.Levels); return true;
                case "heroes": flow.Show(GameScreen.Heroes); return true;
                case "daily": flow.Show(GameScreen.Daily); return true;
                case "alliance": AllianceScreen.Open(flow, 0); return true;
                case "map": WorldMapScreen.Open(flow); return true;
                default:
                    if (action != null && action.StartsWith("http")) { Application.OpenURL(action); return true; }
                    return false;
            }
        }
    }
}
