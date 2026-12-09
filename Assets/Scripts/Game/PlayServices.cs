using System;
using System.Threading.Tasks;
using SuruSavasi.Core;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Google Play'in uygulama içi puan penceresi. Oyundan çıkmadan yıldız ve yorum alınır; pencerenin gerçekten
    /// açılıp açılmayacağına Google karar verir (kota). Oyun yalnızca mutlu anlarda ve en çok iki kez ister:
    /// 10. bölüm patronunun ilk zaferi, olmadıysa 30. bölüm patronu. Önce "beğendin mi?" diye sorulmaz (Google kuralı).</summary>
    public static class PlayReview
    {
        const string Key = "suru_review_asks";
        public static int Asks => PlayerPrefs.GetInt(Key, 0);

        /// <summary>Bölüm ilk kez kazanıldığında çağrılır.</summary>
        public static void OnFirstClear(int level)
        {
            if (!(level == 10 && Asks == 0) && !(level == 30 && Asks <= 1)) return;
            PlayerPrefs.SetInt(Key, Asks + 1); PlayerPrefs.Save();
            GameServices.Analytics?.LogEvent("review_ask", new System.Collections.Generic.Dictionary<string, object> { { "level", level } });
            Request();
        }

        public static void Request()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var activity = PlayJava.Activity();
                var manager = new AndroidJavaClass("com.google.android.play.core.review.ReviewManagerFactory").CallStatic<AndroidJavaObject>("create", activity);
                var req = manager.Call<AndroidJavaObject>("requestReviewFlow");
                req.Call<AndroidJavaObject>("addOnCompleteListener", new PlayJava.OnComplete(t =>
                {
                    if (!t.Call<bool>("isSuccessful")) { Debug.Log("[Puan] pencere hazır değil"); return; }
                    var info = t.Call<AndroidJavaObject>("getResult");
                    manager.Call<AndroidJavaObject>("launchReviewFlow", activity, info);
                }));
            }
            catch (Exception e) { Debug.LogWarning("[Puan] " + e.Message); }
#else
            Debug.Log("[Puan] Google Play puan penceresi (yalnızca Android'de açılır)");
#endif
        }
    }

    /// <summary>Google Play Games ile giriş (v2 SDK, doğrudan Java çağrıları). Yayın derlemesinde Play Games kimlikleri
    /// (Tools/release/release.json: playGamesAppId, playGamesWebClientId) doluysa etkin olur; boşsa hiç görünmez.
    /// Unity girişi (UGS) için sunucu yetki kodu üretir: CloudSync.PlayGamesCode.</summary>
    public static class PlayGames
    {
        static bool? available;
        static bool inited;
        static string webClientId;

        public static bool Available
        {
            get
            {
                if (available.HasValue) return available.Value;
#if UNITY_ANDROID && !UNITY_EDITOR
                try { webClientId = PlayJava.StringRes("suru_pgs_web_client_id"); available = !string.IsNullOrEmpty(webClientId); }
                catch (Exception) { available = false; }
#else
                available = false;
#endif
                return available.Value;
            }
        }

        /// <summary>Açılışta: Play Games yapılandırıldıysa buluta bağlar.</summary>
        public static void Install()
        {
            if (!Available) return;
            Cloud.CloudSync.PlayGamesCode = GetCode;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        internal static AndroidJavaObject SignInClient()
        {
            var activity = PlayJava.Activity();
            if (!inited) { new AndroidJavaClass("com.google.android.gms.games.PlayGamesSdk").CallStatic("initialize", activity); inited = true; }
            return new AndroidJavaClass("com.google.android.gms.games.PlayGames").CallStatic<AndroidJavaObject>("getGamesSignInClient", activity);
        }
#endif

        /// <summary>Play Games oturumu açık mı? interactive: değilse giriş penceresi açar.</summary>
        public static async Task<bool> Authenticated(bool interactive)
        {
            if (!Available) return false;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var auth = await PlayJava.Await(SignInClient().Call<AndroidJavaObject>(interactive ? "signIn" : "isAuthenticated"));
                return auth != null && auth.Call<bool>("isAuthenticated");
            }
            catch (Exception e) { Debug.LogWarning("[PlayGames] " + e.Message); return false; }
#else
            await Task.CompletedTask; return false;
#endif
        }

        /// <summary>silent: yalnızca zaten açık Play Games oturumunu kullanır (açılışta). Değilse giriş penceresi açar.</summary>
        public static async Task<string> GetCode(bool silent)
        {
            if (!Available) return null;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var client = SignInClient();
                var auth = await PlayJava.Await(client.Call<AndroidJavaObject>(silent ? "isAuthenticated" : "signIn"));
                bool ok = auth != null && auth.Call<bool>("isAuthenticated");
                if (!ok) return null;
                var code = await PlayJava.Await(client.Call<AndroidJavaObject>("requestServerSideAccess", webClientId, false));
                return code?.Call<string>("toString");
            }
            catch (Exception e) { Debug.LogWarning("[PlayGames] " + e.Message); return null; }
#else
            await Task.CompletedTask;
            return null;
#endif
        }
    }

    /// <summary>Oyundaki başarım kademelerini Google Play Games'e iletir (13 başarım × 3 kademe). Kademeye ulaşılınca
    /// (ödül alınmasa da) Play Games'te açılır. Kimlikler derlemede games-ids.xml'den gelir (suru_ach_kills0 gibi);
    /// kimlik yoksa o kademe atlanır. Gönderilenler cihazda hatırlanır; oturum yoksa sonra tekrar denenir.</summary>
    public static class PlayAchievements
    {
        const string Key = "suru_pgs_ach_sent";
        static float next;
        static bool busy, authed;
        static System.Collections.Generic.HashSet<string> sent;

        /// <summary>CloudSaveManager her karede çağırır; yarım dakikada bir bakar.</summary>
        public static async void Tick(SaveData d)
        {
            if (d == null || busy || Time.unscaledTime < next || !PlayGames.Available) return;
            next = Time.unscaledTime + 30f; busy = true;
            try
            {
                if (!authed) { authed = await PlayGames.Authenticated(false); if (!authed) { next = Time.unscaledTime + 180f; return; } }
                if (sent == null) sent = new System.Collections.Generic.HashSet<string>(PlayerPrefs.GetString(Key, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                bool changed = false;
                foreach (var a in Core.Meta.Achievements.All)
                {
                    int t = Core.Meta.Achievements.Reached(d, a);
                    for (int i = 0; i < t; i++)
                    {
                        string k = a.id + i;
                        if (sent.Contains(k)) continue;
                        if (Unlock(k)) { sent.Add(k); changed = true; }
                    }
                }
                if (changed) { PlayerPrefs.SetString(Key, string.Join(",", sent)); PlayerPrefs.Save(); }
                PlayLeaderboards.SubmitAll(d);
            }
            catch (Exception e) { Debug.LogWarning("[PlayGames] başarım: " + e.Message); }
            finally { busy = false; }
        }

        /// <summary>Başarımı açar; kimliği yoksa false.</summary>
        static bool Unlock(string key)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            string id = PlayJava.StringRes("suru_ach_" + key);
            if (string.IsNullOrEmpty(id)) return false;
            var client = new AndroidJavaClass("com.google.android.gms.games.PlayGames").CallStatic<AndroidJavaObject>("getAchievementsClient", PlayJava.Activity());
            client.Call("unlock", id);
            Debug.Log("[PlayGames] başarım açıldı: " + key);
            return true;
#else
            return false;
#endif
        }

        /// <summary>Play Games başarım ekranını açar (oturum yoksa önce giriş ister).</summary>
        public static async void Show(Action<string> toast)
        {
            if (!PlayGames.Available) return;
            if (!authed) authed = await PlayGames.Authenticated(true);
            if (!authed) { toast?.Invoke(Dil.T("Google Play Games girişi yapılmadı")); return; }
            next = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var activity = PlayJava.Activity();
                var client = new AndroidJavaClass("com.google.android.gms.games.PlayGames").CallStatic<AndroidJavaObject>("getAchievementsClient", activity);
                var intent = await PlayJava.Await(client.Call<AndroidJavaObject>("getAchievementsIntent"));
                if (intent != null) activity.Call("startActivityForResult", intent, 9003);
            }
            catch (Exception e) { Debug.LogWarning("[PlayGames] " + e.Message); }
#endif
        }
    }

    /// <summary>Google Play Games skor tabloları: Kule Tırmanışı (en yüksek kat), Hayatta Kalma (en iyi dalga), toplam yıldız.
    /// Rekor arttıkça gönderilir (PlayAchievements.Tick ile birlikte). Kimlikler derlemede games-ids.xml'den (suru_lb_tower gibi).</summary>
    public static class PlayLeaderboards
    {
        public static readonly string[] Keys = { "tower", "surv", "stars", "weekly" };

        static long Value(SaveData d, string k) =>
            k == "tower" ? d.towerBest : k == "surv" ? d.survBest : k == "weekly" ? d.weeklyBest : Core.Meta.Progress.TotalStars(d);

        public static void SubmitAll(SaveData d)
        {
            foreach (var k in Keys)
            {
                long v = Value(d, k);
                // haftalık skor her hafta sıfırdan gönderilir (Play Games haftalık görünümü pazartesi sıfırlanır)
                string pk = "suru_pgs_lb_" + k + (k == "weekly" ? "_" + d.weeklyWeek : "");
                if (v <= 0 || v <= long.Parse(PlayerPrefs.GetString(pk, "0"))) continue;
                if (Submit(k, v)) { PlayerPrefs.SetString(pk, v.ToString()); PlayerPrefs.Save(); }
            }
        }

        static bool Submit(string key, long score)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            string id = PlayJava.StringRes("suru_lb_" + key);
            if (string.IsNullOrEmpty(id)) return false;
            new AndroidJavaClass("com.google.android.gms.games.PlayGames").CallStatic<AndroidJavaObject>("getLeaderboardsClient", PlayJava.Activity()).Call("submitScore", id, score);
            Debug.Log($"[PlayGames] skor gönderildi: {key} {score}");
            return true;
#else
            return false;
#endif
        }

        /// <summary>Skor tablosunu açar; key null ise hepsinin listesi.</summary>
        public static async void Show(string key, Action<string> toast, bool weekly = false)
        {
            if (!PlayGames.Available) return;
            if (!await PlayGames.Authenticated(true)) { toast?.Invoke(Dil.T("Google Play Games girişi yapılmadı")); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var activity = PlayJava.Activity();
                var client = new AndroidJavaClass("com.google.android.gms.games.PlayGames").CallStatic<AndroidJavaObject>("getLeaderboardsClient", activity);
                string id = key != null ? PlayJava.StringRes("suru_lb_" + key) : null;
                var task = string.IsNullOrEmpty(id) ? client.Call<AndroidJavaObject>("getAllLeaderboardsIntent") : (weekly ? client.Call<AndroidJavaObject>("getLeaderboardIntent", id, 1) : client.Call<AndroidJavaObject>("getLeaderboardIntent", id));   // 1 = haftalık
                var intent = await PlayJava.Await(task);
                if (intent != null) activity.Call("startActivityForResult", intent, 9004);
            }
            catch (Exception e) { Debug.LogWarning("[PlayGames] " + e.Message); }
#endif
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>Java köprüsü: etkinlik, metin kaynağı ve Google Task sonucunu beklemek.</summary>
    static class PlayJava
    {
        public static AndroidJavaObject Activity() =>
            new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");

        public static string StringRes(string name)
        {
            var a = Activity();
            var res = a.Call<AndroidJavaObject>("getResources");
            int id = res.Call<int>("getIdentifier", name, "string", a.Call<string>("getPackageName"));
            return id != 0 ? res.Call<string>("getString", id) : null;
        }

        public class OnComplete : AndroidJavaProxy
        {
            readonly Action<AndroidJavaObject> cb;
            public OnComplete(Action<AndroidJavaObject> cb) : base("com.google.android.gms.tasks.OnCompleteListener") { this.cb = cb; }
            [UnityEngine.Scripting.Preserve]
            public void onComplete(AndroidJavaObject task) { try { cb(task); } catch (Exception e) { Debug.LogWarning("[Play] " + e.Message); } }
        }

        /// <summary>Task tamamlanınca sonucunu (başarısızsa null) döndürür; devamı Unity ana iş parçacığında çalışır.</summary>
        public static Task<AndroidJavaObject> Await(AndroidJavaObject task)
        {
            var tcs = new TaskCompletionSource<AndroidJavaObject>();
            task.Call<AndroidJavaObject>("addOnCompleteListener", new OnComplete(t =>
                tcs.TrySetResult(t.Call<bool>("isSuccessful") ? t.Call<AndroidJavaObject>("getResult") : null)));
            return tcs.Task;
        }
    }
#endif
}
