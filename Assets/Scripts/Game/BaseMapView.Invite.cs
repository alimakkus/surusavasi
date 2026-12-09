using SuruSavasi.Core;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Ayarlar > Arkadaşını davet et penceresi: kodum (paylaş/kopyala), kaç arkadaş geldi, kod girme.</summary>
    public partial class BaseMapView
    {
        string inviteInput = "";

        void OpenInvite() { popup = Popup.Invite; Invite.Status = ""; Invite.Refresh(flow.ShowToast); SoundFx.Play("click"); }

        void InvitePopup(float x, float y, float w, float h, GUIStyle head)
        {
            var d = D;
            GUI.Label(new Rect(x + 16, y + 10, w - 70, 36), Dil.T("Arkadaşını davet et"), head);
            var sm = new GUIStyle(small) { wordWrap = true, richText = true };
            GUI.Label(new Rect(x + 20, y + 50, w - 40, 54), Dil.F("<size=13>Arkadaşın senin kodunla başlar ve <b>10. bölümü</b> geçerse: sen <color=#7fe7ff><b>+{0} elmas</b></color>, o <color=#7fe7ff><b>+{1} elmas</b></color> kazanır. En çok {2} arkadaş.</size>", Invite.InviterGems, Invite.InviteeGems, Invite.MaxInvites), sm);

            // Kodum
            var box = new Rect(x + 20, y + 108, w - 40, 64);
            GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Hex("#16263a"), 0, 10);
            bool has = !string.IsNullOrEmpty(d.refCode);
            GUI.Label(new Rect(box.x + 12, box.y + 4, 160, 20), Dil.T("<size=11>Davet kodun</size>"), sm);
            GUI.Label(new Rect(box.x + 12, box.y + 22, 170, 38), has ? $"<size=26><b><color=#ffd23f>{d.refCode}</color></b></size>" : (Invite.Busy ? Dil.T("<size=13>Alınıyor…</size>") : Dil.T("<size=12>İnternete bağlanınca görünür</size>")), sm); // l10n:skip
            GUI.enabled = has;
            if (GUI.Button(new Rect(box.xMax - 196, box.y + 12, 94, 40), Dil.T("Paylaş"), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(15) })) { SoundFx.Play("click"); Invite.Share(d.refCode, flow.ShowToast); }
            if (GUI.Button(new Rect(box.xMax - 96, box.y + 12, 86, 40), Dil.T("Kopyala"), new GUIStyle(btn) { fontSize = Access.Fs(14) })) { SoundFx.Play("click"); GUIUtility.systemCopyBuffer = d.refCode; flow.ShowToast(Dil.T("Kod kopyalandı")); }
            GUI.enabled = true;
            GUI.Label(new Rect(x + 20, y + 178, w - 40, 24), Dil.F("<size=13>Gelen arkadaş: <b>{0}</b> / {1}  ·  kazandığın: <b>{2}</b> elmas</size>", Mathf.Min(d.refSeen, Invite.MaxInvites), Invite.MaxInvites, Mathf.Min(d.refSeen, Invite.MaxInvites) * Invite.InviterGems), sm);

            // Kod girme
            GUI.DrawTexture(new Rect(x + 20, y + 210, w - 40, 1), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, 1, 1, .15f), 0, 0);
            GUI.Label(new Rect(x + 20, y + 218, w - 40, 26), Dil.T("<b>Seni biri mi davet etti?</b>"), sm);
            float iy = y + 248;
            if (d.refDone)
                GUI.Label(new Rect(x + 20, iy, w - 40, 44), Dil.F("<color=#8be39d>✓ Davet ödülün alındı (+{0} elmas).</color>", Invite.InviteeGems), sm);
            else if (!string.IsNullOrEmpty(d.refUsed))
                GUI.Label(new Rect(x + 20, iy, w - 40, 44), Dil.F("<color=#8be39d>Kod girildi.</color> 10. bölümü geçince <b>+{0} elmas</b> senin. <size=11>(şu an {1}. bölümdesin)</size>", Invite.InviteeGems, Mathf.Min(d.unlocked, 10)), sm);
            else if (d.unlocked > 10)
                GUI.Label(new Rect(x + 20, iy, w - 40, 44), Dil.T("<color=#9aa6b8>Davet kodu sadece 10. bölümü geçmeden girilebilir.</color>"), sm);
            else
            {
                inviteInput = GUI.TextField(new Rect(x + 20, iy, w - 150, 46), inviteInput, 8, new GUIStyle(GUI.skin.textField) { fontSize = Access.Fs(20), alignment = TextAnchor.MiddleCenter }).ToUpperInvariant();
                GUI.enabled = !Invite.Busy && inviteInput.Trim().Length >= 6;
                if (GUI.Button(new Rect(x + w - 120, iy, 100, 46), Dil.T("Kullan"), UiSkin.ButtonGreen)) { SoundFx.Play("click"); Invite.Redeem(inviteInput, flow.ShowToast); }
                GUI.enabled = true;
            }
            if (!string.IsNullOrEmpty(Invite.Status))
                GUI.Label(new Rect(x + 20, iy + 52, w - 40, 40), $"<size=12><color=#ffb02e>{Invite.Status}</color></size>", sm); // l10n:skip
            GUI.Label(new Rect(x + 20, y + h - 124, w - 40, 54), Dil.T("<size=11><color=#9aa6b8>Hile koruması: ödüller sunucuda kontrol edilir; aynı kişi kendi kodunu giremez, her oyuncu bir kez kod girebilir.</color></size>"), sm);
            if (GUI.Button(new Rect(x + 20, y + h - 64, w - 40, 46), Dil.T("< Ayarlar"), btn)) { popup = Popup.Settings; SoundFx.Play("click"); }
        }
    }
}
