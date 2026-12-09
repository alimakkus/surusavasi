using System;
using SuruSavasi.Cloud;
using SuruSavasi.Core;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Arkadaşını davet et (istemci). Bütün kontrol ve elmaslar sunucuda (SuruEconomy.Referral):
    /// oyuncu kodunu paylaşır; arkadaşı kodu 10. bölümden önce girer; 10. bölümü geçince ikisine de elmas yazılır.
    /// Elmaslar bir sonraki elmas eşitlemesinde cüzdana gelir.</summary>
    public static class Invite
    {
        public const int InviteeGems = 40, InviterGems = 50, MaxInvites = 20, DoneUnlocked = 11;

        [Serializable] class Res { public bool ok; public string err = ""; public string code = ""; public int count, gems, bal; public bool has, done; }

        public static bool Busy { get; private set; }
        public static string Status = "";
        public static bool Available => CloudEconomy.Supported;
        static float next = 20f;
        static SaveData D => GameServices.Save?.Data;

        /// <summary>CloudSaveManager.Update içinden: 10. bölüm geçildiyse ödülü ister; ara sıra davet sayısını yoklar.</summary>
        public static void Tick()
        {
            var d = D;
            if (Busy || d == null || !Available || CloudSync.Status != CloudSync.State.Ready) return;
            if (CloudSaveManager.Busy || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 600f;
            if (!string.IsNullOrEmpty(d.refUsed) && !d.refDone && d.unlocked >= DoneUnlocked) Call("complete", "", null);
            else if (!string.IsNullOrEmpty(d.refCode) && d.refSeen < MaxInvites) Call("status", "", null);
        }

        public static void Refresh(Action<string> toast) => Call("status", "", toast);

        public static void Redeem(string code, Action<string> toast)
        {
            code = (code ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");
            if (code.Length != 6) { Status = Dil.T("Kod 6 karakter olmalı."); return; }
            if (code == D?.refCode) { Status = Dil.T("Kendi kodunu giremezsin."); return; }
            Call("redeem", code, toast);
        }

        static async void Call(string action, string code, Action<string> toast)
        {
            var d = D; if (Busy || d == null) return;
            if (!Available) { Status = Dil.T("Davet sistemi için internet ve bulut bağlantısı gerekir."); return; }
            Busy = true; if (toast != null) Status = Dil.T("Bağlanıyor…");
            try
            {
                string json = await CloudEconomy.ReferralAsync(action, code);
                if (json == null) { Status = CloudEconomy.LastError; return; }
                var r = JsonUtility.FromJson<Res>(json);
                if (r == null || GameServices.Save.Data != d) { Status = Dil.T("Sunucu yanıtı okunamadı"); return; }
                Status = "";
                if (!string.IsNullOrEmpty(r.code)) d.refCode = r.code;
                d.refDone = r.done;
                if (r.has && string.IsNullOrEmpty(d.refUsed)) d.refUsed = action == "redeem" ? code : "?";
                if (action == "redeem")
                {
                    if (r.ok) { d.refUsed = code; toast?.Invoke(Dil.F("Kod kabul edildi! 10. bölümü geçince +{0} elmas senin.", InviteeGems)); GameServices.Analytics?.LogEvent("referral", new System.Collections.Generic.Dictionary<string, object> { { "step", "redeem" } }); }
                    else Status = Error(r.err);
                }
                if (action == "complete" && r.ok)
                {
                    GameFlow.I?.ShowToast(Dil.F("Davet ödülü: +{0} elmas! Arkadaşına da elmas gitti.", r.gems));
                    GameServices.Analytics?.LogEvent("referral", new System.Collections.Generic.Dictionary<string, object> { { "step", "complete" } });
                    EconomySync.SyncSoon();
                }
                if (r.count > d.refSeen)
                {
                    int n = Mathf.Min(r.count, MaxInvites) - Mathf.Min(d.refSeen, MaxInvites);
                    if (n > 0) { GameFlow.I?.ShowToast(Dil.F("{0} arkadaşın 10. bölümü geçti! +{1} elmas", n, n * InviterGems)); EconomySync.SyncSoon(); }
                    d.refSeen = r.count;
                }
                GameServices.Save.Save();
            }
            catch (Exception e) { Status = Dil.T("Bağlantı hatası"); Debug.LogWarning("[Davet] " + e.Message); }
            finally { Busy = false; }
        }

        static string Error(string e) =>
            e == "bad_code" ? Dil.T("Kod geçersiz.") :
            e == "already" ? Dil.T("Zaten bir davet kodu girdin.") :
            e == "self" ? Dil.T("Kendi kodunu giremezsin.") :
            e == "not_found" ? Dil.T("Bu kod bulunamadı. Harfleri kontrol et.") :
            e == "too_late" ? Dil.T("Davet kodu sadece 10. bölümü geçmeden girilebilir.") :
            Dil.T("Şu an yapılamadı, sonra tekrar dene.");

        public static string ShareText(string code) =>
            Dil.F("Sürü Savaşı'nda bana katıl! Davet kodum: {0}\nKodu Ayarlar > Arkadaşını davet et ekranına gir, 10. bölümü geçince ikimiz de elmas kazanalım.\n{1}", code,
                "https://play.google.com/store/apps/details?id=" + Application.identifier);

        /// <summary>Android'de paylaş penceresi; başka yerde panoya kopyalar.</summary>
        public static void Share(string code, Action<string> toast)
        {
            string text = ShareText(code);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND");
                intent.Call<AndroidJavaObject>("setType", "text/plain");
                intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text);
                using var ic = new AndroidJavaClass("android.content.Intent");
                using var chooser = ic.CallStatic<AndroidJavaObject>("createChooser", intent, Dil.T("Davet et"));
                using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                act.Call("startActivity", chooser);
                GameServices.Analytics?.LogEvent("referral", new System.Collections.Generic.Dictionary<string, object> { { "step", "share" } });
                return;
            }
            catch (Exception e) { Debug.LogWarning("[Davet] " + e.Message); }
#endif
            GUIUtility.systemCopyBuffer = text;
            toast?.Invoke(Dil.T("Davet mesajı kopyalandı"));
        }
    }
}
