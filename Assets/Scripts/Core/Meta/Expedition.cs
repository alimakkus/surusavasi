using System;
using System.Collections.Generic;

namespace SuruSavasi.Core.Meta
{
    /// <summary>Kaynak seferleri: haritada her gün yenilenen altın/demir/yiyecek madenleri. Askerler madene yürür (mesafeye göre),
    /// toplar (seviyeye göre), geri döner; dönünce kaynak toplanır. Aynı anda en çok 1–4 sefer (bölüm ilerledikçe artar).
    /// İttifak toprağındaki madenler %20 daha hızlı toplanır. Sefer geri çağrılırsa o ana kadar toplanan kadarıyla döner.</summary>
    public static class Expedition
    {
        public const int PerZone = 4, SecPerTile = 15, MinTravel = 30, MaxTravel = 1800;
        public static readonly string[] KindNames = { "Altın", "Demir", "Yiyecek" };
        public static readonly string[] KindColors = { "#ffd23f", "#b0bec5", "#8be39d" };
        public static readonly string[] KindIcons = { "◆", "■", "♣" };
        public enum State { Outbound, Gathering, Returning, Back }

        static long Now => WorldMap.Clock();
        public static long Day => Now / 86400000L;

        static int H(int a, int b, int c, int e)
        {
            unchecked
            {
                uint h = 2166136261;
                h = (h ^ (uint)a) * 16777619; h = (h ^ (uint)b) * 16777619; h = (h ^ (uint)c) * 16777619; h = (h ^ (uint)e) * 16777619;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (int)(h & 0x7fffffff);
            }
        }

        public class Node { public int x, y, kind, lvl; public string key; }

        static Node Make(long day, int zx, int zy, int i)
        {
            int x = zx * WorldMap.Zone + H((int)day, zx, zy, i + 200) % WorldMap.Zone, y = zy * WorldMap.Zone + H((int)day, zx, zy, i + 300) % WorldMap.Zone;
            if (!WorldMap.InBounds(x, y)) return null;
            int lvl = Math.Max(1, Math.Min(8, 1 + (WorldMap.ZoneLevel(x, y) - 1) / 4));
            return new Node { x = x, y = y, kind = H((int)day, x, y, 9) % 3, lvl = lvl, key = $"n{day}_{x}_{y}" };
        }

        /// <summary>Bu karede (bugün) maden var mı? Kullanılmış olsa bile döner (zombiler maden karesine konmasın diye).</summary>
        public static bool NodeTile(int x, int y)
        {
            long day = Day; int zx = x / WorldMap.Zone, zy = y / WorldMap.Zone;
            for (int i = 0; i < PerZone; i++) { var n = Make(day, zx, zy, i); if (n != null && n.x == x && n.y == y) return true; }
            return false;
        }

        static void Clean(SaveData d) { string pre = "n" + Day + "_"; d.nodeUsed.RemoveAll(k => !k.StartsWith(pre)); }

        /// <summary>Bir dikdörtgendeki kullanılmamış madenler.</summary>
        public static List<Node> NodesIn(SaveData d, int x0, int y0, int x1, int y1)
        {
            Clean(d);
            var list = new List<Node>(); long day = Day;
            for (int zx = Math.Max(0, x0 / WorldMap.Zone); zx <= Math.Min(WorldMap.Zones - 1, x1 / WorldMap.Zone); zx++)
                for (int zy = Math.Max(0, y0 / WorldMap.Zone); zy <= Math.Min(WorldMap.Zones - 1, y1 / WorldMap.Zone); zy++)
                    for (int i = 0; i < PerZone; i++)
                    {
                        var n = Make(day, zx, zy, i);
                        if (n == null || n.x < x0 || n.x > x1 || n.y < y0 || n.y > y1 || d.nodeUsed.Contains(n.key)) continue;
                        list.Add(n);
                    }
            return list;
        }
        public static Node NodeAt(SaveData d, int x, int y) { foreach (var n in NodesIn(d, x, y, x, y)) return n; return null; }

        // ---------------- Sayılar ----------------
        public static int MaxMarches(SaveData d) => 1 + Math.Min(3, d.unlocked / 25);
        public static int Amount(SaveData d, int lvl) => (int)(600 * lvl * (1 + Math.Min(100, d.unlocked) / 25f));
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

        /// <summary>Sefer gönderir. Hata metni ya da null.</summary>
        public static string Send(SaveData d, Node n)
        {
            if (n == null || d.nodeUsed.Contains(n.key)) return "Bu maden artık yok";
            if (Active(d) >= MaxMarches(d)) return $"Aynı anda en çok {MaxMarches(d)} sefer (bölüm ilerledikçe artar)";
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
