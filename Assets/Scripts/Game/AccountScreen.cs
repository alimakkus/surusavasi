using SuruSavasi.Cloud;
using SuruSavasi.Core;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Hesap ve bulut kayıt ekranı: durum, şimdi yedekle, hesabı koru (kullanıcı adı + şifre bağla),
    /// başka cihazdaki hesapla giriş (kaydı bu cihaza getirir).</summary>
    public static class AccountScreen
    {
        static string user = "", pass = "", info = "";
        static int mode;          // 0 durum, 1 hesabı koru, 2 başka hesapla giriş, 3 hesabı sil
        static string confirm = "";
        static bool working, pgsConflict;
        static SaveData D => GameServices.Save.Data;

        public static void Draw(GameFlow flow, float x0, float w)
        {
            if (GUI.Button(new Rect(x0, 48, 90, 40), Dil.T("‹ Geri"), UiSkin.Button)) { if (mode != 0) { mode = 0; info = ""; } else flow.Show(GameScreen.Base); return; }
            GUI.Label(new Rect(x0 + 100, 48, w - 100, 40), Dil.T("<b>Hesap ve Bulut Kayıt</b>"), UiSkin.Label);
            var lab = new GUIStyle(UiSkin.Label) { richText = true, wordWrap = true, fontSize = Access.Fs(15) };
            var sm = new GUIStyle(UiSkin.Small) { richText = true, wordWrap = true, fontSize = Access.Fs(13) };

            // Durum kartı
            var r = new Rect(x0, 98, w, 172);
            GUI.Box(r, "", UiSkin.Card);
            string st = !CloudSync.Supported ? Dil.T("<color=#ff8a80>Bulut paketi kurulu değil</color>")
                : CloudSync.Status == CloudSync.State.Ready ? Dil.T("<color=#8be39d>Bağlı</color>")
                : CloudSync.Status == CloudSync.State.Connecting ? Dil.T("<color=#ffd23f>Bağlanıyor…</color>")
                : $"<color=#ff8a80>{Dil.T(CloudSync.Message)}</color>";
            string acc = CloudSync.Username != null ? Dil.F("<color=#8be39d>Korunuyor</color> · kullanıcı adı: <b>{0}</b>", CloudSync.Username)
                : CloudSync.PlayGamesLinked ? Dil.T("<color=#8be39d>Korunuyor</color> · Google Play Games")
                : Dil.T("<color=#ffb02e>Korunmuyor</color> (sadece bu cihaza bağlı)");
            string last = CloudSaveManager.LastUpload.HasValue ? CloudSaveManager.LastUpload.Value.ToString(Dil.T("HH:mm")) : "—";
            int pend = Core.Meta.GemLedger.Pending(D);
            string gem = !CloudEconomy.Supported ? Dil.T("<color=#7d8696>sunucu doğrulaması kapalı</color>")
                : EconomySync.Verified ? Dil.T("<color=#8be39d>sunucuda doğrulandı</color>")
                : D.gemServerBal < 0 && pend == 0 ? Dil.T("<color=#7d8696>sunucuya henüz bağlanmadı</color>")
                : !string.IsNullOrEmpty(EconomySync.Status) ? Dil.F("<color=#ffb02e>{0} işlem bekliyor</color> <size=11>({1})</size>", pend, EconomySync.Status)
                : Dil.F("<color=#ffd23f>{0} işlem bekliyor</color>", pend);
            GUI.Label(new Rect(r.x + 16, r.y + 10, r.width - 32, 152),
                Dil.F("Bulut: {0}\nHesap: {1}\nSon yedek: <b>{2}</b>   ·   Seviye {3}, ★ {4}\nElmas: <b>{5}</b> · {6}\n<size=11><color=#7d8696>Oyuncu kimliği: {7}</color></size>", st, acc, last, D.unlocked, Core.Meta.Progress.TotalStars(D), D.diamonds, gem, CloudSync.PlayerId ?? "—"), lab);

            float y = r.yMax + 12;
            if (mode == 0)
            {
                if (CloudSync.Status == CloudSync.State.Ready)
                {
                    GUI.enabled = !CloudSaveManager.Busy;
                    if (GUI.Button(new Rect(x0, y, w, 56), Dil.T("Şimdi yedekle"), UiSkin.ButtonGreen)) { CloudSaveManager.UploadNow(); EconomySync.SyncNow(); info = Dil.T("Yedeklendi"); }
                    GUI.enabled = true;
                }
                else
                {
                    GUI.enabled = CloudSync.Supported && CloudSync.Status != CloudSync.State.Connecting;
                    if (GUI.Button(new Rect(x0, y, w, 56), Dil.T("Tekrar bağlan"), UiSkin.Button)) Reconnect();
                    GUI.enabled = true;
                }
                y += 66;
                if (pgsConflict)
                {
                    // Play Games hesabı başka bir kayda bağlı: oyuncu o kayda geçebilir
                    GUI.Box(new Rect(x0, y, w, 92), "", UiSkin.CardDark);
                    GUI.Label(new Rect(x0 + 12, y + 6, w - 24, 84), Dil.T("<color=#ffb02e><b>Bu Google Play Games hesabında başka bir kayıt var.</b></color>\nO kayda geçersen bu cihazdaki ilerleme onun <b>yerine geçer</b>."), sm);
                    y += 100;
                    GUI.enabled = !working;
                    if (GUI.Button(new Rect(x0, y, w, 56), working ? Dil.T("Lütfen bekle…") : Dil.T("O kayda geç"), UiSkin.ButtonGold)) SignInPlayGames(flow);
                    GUI.enabled = true;
                    y += 62;
                    if (GUI.Button(new Rect(x0, y, w, 34), Dil.T("<color=#9fe8ff>Vazgeç</color>"), new GUIStyle(sm) { alignment = TextAnchor.MiddleCenter })) { pgsConflict = false; info = ""; }
                    y += 40;
                }
                else if (!CloudSync.Protected)
                {
                    if (PlayGames.Available)
                    {
                        GUI.Label(new Rect(x0, y, w, 60), Dil.T("<b>Kaydını koru:</b> Google Play Games hesabına bağla. Telefonun değişirse aynı Google hesabıyla girdiğinde kaldığın yerden devam edersin."), sm);
                        y += 62;
                        GUI.enabled = !working;
                        if (GUI.Button(new Rect(x0, y, w, 56), working ? Dil.T("Lütfen bekle…") : Dil.T("Google Play Games ile koru (tek dokunuş)"), UiSkin.ButtonGold)) LinkPlayGames(flow);
                        GUI.enabled = true;
                        y += 62;
                        if (GUI.Button(new Rect(x0, y, w, 34), Dil.T("<color=#9fe8ff>ya da kullanıcı adı + şifre belirle ></color>"), new GUIStyle(sm) { alignment = TextAnchor.MiddleCenter })) { mode = 1; info = ""; }
                        y += 42;
                    }
                    else
                    {
                        GUI.Label(new Rect(x0, y, w, 60), Dil.T("<b>Kaydını koru:</b> bir kullanıcı adı ve şifre belirle. Telefonun değişirse ya da oyunu silersen, aynı bilgilerle başka cihazda kaldığın yerden devam edersin."), sm);
                        y += 62;
                        if (GUI.Button(new Rect(x0, y, w, 56), Dil.T("Hesabımı koru (kullanıcı adı + şifre)"), UiSkin.ButtonGold)) { mode = 1; info = ""; }
                        y += 66;
                    }
                }
                GUI.Label(new Rect(x0, y, w, 44), Dil.T("<b>Başka cihazda oynadın mı?</b> O hesabın bilgileriyle gir, kaydın bu cihaza gelsin."), sm);
                y += 46;
                if (PlayGames.Available)
                {
                    float hw = (w - 10) / 2;
                    GUI.enabled = !working;
                    if (GUI.Button(new Rect(x0, y, hw, 56), Dil.T("Play Games ile gir"), UiSkin.Button)) SignInPlayGames(flow);
                    GUI.enabled = true;
                    if (GUI.Button(new Rect(x0 + hw + 10, y, hw, 56), Dil.T("Kullanıcı adıyla gir"), UiSkin.Button)) { mode = 2; info = ""; }
                }
                else if (GUI.Button(new Rect(x0, y, w, 56), Dil.T("Başka cihazdaki hesabımla giriş yap"), UiSkin.Button)) { mode = 2; info = ""; }
                y += 66;
                if (GUI.Button(new Rect(x0, y, w, 34), Dil.T("<color=#ff8a80>Hesabımı ve verilerimi sil</color>"), new GUIStyle(sm) { alignment = TextAnchor.MiddleCenter, fontSize = Access.Fs(14) })) { mode = 3; info = ""; confirm = ""; }
                y += 40;
            }
            else if (mode == 3)
            {
                // Hesap silme: buluttaki kayıt ve hesap (varsa) ile bu cihazdaki ilerleme geri dönüşsüz silinir
                GUI.Box(new Rect(x0, y, w, 150), "", UiSkin.CardDark);
                GUI.Label(new Rect(x0 + 12, y + 8, w - 24, 140),
                    Dil.T("<b><color=#ff8a80>Hesabını silmek üzeresin.</color></b>\nBu cihazdaki ilerlemen") + (CloudSync.PlayerId != null ? Dil.T(", buluttaki yedeğin ve hesabın (kullanıcı adı dahil)") : "") +
                    Dil.T(" kalıcı olarak silinir. Satın aldığın elmaslar ve paketler de gider. Bu işlem <b>geri alınamaz</b>.\nOnaylamak için aşağıya büyük harfle <b>SİL</b> yaz."), sm);
                y += 158;
                confirm = GUI.TextField(new Rect(x0, y, w, 44), confirm, 6, new GUIStyle(GUI.skin.textField) { fontSize = Access.Fs(18), alignment = TextAnchor.MiddleCenter });
                y += 52;
                bool ok = confirm.Trim() == Dil.T("SİL") || confirm.Trim() == "SIL" || confirm.Trim() == "SİL"; // l10n:skip
                GUI.enabled = ok && !working;
                if (GUI.Button(new Rect(x0, y, w, 56), working ? Dil.T("Siliniyor…") : Dil.T("HESABIMI KALICI OLARAK SİL"), UiSkin.ButtonRed)) DeleteAll(flow);
                GUI.enabled = true;
                y += 64;
                if (GUI.Button(new Rect(x0, y, w, 30), Dil.T("<color=#9fe8ff>Web'den silme talebi ve ayrıntılar ></color>"), new GUIStyle(sm) { alignment = TextAnchor.MiddleCenter })) Application.OpenURL(Links.DeleteAccount);
                y += 36;
            }
            else
            {
                GUI.Label(new Rect(x0, y, w, 64), mode == 1
                    ? Dil.T("Kullanıcı adı: 3-20 karakter (harf, rakam, . - @ _).\nŞifre: 8-30 karakter; büyük harf, küçük harf, rakam ve sembol içermeli.")
                    : Dil.T("<color=#ffb02e>Dikkat:</color> giriş yapınca o hesabın kaydı bu cihazdakinin <b>yerine geçer</b>. Bu cihazdaki ilerleme korunmamışsa kaybolur."), sm);
                y += 70;
                GUI.Label(new Rect(x0, y, w, 22), Dil.T("Kullanıcı adı"), sm); y += 22;
                user = GUI.TextField(new Rect(x0, y, w, 44), user, 20, new GUIStyle(GUI.skin.textField) { fontSize = Access.Fs(18), alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 4, 4) });
                y += 52;
                GUI.Label(new Rect(x0, y, w, 22), Dil.T("Şifre"), sm); y += 22;
                pass = GUI.PasswordField(new Rect(x0, y, w, 44), pass, '•', 30, new GUIStyle(GUI.skin.textField) { fontSize = Access.Fs(18), alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 4, 4) });
                y += 56;
                GUI.enabled = !working && user.Length >= 3 && pass.Length >= 8;
                if (GUI.Button(new Rect(x0, y, w, 58), working ? Dil.T("Lütfen bekle…") : mode == 1 ? Dil.T("HESABIMI KORU") : Dil.T("GİRİŞ YAP VE KAYDI GETİR"), UiSkin.ButtonGold))
                { if (mode == 1) Link(flow); else SignIn(flow); }
                GUI.enabled = true;
                y += 68;
            }
            if (!string.IsNullOrEmpty(info)) GUI.Label(new Rect(x0, y, w, 60), info, new GUIStyle(sm) { alignment = TextAnchor.MiddleCenter });
        }

        /// <summary>Önce buluttaki hesap ve veriler (bağlıysa), sonra bu cihazdaki kayıt ve ayarlar silinir; oyun kapanır,
        /// yeniden açılınca sıfırdan başlar.</summary>
        static async void DeleteAll(GameFlow flow)
        {
            working = true; info = "";
            if (CloudSync.Supported && CloudSync.PlayerId != null)
            {
                string err = await CloudSync.DeleteAccountAsync();
                if (err != null) { working = false; info = Dil.F("<color=#ff8a80>{0}</color>\nİnternet yoksa sonra tekrar dene ya da web sayfasından talep gönder.", err); return; }
            }
            try { GameServices.Notifications?.CancelAll(); } catch (System.Exception) { }
            GameServices.Analytics?.LogEvent("account_deleted", null);
            LocalSaveService.Frozen = true;
            PlayerPrefs.DeleteAll(); PlayerPrefs.Save();
            working = false; mode = 0; confirm = "";
            info = Dil.T("<color=#8be39d>Hesabın ve verilerin silindi. Oyun kapanıyor.</color>");
            flow.ShowToast(Dil.T("Hesabın silindi"));
            await System.Threading.Tasks.Task.Delay(1800);
            Application.Quit();
        }

        static async void Reconnect() { info = Dil.T("Bağlanıyor…"); info = await CloudSync.InitAsync() ? Dil.T("Bağlandı") : Dil.T(CloudSync.Message); }

        static async void Link(GameFlow flow)
        {
            working = true; info = "";
            string err = await CloudSync.LinkPasswordAsync(user.Trim(), pass);
            working = false;
            if (err == null) { info = Dil.T("<color=#8be39d>Hesabın korunuyor! Bu bilgileri unutma.</color>"); pass = ""; mode = 0; CloudSaveManager.UploadNow(); SoundFx.Play("chest"); }
            else info = $"<color=#ff8a80>{Dil.T(err)}</color>";
        }

        static async void LinkPlayGames(GameFlow flow)
        {
            working = true; info = "";
            string err = await CloudSync.LinkPlayGamesAsync();
            working = false;
            if (err == null) { info = Dil.T("<color=#8be39d>Hesabın Google Play Games ile korunuyor!</color>"); CloudSaveManager.UploadNow(); SoundFx.Play("chest"); }
            else if (err == "already_linked") pgsConflict = true;
            else info = $"<color=#ff8a80>{Dil.T(err)}</color>";
        }

        static async void SignInPlayGames(GameFlow flow)
        {
            working = true; info = "";
            string err = await CloudSync.SignInPlayGamesAsync();
            if (err != null) { working = false; info = $"<color=#ff8a80>{Dil.T(err)}</color>"; return; }
            pgsConflict = false;
            await AfterSignIn(flow);
        }

        static async System.Threading.Tasks.Task AfterSignIn(GameFlow flow)
        {
            var snap = await CloudSync.DownloadAsync();
            working = false; pass = "";
            if (snap != null && !string.IsNullOrEmpty(snap.json))
            {
                CloudSaveManager.Apply(snap.json);
                SoundFx.Play("promote");
                flow.ShowToast(Dil.F("Hoş geldin! Seviye {0} kaydın yüklendi", D.unlocked));
                mode = 0;
            }
            else { info = Dil.T("Bu hesapta kayıt bulunamadı; bu cihazdaki ilerleme bu hesaba yedeklenecek."); mode = 0; CloudSaveManager.UploadNow(); }
        }

        static async void SignIn(GameFlow flow)
        {
            working = true; info = "";
            string err = await CloudSync.SignInPasswordAsync(user.Trim(), pass);
            if (err != null) { working = false; info = $"<color=#ff8a80>{Dil.T(err)}</color>"; return; }
            var snap = await CloudSync.DownloadAsync();
            working = false; pass = "";
            if (snap != null && !string.IsNullOrEmpty(snap.json))
            {
                CloudSaveManager.Apply(snap.json);
                SoundFx.Play("promote");
                flow.ShowToast(Dil.F("Hoş geldin! Seviye {0} kaydın yüklendi", D.unlocked));
                mode = 0;
            }
            else { info = Dil.T("Bu hesapta kayıt bulunamadı; bu cihazdaki ilerleme bu hesaba yedeklenecek."); mode = 0; CloudSaveManager.UploadNow(); }
        }
    }
}
