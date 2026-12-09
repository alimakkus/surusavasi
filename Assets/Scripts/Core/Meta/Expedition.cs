using System;
using System.Collections.Generic;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Değerli madenler: ittifak bölgesinde 4 saatte bir yenilenen altın/demir/yiyecek madenleri. Her madeni küçük bir
    /// bekçi sürü korur: önce bekçiyi yen (enerji + kısa savaş), sonra askerlerini sefere gönder. Askerler madene yürür,
    /// toplar, döner; dönünce kaynak toplanır. Uzak madenler zengin ama yol uzun. Aynı anda en çok 1–4 sefer.
    /// İttifak toprağındaki madenler %20 daha hızlı toplanır. Sefer geri çağrılırsa o ana kadar toplanan kadarıyla döner.</summary>
    public static class Expedition
    {
        public const int Count = 12, MinRing = 9, MaxRing = 27, SecPerTile = 15, MinTravel = 30, MaxTravel = 1800;
        public static readonly string[] KindNames = { Dil.T("Altın"), Dil.T("Demir"), Dil.T("Yiyecek") };
        public static readonly string[] KindColors = { "#ffd23f", "#b0bec5", "#8be39d" };
        public static readonly string[] KindIcons = { "◆", "■", "♣" };
        public enum State { Outbound, Gathering, Returning, Back }

        static long Now => WorldMap.Clock();
        static int H(int a, int b, int c = 0, int e = 0) => WorldMap.H(a, b, c, e);

        public class Node { public int x, y, kind, lvl; public string key; }

        static List<Node> cache; static string cacheKey;
        /// <summary>Bu penceredeki (4 saat) tüm madenler (kullanılmış olsa bile). Konumlar ittifak + pencereden gelir.</summary>
        public static List<Node> All(SaveData d)
        {
            long win = WorldMap.Window; int seed = WorldMap.Seed(d);
            var mem = WorldMap.MemberBases(d);
            string ck = $"{win}_{seed}_{d.mapX}_{d.mapY}_{mem.Count}";
            if (cache != null && cacheKey == ck) return cache;
            var l = new List<Node>();
            for (int i = 0; i < Count; i++)
                for (int k = 0; k < 30; k++)
                {
                    int h = H(seed, (int)win, i, k);
                    int r = MinRing + h % (MaxRing - MinRing + 1);
                    double a = (H(h, 7) % 3600) / 3600.0 * Math.PI * 2;
                    int x = WorldMap.Mid + (int)Math.Round(Math.Cos(a) * r), y = WorldMap.Mid + (int)Math.Round(Math.Sin(a) * r);
                    if (x < 2 || y < 2 || x > WorldMap.Size - 3 || y > WorldMap.Size - 3) continue;
                    if (WorldMap.Cheb(x, y, d.mapX, d.mapY) < 3) continue;
                    bool bad = false;
                    foreach (var m in mem) if (WorldMap.Cheb(x, y, m.x, m.y) < 2) { bad = true; break; }
                    foreach (var n in l) if (WorldMap.Cheb(x, y, n.x, n.y) < 3) { bad = true; break; }
                    if (bad) continue;
                    l.Add(new Node { x = x, y = y, kind = H(h, 9) % 3, lvl = WorldMap.RingLevel(x, y), key = $"n{win}_{x}_{y}" });
                    break;
                }
            cache = l; cacheKey = ck;
            return l;
        }

        static void Clean(SaveData d)
        {
            string pre = "n" + WorldMap.Window + "_";
            d.nodeUsed.RemoveAll(k => !k.StartsWith(pre));
            d.mapKilled.RemoveAll(k => k.StartsWith("n") && !k.StartsWith(pre));
        }

        /// <summary>Bir dikdörtgendeki kullanılmamış madenler.</summary>
        public static List<Node> NodesIn(SaveData d, int x0, int y0, int x1, int y1)
        {
            Clean(d);
            var list = new List<Node>();
            foreach (var n in All(d)) if (n.x >= x0 && n.x <= x1 && n.y >= y0 && n.y <= y1 && !d.nodeUsed.Contains(n.key)) list.Add(n);
            return list;
        }
        public static Node NodeAt(SaveData d, int x, int y) { foreach (var n in NodesIn(d, x, y, x, y)) return n; return null; }
        /// <summary>Madenlerin yenilenmesine kalan saniye.</summary>
        public static int RefreshIn => (int)(((WorldMap.Window + 1) * WorldMap.WindowMs - Now) / 1000);

        // ---------------- Bekçi ----------------
        /// <summary>Bekçi sürünün seviyesi: zengin madenin bekçisi güçlü (en çok saldırabildiğin seviye kadar).</summary>
        public static int GuardLevel(SaveData d, Node n) { int max = WorldMap.MaxAttack(d); return Math.Max(1, Math.Min(max, max - 8 + n.lvl)); }
        public static bool Cleared(SaveData d, Node n) => d.mapKilled.Contains(n.key);
        public static string GuardName(SaveData d, Node n) => (Invasion.Active ? Dil.T("Altın ") : "") + WorldMap.ZombieName(GuardLevel(d, n));
        /// <summary>Bekçiye saldırı için enerji harcar. Hata metni ya da null.</summary>
        public static string StartGuard(SaveData d, Node n)
        {
            if (n == null || d.nodeUsed.Contains(n.key)) return Dil.T("Bu maden artık yok");
            if (Cleared(d, n)) return Dil.T("Bekçi zaten yenildi");
            if (!WorldMap.UseEnergy(d, WorldMap.CostZombie)) return Dil.T("Yeterli enerji yok");
            return null;
        }
        public static LevelReward ClearGuard(SaveData d, Node n) => WorldMap.KillGuard(d, n.key, GuardLevel(d, n));

        // ---------------- Sayılar ----------------
        public static int MaxMarches(SaveData d) => 1 + Math.Min(3, d.unlocked / 25);
        public static int Amount(SaveData d, int lvl) => (int)(600 * lvl * (1 + Math.Min(100, d.unlocked) / 25f) * (1 + .05f * AllianceTech.Lv(d, AllianceTech.Border)));
        public static int GatherSec(SaveData d, Node n) => (int)((20 + 8 * n.lvl) * 60 * (WorldMap.InMyTerritory(d, n.x, n.y) ? .8f : 1f));
        public static int TravelSec(SaveData d, int x, int y)
        {
            double dx = x - d.mapX, dy = y - d.mapY;
            return (int)Math.Max(MinTravel, Math.Min(MaxTravel, Math.Sqrt(dx * dx + dy * dy) * SecPerTile));
        }

        // ---------------- Seferler ----------------
        public class March { public int idx, kind, lvl, x, y, amount, travel, gather; public long start; public string key; }
        static March Parse(string s, int i)
        {
            var p = s.Split('|'); if (p.Length < 9) return null;
            return new March { idx = i, key = p[0], kind = int.Parse(p[1]), lvl = int.Parse(p[2]), x = int.Parse(p[3]), y = int.Parse(p[4]), start = long.Parse(p[5]), travel = int.Parse(p[6]), gather = int.Parse(p[7]), amount = int.Parse(p[8]) };
        }
        static string Ser(March m) => $"{m.key}|{m.kind}|{m.lvl}|{m.x}|{m.y}|{m.start}|{m.travel}|{m.gather}|{m.amount}";
        public static List<March> Marches(SaveData d) { var l = new List<March>(); for (int i = 0; i < d.marches.Count; i++) { var m = Parse(d.marches[i], i); if (m != null) l.Add(m); } return l; }
        public static long EndOf(March m) => m.start + (2L * m.travel + m.gather) * 1000;
        public static State StateOf(March m)
        {
            long el = Now - m.start;
            if (el < m.travel * 1000L) return State.Outbound;
            if (el < (m.travel + (long)m.gather) * 1000) return State.Gathering;
            if (el < (2L * m.travel + m.gather) * 1000) return State.Returning;
            return State.Back;
        }
        public static int SecondsLeft(March m) => (int)Math.Max(0, (EndOf(m) - Now) / 1000);
        /// <summary>Haritada nerede (kare cinsinden, ara konum): gidişte üsten madene, dönüşte madenden üsse.</summary>
        public static (float x, float y) Pos(SaveData d, March m)
        {
            float el = (Now - m.start) / 1000f, f;
            if (el < m.travel) f = el / Math.Max(1, m.travel);
            else if (el < m.travel + m.gather) f = 1;
            else f = Math.Max(0, 1 - (el - m.travel - m.gather) / Math.Max(1, m.travel));
            return (d.mapX + (m.x - d.mapX) * f, d.mapY + (m.y - d.mapY) * f);
        }
        public static int Active(SaveData d) { int n = 0; foreach (var m in Marches(d)) if (StateOf(m) != State.Back) n++; return n; }
        public static March At(SaveData d, int x, int y) { foreach (var m in Marches(d)) if (m.x == x && m.y == y && StateOf(m) != State.Back) return m; return null; }

        /// <summary>Sefer gönderir (bekçi yenilmiş olmalı). Hata metni ya da null.</summary>
        public static string Send(SaveData d, Node n)
        {
            if (n == null || d.nodeUsed.Contains(n.key)) return Dil.T("Bu maden artık yok");
            if (!Cleared(d, n)) return Dil.T("Önce madenin bekçisini yen");
            if (Active(d) >= MaxMarches(d)) return Dil.F("Aynı anda en çok {0} sefer (bölüm ilerledikçe artar)", MaxMarches(d));
            d.nodeUsed.Add(n.key);
            var m = new March { key = n.key, kind = n.kind, lvl = n.lvl, x = n.x, y = n.y, start = Now, travel = TravelSec(d, n.x, n.y), gather = GatherSec(d, n), amount = Amount(d, n.lvl) };
            d.marches.Add(Ser(m));
            return null;
        }

        /// <summary>Geri çağır: o ana kadar toplanan kadarıyla, yürüdüğü yol kadar sürede döner.</summary>
        public static bool Recall(SaveData d, March m)
        {
            var st = StateOf(m); if (st == State.Returning || st == State.Back) return false;
            long now = Now; float el = (now - m.start) / 1000f;
            int back = st == State.Outbound ? (int)Math.Max(1, el) : m.travel;
            float got = st == State.Outbound ? 0 : Math.Min(1, (el - m.travel) / Math.Max(1, m.gather));
            var r = new March { key = m.key, kind = m.kind, lvl = m.lvl, x = m.x, y = m.y, travel = back, gather = 0, start = now - back * 1000L, amount = (int)(m.amount * got) };
            d.marches[m.idx] = Ser(r);
            return true;
        }

        /// <summary>Dönen seferlerin kaynaklarını toplar ve listeden siler. Toplam ödülü ve dönen sefer sayısını verir.</summary>
        public static LevelReward Collect(SaveData d, out int count)
        {
            var sum = new LevelReward(); count = 0;
            for (int i = d.marches.Count - 1; i >= 0; i--)
            {
                var m = Parse(d.marches[i], i);
                if (m == null) { d.marches.RemoveAt(i); continue; }
                if (StateOf(m) != State.Back) continue;
                if (m.kind == 0) sum.gold += m.amount; else if (m.kind == 1) sum.iron += m.amount; else sum.food += m.amount;
                d.marches.RemoveAt(i); count++;
            }
            return sum;
        }
        public static int BackCount(SaveData d) { int n = 0; foreach (var m in Marches(d)) if (StateOf(m) == State.Back) n++; return n; }
        /// <summary>En erken dönecek seferin bitiş anı (ms); yoksa 0.</summary>
        public static long NextReturn(SaveData d) { long t = 0; foreach (var m in Marches(d)) if (StateOf(m) != State.Back && (t == 0 || EndOf(m) < t)) t = EndOf(m); return t; }
    }
}
