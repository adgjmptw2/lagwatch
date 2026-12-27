using System;
using System.Collections.Generic;
using static LagWatch.Lang;

namespace LagWatch
{
    /// <summary>지금 탭. 위에 자원마다 한 칸(누르면 그 순서로), 아래에 많이 쓰는 프로그램 표.</summary>
    internal sealed partial class MainView
    {
        sealed class Item { public string Key, Label; public Grp G; public double V; public bool Game, Bad; }
        public int By = -1;                                 // 표를 어느 자원 순서로 볼지. -1 이면 처음 그릴 때 고른다
        readonly float[] px = new float[Recent.N], py = new float[Recent.N]; readonly P2[] line = new P2[Recent.N];

        /// <summary>그 자원을 쓰는 순서: 게임, 많이 쓰는 것, 윈도우, 기타. 디스크는 지금 오가는 양을 전체로 본다.</summary>
        List<Item> Items(int m, Cause bad, out double cap)
        {
            string cul = Culprit(m, bad); double used = 0, sum = 0; if (m == Snap.Disk) { foreach (var g in S.Groups) used += S.Val(g, m); cap = Math.Max(1, used); } else { cap = S.Cap(m); used = S.Used(m); }
            Grp win = null; var l = new List<Grp>();
            foreach (var g in S.Groups) { if (g.Key == "win") { win = g; continue; } if (g == S.Game) continue; if (S.Val(g, m) / cap >= .015 || g.Key == cul) l.Add(g); }
            l.Sort((a, b) => S.Val(b, m).CompareTo(S.Val(a, m)));
            var r = new List<Item>(); if (S.Game != null) r.Add(new Item { Key = S.Game.Key, Label = S.Game.Label, G = S.Game, V = S.Val(S.Game, m), Game = true });
            for (int i = 0; i < l.Count; i++) if (i < 8 || l[i].Key == cul) r.Add(new Item { Key = l[i].Key, Label = l[i].Label, G = l[i], V = S.Val(l[i], m), Bad = l[i].Key == cul });
            if (win != null && S.Val(win, m) / cap >= .015) r.Add(new Item { Key = "win", Label = Tx("윈도우", "Windows"), G = win, V = S.Val(win, m) });
            foreach (var x in r) sum += x.V;
            if (sum > used && sum > 0) { foreach (var x in r) x.V *= used / sum; sum = used; } // 공유 메모리를 겹쳐 센 만큼
            r.Add(new Item { Key = "*rest", Label = Tx("기타", "Other"), V = Math.Max(0, used - sum) });
            return r;
        }

        void PaintFlow(float w, float h, Cause bad)
        {
            if (By < 0) By = bad != null && bad.Metric >= 0 && bad.Metric <= Snap.Disk ? bad.Metric : Snap.Cpu;
            const float top = 128, bh = 124; Band(Mg, top, w - Mg * 2, bh);
            float y = top + bh + 18, end = h - Foot;
            if (Cores && By == Snap.Cpu) CoreTubes(Mg, w - Mg * 2, y, Math.Min(300, end - y - 62), Math.Min(y + 300, end - 62) + 40);
            else { Share(By, Mg, y, w - Mg * 2, 10, bad); TopRows(w, y + 20, end); }
            Status(w, h);
        }

        // ---- 자원 칸 ----

        void Band(float x, float y, float w, float h)
        {
            var kinds = new List<int> { Snap.Cpu, Snap.Ram, Snap.Vm }; if (S.HasGpu) kinds.Add(Snap.Gpu); if (S.HasDisk) kinds.Add(Snap.Disk);
            float cw = w / kinds.Count; double now; lock (M.Sync) now = M.Now;
            C.Round(x, y, w, h, 7, T.Card);
            for (int i = 0; i < kinds.Count; i++)
            {
                int m = kinds[i]; float cx = x + i * cw, tx = cx + 16; double pct = Pct(m); string id = "bd" + m; bool can = m != Snap.Gpu, on = By == m;
                if (can && (on || Over(id))) { C.Clip(cx, y, cw, h); C.Round(i == 0 ? cx : cx - 20, y, cw + (i == 0 || i == kinds.Count - 1 ? 20 : 40), h, 7, T.Fg.Fade(on ? .07f : .035f)); C.Unclip(); } // 양 끝 칸만 바깥 모서리가 둥글게
                if (i > 0) C.Fill(cx, y, 1, h, Sep);
                // 최근 2분
                int n; lock (M.Sync) n = M.Recent.Copy(m == Snap.Disk ? 4 : m == Snap.Gpu ? 3 : m, now, px, py); float floor = y + h - 12, gw = cw - 32;
                for (int k = 0; k < n; k++) line[k] = new P2(tx + px[k] * gw, floor - Math.Min(100, py[k]) / 100 * 22);
                var ink = T.LvFill(pct, T.W[1]); if (n > 1) { C.Area(line, n, null, floor, ink.Fade(.16f)); C.Path(line, n, ink.Fade(.9f), 1.4f, false); } C.Fill(tx, floor, gw, 1, Sep);
                string name = Txt.Title(m), sub = m == Snap.Cpu ? Tx("코어 {0}개", "{0} cores", S.Phys) : m == Snap.Gpu ? (S.VramAll > 0 ? Tx("그래픽 메모리 ", "VRAM ") + S.VramGb.ToString("0.0") + " / " + S.VramAll.ToString("0") + "GB" : "") : m == Snap.Disk ? Tx("읽기 {0}, 쓰기 {1}MB/s", "R {0}, W {1} MB/s", Txt.Mb(S.ReadMb), Txt.Mb(S.WriteMb)) : Txt.Of(S, m);
                if (can) Zone(cx, y, cw, h, id, () => { By = m; held = null; if (PageChanged != null) PageChanged(); Redraw(); });
                float nw = C.Mid(name, F.Sans(14, 600), tx, y + 20, T.Fg.Fade(on ? 1 : .72f));
                if (m == Snap.Disk && S.DiskName.Length > 0) C.Mid(S.DiskName, F.Sans(13, 500), tx + nw + 7, y + 20, T.Fg.Fade(.5f), 0, cw - nw - 34);
                if (m == Snap.Cpu)
                {
                    string t = Cores ? Tx("프로그램별", "By app") : Tx("코어별", "By core"); var st = F.Sans(13, 600); float tw = C.Mid(t, st, cx + cw - 14, y + 20, T.Fg.Fade(Over("core") ? 1 : .55f), 2);
                    Zone(cx + cw - tw - 24, y + 4, tw + 20, 32, "core", () => { Cores = !Cores || By != Snap.Cpu; By = Snap.Cpu; if (PageChanged != null) PageChanged(); Redraw(); });
                }
                C.Text(pct.ToString("0") + "%", F.Din(32), tx, y + 60, T.LvInk(pct, T.Fg));
                C.Text(sub, F.Sans(13, 500), tx, y + 80, T.Fg.Fade(.62f), 0, cw - 24);
                if (m == Snap.Ram) RamBar = new R4(tx + C.Ox, floor - 22 + C.Oy, gw, 22);
            }
            C.RoundLine(x, y, w, h, 7, Sep, 1);
        }

        /// <summary>막대 하나를 쓰는 프로그램 몫대로 나눈다. 표의 줄과 서로 짚어 준다.</summary>
        void Share(int m, float x0, float y, float bw, float bh, Cause bad)
        {
            double cap; var list = Items(m, bad, out cap); string hov = Hover == null ? null : Hover.StartsWith("fl") || Hover.StartsWith("nr") ? Hover.Substring(2) : null; if (hov != null && !list.Exists(z => z.Key == hov)) hov = null;
            var fill = m == Snap.Disk ? T.W[1] : T.LvFill(Pct(m), T.W[1]); var mask = C.ClipRound(x0, y, bw, bh, 3); C.Fill(x0, y, bw, bh, T.Fg.Fade(.08f)); float x = x0;
            foreach (var it in list)
            {
                float sw = Math.Max(0, Soft("fl" + it.Key, (float)(it.V / cap * bw), 4)); if (sw < .5f) continue;
                var c = it.Game ? T.Sand : it.Key == "*rest" || it.Key == "win" ? fill.To(T.Bg, .5f) : fill; if (hov != null && hov != it.Key) c = c.To(T.Bg, .6f);
                C.Fill(x, y, Math.Max(.5f, sw - 1.5f), bh, c); string k = it.Key; Zone(x, y - 5, Math.Max(3, sw), bh + 10, "fl" + k, () => Pick(m, k)); x += sw;
            }
            C.PopClip(mask);
        }
        void Pick(int m, string key) { if (key == "*rest" || key == "win") { sort = m; openWin = key == "win"; Go(Prog); } else { Open = key; Redraw(); } }

        /// <summary>많이 쓰는 것부터 들어가는 만큼만</summary>
        void TopRows(float w, float y, float end)
        {
            Heads(w, y, Cols - 1, By, false, "nc", k => { By = k; held = null; Redraw(); }); y += 30; int fit = Math.Max(1, (int)((end - y - 4) / RowH));
            var rows = new List<Row>(); foreach (var g in S.Groups) { var r = Of(g); if (r.V[0] >= .05 || r.V[1] >= .02 || r.V[2] >= .02 || r.V[3] >= .05) rows.Add(r); }
            rows = Steady(rows, By, y, y + fit * RowH);
            for (int i = 0; i < rows.Count && i < fit; i++)
            {
                var r = rows[i]; string id = "nr" + r.Key; string k = r.Key; Line(r, w, y + i * RowH, Cols - 1, By, Over(id) || Hover == "fl" + r.Key, Mg);
                Zone(Mg - 10, y + i * RowH, w - Mg * 2 + 20, RowH, id, () => Pick(By, k));
            }
        }
    }
}
