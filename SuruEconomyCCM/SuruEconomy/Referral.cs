using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SuruEconomy
{
    /// <summary>Arkadaşını davet et kuralları (Unity'siz test edilebilir, ağ çağrısı yok).
    /// Her oyuncunun 6 harfli sabit bir kodu vardır. Yeni oyuncu 10. bölümü geçmeden kodu girebilir;
    /// 10. bölümü geçince ikisine de elmas verilir. Bakiyeler sunucuda (Protected) tutulduğu için istemci hile yapamaz.</summary>
    public static class Referral
    {
        public const int InviteeGems = 40;      // davet edilen (yeni oyuncu)
        public const int InviterGems = 50;      // davet eden, arkadaş başına
        public const int MaxInvites = 20;       // davet eden en çok bu kadar ödül alır
        public const int DoneUnlocked = 11;     // unlocked 11 = 10. bölüm geçildi
        public const int RedeemMaxUnlocked = 10; // 10. bölüm geçildiyse artık kod girilemez
        public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789"; // karışan harfler (I, L, O, 0, 1) yok

        /// <summary>Oyuncu kimliğinden sabit kod. Çakışma olursa salt 1, 2... ile yeniden üretilir.</summary>
        public static string Code(string playerId, int salt = 0)
        {
            using var sha = SHA256.Create();
            var h = sha.ComputeHash(Encoding.UTF8.GetBytes("suru:" + playerId + (salt > 0 ? "#" + salt : "")));
            var sb = new StringBuilder();
            for (int i = 0; i < 6; i++) sb.Append(Alphabet[h[i] % Alphabet.Length]);
            return sb.ToString();
        }

        /// <summary>Kullanıcının yazdığını düzeltir: boşluk ve tire atılır, büyük harfe çevrilir. Geçersizse boş döner.</summary>
        public static string Normalize(string code)
        {
            if (string.IsNullOrEmpty(code)) return "";
            var s = code.Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");
            return Regex.IsMatch(s, "^[" + Alphabet + "]{6}$") ? s : "";
        }

        public static string Key(string code) => "c_" + code;   // Cloud Save anahtarı (custom item "referrals")

        /// <summary>Kod girişi. Hata kodu döner ("" = başarılı): bad_code, already, self, not_found, too_late.</summary>
        public static string Redeem(EcoState me, string myId, string ownerId, int unlocked)
        {
            if (!string.IsNullOrEmpty(me.RefBy)) return "already";
            if (string.IsNullOrEmpty(ownerId)) return "not_found";
            if (ownerId == myId) return "self";
            if (unlocked > RedeemMaxUnlocked) return "too_late";
            me.RefBy = ownerId;
            return "";
        }

        /// <summary>Davet edilen 10. bölümü geçince: kendi ödülü verilir. Hata: none, done, not_yet.</summary>
        public static string Complete(EcoState me, int unlocked)
        {
            if (string.IsNullOrEmpty(me.RefBy)) return "none";
            if (me.RefDone) return "done";
            if (unlocked < DoneUnlocked) return "not_yet";
            me.RefDone = true;
            me.Bal += InviteeGems;
            return "";
        }

        /// <summary>Davet edenin ödülü (davet edilen tamamlayınca bir kez). Sınıra ulaşıldıysa sayılır ama elmas verilmez.</summary>
        public static int CreditInviter(EcoState inviter)
        {
            inviter.RefCount++;
            if (inviter.RefCount > MaxInvites) return 0;
            inviter.Bal += InviterGems;
            return InviterGems;
        }

        /// <summary>Oyuncunun bulut kaydından (JSON) açık bölüm sayısını okur; bulunamazsa 0.</summary>
        public static int Unlocked(string saveJson)
        {
            if (string.IsNullOrEmpty(saveJson)) return 0;
            // kayıt bulutta JSON metni olarak durduğu için tırnaklar kaçışlı (\") gelebilir
            var m = Regex.Match(saveJson, @"\\?""unlocked\\?""\s*:\s*(\d+)");
            return m.Success && int.TryParse(m.Groups[1].Value, out int n) ? n : 0;
        }
    }
}
