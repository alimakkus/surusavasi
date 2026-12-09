using SuruSavasi.Core;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Ana ekranda "Duyurular" düğmesi (okunmamış varsa kırmızı nokta) ve duyuru penceresi.</summary>
    public partial class BaseMapView
    {
        Vector2 newsScroll;

        void NewsHudButton(float x, float y)
        {
            News.Tick();
            var list = News.Visible;
            if (list.Count == 0) return;
            var r = new Rect(x, y, 104, 40);
            if (GUI.Button(r, Dil.T("Duyurular"), new GUIStyle(btn) { fontSize = Access.Fs(13) })) { SoundFx.Play("click"); newsScroll = Vector2.zero; popup = Popup.News; }
            if (News.Unread > 0) { float pu = 1 + .15f * Mathf.Sin(t * 6); GUI.DrawTexture(new Rect(r.xMax - 10 - 6 * pu, r.y - 4 - 6 * pu, 14 * pu, 14 * pu), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(.88f, .27f, .23f), 0, 7 * pu); }
        }

        void NewsPopup(float x, float y, float w, float h, GUIStyle head)
        {
            GUI.Label(new Rect(x + 16, y + 10, w - 70, 36), Dil.T("Duyurular"), head);
            var list = News.Visible;
            var title = new GUIStyle(label) { fontSize = Access.Fs(16), fontStyle = FontStyle.Bold, wordWrap = true, richText = true };
            var body = new GUIStyle(small) { wordWrap = true, richText = true, fontSize = Access.Fs(13) };
            var date = new GUIStyle(small) { fontSize = Access.Fs(11), richText = true };
            float iw = w - 40, total = 0;
            var hs = new float[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var tx = list[i].Local;
                hs[i] = 16 + title.CalcHeight(new GUIContent(tx.title), iw - 24) + 20 + body.CalcHeight(new GUIContent(tx.body), iw - 24)
                        + (string.IsNullOrEmpty(list[i].action) ? 4 : 48);
                total += hs[i] + 10;
            }
            var view = new Rect(x + 20, y + 54, iw + 14, h - 54 - 74);
            newsScroll = GUI.BeginScrollView(view, newsScroll, new Rect(0, 0, iw, total));
            float cy = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var it = list[i]; var tx = it.Local;
                var r = new Rect(0, cy, iw, hs[i]);
                GUI.Box(r, "", News.IsNew(it) ? UiSkin.CardGold : UiSkin.CardDark);
                float ty = cy + 8;
                float th = title.CalcHeight(new GUIContent(tx.title), iw - 24);
                GUI.Label(new Rect(12, ty, iw - 24, th), tx.title, title); ty += th;
                GUI.Label(new Rect(12, ty, iw - 24, 18), (News.IsNew(it) ? Dil.T("<color=#ff8a80>YENİ</color> · ") : "") + $"<color=#9aa6b8>{it.date}</color>", date); ty += 20;
                float bh = body.CalcHeight(new GUIContent(tx.body), iw - 24);
                GUI.Label(new Rect(12, ty, iw - 24, bh), tx.body, body); ty += bh + 4;
                if (!string.IsNullOrEmpty(it.action) && GUI.Button(new Rect(12, ty, 120, 38), Dil.T("Git ›"), new GUIStyle(UiSkin.ButtonGold) { fontSize = Access.Fs(14) }))
                { SoundFx.Play("click"); News.MarkAllRead(); popup = Popup.None; News.Go(flow, it.action); GUI.EndScrollView(); return; }
                cy += hs[i] + 10;
            }
            GUI.EndScrollView();
            if (GUI.Button(new Rect(x + 20, y + h - 64, w - 40, 46), Dil.T("Tamam"), btn)) { SoundFx.Play("click"); News.MarkAllRead(); popup = Popup.None; }
        }
    }
}
