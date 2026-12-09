using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
#if SURU_UGS
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
#endif

namespace SuruSavasi.Cloud
{
    /// <summary>Buluttaki kayıt: JSON + ne zaman kaydedildiği + ilerleme özeti.</summary>
    public class CloudSnapshot
    {
        public string json; public long savedAt; public int progress; public string device;
    }

    [Serializable] class Meta { public long savedAt; public int progress; public string device; }

    /// <summary>Unity Gaming Services ile bulut kayıt (Authentication + Cloud Save). Oyuncu önce sessizce anonim giriş yapar;
    /// kaydı başka cihaza taşımak için hesabına kullanıcı adı + şifre bağlar, yeni cihazda aynı bilgilerle girer.
    /// Paketler kurulu değilse (SURU_UGS tanımsız) her şey sessizce kapalı kalır, oyun yerel kayıtla çalışır.</summary>
    public static class CloudSync
    {
        public enum State { Off, Connecting, Ready, Error }
        public static State Status { get; private set; } = State.Off;
        public static string Message { get; private set; } = "";
        public static bool Supported =>
#if SURU_UGS
            true;
#else
            false;
#endif
        const string KeySave = "save", KeyMeta = "meta";

        /// <summary>Google Play Games'ten sunucu yetki kodu alır (oyun katmanı bağlar). silent=true: pencere açmadan dener.
        /// Play Games kurulu/yapılandırılmamışsa null.</summary>
        public static Func<bool, Task<string>> PlayGamesCode;

#if SURU_UGS
        public static bool SignedIn => UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn;
        public static bool IsAnonymous => !SignedIn || AuthenticationService.Instance.PlayerInfo?.Username == null;
        public static string Username => SignedIn ? AuthenticationService.Instance.PlayerInfo?.Username : null;
        public static string PlayerId => SignedIn ? AuthenticationService.Instance.PlayerId : null;
        public static bool PlayGamesLinked => SignedIn && !string.IsNullOrEmpty(AuthenticationService.Instance.PlayerInfo?.GetGooglePlayGamesId());
        /// <summary>Hesap korunuyor mu: kullanıcı adı ya da Google Play Games bağlı.</summary>
        public static bool Protected => Username != null || PlayGamesLinked;

        /// <summary>Servisleri başlatır ve (oturum yoksa) anonim giriş yapar. Proje UGS'ye bağlı değilse Error durumuna geçer.</summary>
        public static async Task<bool> InitAsync()
        {
            if (Status == State.Ready && SignedIn) return true;
            Status = State.Connecting; Message = "Bağlanıyor…";
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    // Kayıtlı oturum varsa (anonim ya da sonradan kullanıcı adı bağlanmış) onunla girer.
                    // Yoksa (yeni kurulum, yeni telefon): Play Games hesabı açıksa onunla girer; o hesaba bağlı kayıt varsa geri gelir.
                    bool done = false;
                    if (!AuthenticationService.Instance.SessionTokenExists && PlayGamesCode != null)
                    {
                        try
                        {
                            string code = await PlayGamesCode(true);
                            if (!string.IsNullOrEmpty(code)) { await AuthenticationService.Instance.SignInWithGooglePlayGamesAsync(code); done = true; Debug.Log("[Bulut] Play Games ile giriş"); }
                        }
                        catch (Exception e) { Debug.LogWarning("[Bulut] Play Games girişi olmadı: " + e.Message); }
                    }
                    if (!done) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }
                try { await AuthenticationService.Instance.GetPlayerInfoAsync(); } catch (Exception) { }
                Status = State.Ready; Message = "Bağlı";
                Debug.Log($"[Bulut] Giriş tamam: {AuthenticationService.Instance.PlayerId} (kullanıcı adı: {Username ?? "yok"})");
                return true;
            }
            catch (Exception e) { Fail(e); return false; }
        }

        public static async Task<CloudSnapshot> DownloadAsync()
        {
            if (!await InitAsync()) return null;
            try
            {
                var items = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { KeySave, KeyMeta });
                if (!items.TryGetValue(KeySave, out var s)) { Debug.Log("[Bulut] Bulutta kayıt yok"); return null; }
                var snap = new CloudSnapshot { json = s.Value.GetAs<string>() };
                if (items.TryGetValue(KeyMeta, out var m))
                {
                    var meta = JsonUtility.FromJson<Meta>(m.Value.GetAs<string>());
                    if (meta != null) { snap.savedAt = meta.savedAt; snap.progress = meta.progress; snap.device = meta.device; }
                }
                Debug.Log($"[Bulut] İndirildi: ilerleme {snap.progress}, {snap.json.Length} karakter");
                return snap;
            }
            catch (Exception e) { Fail(e); return null; }
        }

        public static async Task<bool> UploadAsync(string json, long savedAt, int progress)
        {
            if (!await InitAsync()) return false;
            try
            {
                var meta = JsonUtility.ToJson(new Meta { savedAt = savedAt, progress = progress, device = SystemInfo.deviceModel });
                await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { KeySave, json }, { KeyMeta, meta } });
                Message = "Yedeklendi " + DateTime.Now.ToString("HH:mm");
                Debug.Log($"[Bulut] Yüklendi: ilerleme {progress}");
                return true;
            }
            catch (Exception e) { Fail(e); return false; }
        }

        /// <summary>Mevcut (anonim) hesaba kullanıcı adı + şifre bağlar: oyuncu kimliği ve bulut kaydı aynı kalır. Hata varsa açıklamasını döndürür.</summary>
        public static async Task<string> LinkPasswordAsync(string user, string pass)
        {
            if (!await InitAsync()) return Message;
            try
            {
                await AuthenticationService.Instance.AddUsernamePasswordAsync(user, pass);
                try { await AuthenticationService.Instance.GetPlayerInfoAsync(); } catch (Exception) { }
                Debug.Log("[Bulut] Kullanıcı adı bağlandı: " + user);
                return null;
            }
            catch (AuthenticationException e) { return Explain(e); }
            catch (RequestFailedException e) { return Explain(e); }
        }

        /// <summary>Başka cihazdaki hesaba geçer: bu cihazın anonim oturumu kapanır, kullanıcı adı + şifre ile girilir.</summary>
        public static async Task<string> SignInPasswordAsync(string user, string pass)
        {
            if (!await InitAsync()) return Message;
            try
            {
                if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(true);
                await AuthenticationService.Instance.SignInWithUsernamePasswordAsync(user, pass);
                try { await AuthenticationService.Instance.GetPlayerInfoAsync(); } catch (Exception) { }
                Status = State.Ready; Message = "Bağlı";
                Debug.Log("[Bulut] Hesaba girildi: " + user);
                return null;
            }
            catch (Exception e)
            {
                string why = e is RequestFailedException rf ? Explain(rf) : e.Message;
                // Giriş olmadıysa yeniden anonim oturum açılır ki yedekleme sürsün
                try { if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync(); } catch (Exception) { }
                return why;
            }
        }

        /// <summary>Bu hesaba Google Play Games bağlar (tek dokunuşla koruma). Play Games hesabı başka bir oyuncuya bağlıysa "already_linked" döner.</summary>
        public static async Task<string> LinkPlayGamesAsync()
        {
            if (!await InitAsync()) return Message;
            if (PlayGamesCode == null) return "Google Play Games bu sürümde kapalı";
            try
            {
                string code = await PlayGamesCode(false);
                if (string.IsNullOrEmpty(code)) return "Google Play Games girişi yapılmadı";
                await AuthenticationService.Instance.LinkWithGooglePlayGamesAsync(code);
                try { await AuthenticationService.Instance.GetPlayerInfoAsync(); } catch (Exception) { }
                Debug.Log("[Bulut] Play Games bağlandı");
                return null;
            }
            catch (AuthenticationException e) when (e.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked) { return "already_linked"; }
            catch (AuthenticationException e) { return Explain(e); }
            catch (RequestFailedException e) { return Explain(e); }
            catch (Exception e) { return e.Message; }
        }

        /// <summary>Play Games hesabına bağlı (başka cihazdaki) oyuncuya geçer: bu cihazın oturumu kapanır.</summary>
        public static async Task<string> SignInPlayGamesAsync()
        {
            if (!await InitAsync()) return Message;
            if (PlayGamesCode == null) return "Google Play Games bu sürümde kapalı";
            try
            {
                string code = await PlayGamesCode(false);
                if (string.IsNullOrEmpty(code)) return "Google Play Games girişi yapılmadı";
                if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(true);
                await AuthenticationService.Instance.SignInWithGooglePlayGamesAsync(code);
                try { await AuthenticationService.Instance.GetPlayerInfoAsync(); } catch (Exception) { }
                Status = State.Ready; Message = "Bağlı";
                return null;
            }
            catch (Exception e)
            {
                string why = e is RequestFailedException rf ? Explain(rf) : e.Message;
                try { if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync(); } catch (Exception) { }
                return why;
            }
        }

        /// <summary>Hesabı ve buluttaki bütün verileri siler (Google Play hesap silme kuralı). Hata varsa açıklamasını döndürür.</summary>
        public static async Task<string> DeleteAccountAsync()
        {
            if (!await InitAsync()) return "İnternet bağlantısı gerekli: " + Message;
            try
            {
                try
                {
                    var keys = await CloudSaveService.Instance.Data.Player.ListAllKeysAsync();
                    foreach (var k in keys) { try { await CloudSaveService.Instance.Data.Player.DeleteAsync(k.Key); } catch (Exception) { } }
                }
                catch (Exception e) { Debug.LogWarning("[Bulut] Kayıt silinemedi: " + e.Message); }
                CloudAnalytics.RequestDeletion();
                await AuthenticationService.Instance.DeleteAccountAsync();
                Status = State.Off; Message = "Hesap silindi";
                Debug.Log("[Bulut] Hesap silindi");
                return null;
            }
            catch (Exception e) { return "Silinemedi: " + e.Message; }
        }

        static string Explain(RequestFailedException e)
        {
            if (e.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked) return "Bu kullanıcı adı alınmış ya da hesap zaten bağlı.";
            string m = e.Message ?? "";
            if (m.Contains("WRONG_USERNAME_PASSWORD") || m.Contains("Invalid username or password")) return "Kullanıcı adı ya da şifre yanlış.";
            if (m.Contains("username") || m.Contains("password")) return "Kullanıcı adı ya da şifre kurallara uymuyor.";
            return "Hata: " + m;
        }

        static void Fail(Exception e)
        {
            Status = State.Error;
            Message = e.Message.Contains("cloud project") || e.Message.Contains("projectId") ? "Proje Unity Cloud'a bağlı değil" : "Bağlantı yok";
            Debug.LogWarning("[Bulut] " + e.Message);
        }
#else
        public static bool SignedIn => false;
        public static bool IsAnonymous => true;
        public static string Username => null;
        public static string PlayerId => null;
        public static bool PlayGamesLinked => false;
        public static bool Protected => false;
        public static Task<string> LinkPlayGamesAsync() => Task.FromResult("Bulut paketi kurulu değil");
        public static Task<string> SignInPlayGamesAsync() => Task.FromResult("Bulut paketi kurulu değil");
        public static Task<bool> InitAsync() { Message = "Bulut paketi kurulu değil"; return Task.FromResult(false); }
        public static Task<CloudSnapshot> DownloadAsync() => Task.FromResult<CloudSnapshot>(null);
        public static Task<bool> UploadAsync(string json, long savedAt, int progress) => Task.FromResult(false);
        public static Task<string> LinkPasswordAsync(string user, string pass) => Task.FromResult("Bulut paketi kurulu değil");
        public static Task<string> SignInPasswordAsync(string user, string pass) => Task.FromResult("Bulut paketi kurulu değil");
        public static Task<string> DeleteAccountAsync() => Task.FromResult<string>(null);
#endif
    }
}
