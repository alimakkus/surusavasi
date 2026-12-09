using System;
using System.Threading.Tasks;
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

        /// <summary>silent: yalnızca zaten açık Play Games oturumunu kullanır (açılışta). Değilse giriş penceresi açar.</summary>
        public static async Task<string> GetCode(bool silent)
        {
            if (!Available) return null;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var activity = PlayJava.Activity();
                if (!inited) { new AndroidJavaClass("com.google.android.gms.games.PlayGamesSdk").CallStatic("initialize", activity); inited = true; }
                var client = new AndroidJavaClass("com.google.android.gms.games.PlayGames").CallStatic<AndroidJavaObject>("getGamesSignInClient", activity);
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
