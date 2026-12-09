using System;
using System.Text;
using SuruSavasi.Cloud;
using SuruSavasi.Core;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Destek: "Sorun bildir" e-postası (oyuncu kimliği, cihaz ve oyun bilgisi hazır yazılı) ve
    /// "Satın alımları geri yükle". Destek adresi Links.SupportEmail'de; boşsa bilgiler panoya kopyalanır.</summary>
    public static class Support
    {
        public static bool HasEmail => !string.IsNullOrEmpty(Links.SupportEmail);

        /// <summary>Destek e-postasına eklenen bilgiler (kişisel bilgi yok: ad, konum, iletişim bilgisi içermez).</summary>
        public static string Report()
        {
            var d = GameServices.Save?.Data;
            var sb = new StringBuilder();
            sb.Append(Dil.T("Oyuncu kimliği: ")).Append(CloudSync.PlayerId ?? "-").Append('\n');
            sb.Append(Dil.T("Kullanıcı adı: ")).Append(CloudSync.Username ?? "-").Append('\n');
            sb.Append(Dil.T("Sürüm: ")).Append(Application.version).Append(" (").Append(GameServices.Store?.Name ?? "-").Append(")\n");
            sb.Append(Dil.T("Cihaz: ")).Append(SystemInfo.deviceModel).Append(", ").Append(SystemInfo.operatingSystem).Append('\n');
            if (d != null)
            {
                sb.Append(Dil.T("Geçilen bölüm: ")).Append(Math.Max(0, d.unlocked - 1)).Append('\n');
                sb.Append(Dil.T("Elmas: ")).Append(GameServices.Wallet?.Get(Currency.Diamonds) ?? 0)
                  .Append(Dil.T(", bekleyen elmas işlemi: ")).Append(GemLedger.Pending(d)).Append('\n');
            }
            sb.Append(Dil.T("Saat (UTC): ")).Append(GameClock.UtcNow.ToString(Dil.T("yyyy-MM-dd HH:mm")));
            return sb.ToString();
        }

        /// <summary>E-posta uygulamasını hazır metinle açar; adres yoksa bilgileri panoya kopyalar.</summary>
        public static void ReportProblem(Action<string> toast)
        {
            string info = Report();
            GUIUtility.systemCopyBuffer = info;
            if (!HasEmail) { toast?.Invoke(Dil.T("Bilgilerin panoya kopyalandı")); return; }
            string body = Dil.T("Sorunu buraya yaz (ne oldu, ne zaman oldu):\n\n\n\nSatın alma sorunuysa Google Play e-postandaki sipariş numarasını (GPA. ile başlar) ekle.\n\n--- Oyun bilgileri (silme) ---\n") + info;
            string url = "mailto:" + Links.SupportEmail + Dil.T("?subject=") + Uri.EscapeDataString(Dil.T("Sürü Savaşı destek")) + Dil.T("&body=") + Uri.EscapeDataString(body);
            Application.OpenURL(url);
            toast?.Invoke(Dil.T("E-posta uygulaması açılıyor"));
            GameServices.Analytics?.LogEvent("support_open", null);
        }

        /// <summary>Mağazadan kalıcı satın alımları (Reklamsız, Başlangıç paketi) geri ister ve elmas defterini sunucuyla eşitler.</summary>
        public static void RestorePurchases(Action<string> toast)
        {
            EconomySync.SyncSoon();
            var store = GameServices.Store;
            if (store == null || !store.IsReady) { toast?.Invoke(Dil.T("Mağazaya bağlanılamadı. İnternetini kontrol edip tekrar dene.")); return; }
            store.RestorePurchases(ok => toast?.Invoke(ok
                ? Dil.T("Satın alımların kontrol edildi. Eksik varsa \"Sorun bildir\"e dokun.")
                : Dil.T("Mağazaya bağlanılamadı. Biraz sonra tekrar dene.")));
        }
    }
}
