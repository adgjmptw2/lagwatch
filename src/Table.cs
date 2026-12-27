using System;
using System.Collections.Generic;
using static LagWatch.Lang;

namespace LagWatch
{
    /// <summary>프로그램 표. 지금 탭과 프로그램 탭이 같이 쓴다. 숫자는 오른쪽 맞춤, 많이 쓰는 칸만 바탕을 물들인다.</summary>
    internal sealed partial class MainView
    {
        const float RowH = 36; const int Cols = 5, Change = 4;
        sealed class Row { public Grp G; public App A; public string Key, Label; public double[] V = new double[Cols]; public bool Sub, Hung; }

        static string ColName(int i) { return i == Change ? Tx("3시간 변화", "3h change") : Txt.Title(i); }
        static float ColW(float w) { return w < 1040 ? 106 : 118; }
        static float ColR(float w, int n, int i) { return w - Mg - (n - 1 - i) * ColW(w); }
        Row Of(Grp g) { var r = new Row { G = g, Key = g.Key, Label = g.Label, Hung = g.Hung }; for (int m = 0; m < Change; m++) r.V[m] = S.Val(g, m); return r; }
        /// <summary>전체 중 몇 %</summary>
        double Share(Row r, int m) { return m == Snap.Cpu ? r.V[0] : m == Snap.Ram ? r.V[1] / Math.Max(.1, S.RamGb) * 100 : m == Snap.Vm ? r.V[2] / Math.Max(.1, S.VmGb) * 100 : 0; }

        /// <summary>칸 이름. total 이면 그 위에 전체 사용률</summary>
        void Heads(float w, float y, int n, int sel, bool total, string pre, Action<int> pick)
        {
            float hh = total ? 46 : 28; var st = F.Sans(13.5f, 600);
            for (int i = 0; i < n; i++)
            {
                float r = ColR(w, n, i) - 10; string id = pre + i; int k = i; bool on = sel == i, ov = Over(id);
                if (total && i != Change) { double p = Pct(i); C.Mid(p.ToString("0") + "%", F.Din(18), r, y + 13, T.LvInk(p, T.Fg), 2); }
                string s = ColName(i); float tw = C.Mid(s, st, r, y + hh - 14, T.Fg.Fade(on || ov ? 1 : .6f), 2);
                if (on) { float ax = r - tw - 10, ay = y + hh - 14; C.Line(ax, ay - 4, ax, ay + 4, T.Fg, 1.4f); C.Line(ax - 3.5f, ay + 1, ax, ay + 4.5f, T.Fg, 1.4f); C.Line(ax + 3.5f, ay + 1, ax, ay + 4.5f, T.Fg, 1.4f); }
                Zone(r - ColW(w) + 14, y, ColW(w) - 4, hh, id, () => pick(k));
            }
            C.Fill(Mg, y + hh, w - Mg * 2, 1, Sep);
        }

        /// <summary>줄 하나. 이름이 끝나는 x 를 돌려준다.</summary>
        float Line(Row r, float w, float y, int n, int sel, bool over, float x)
        {
            float cy = y + RowH / 2, isz = r.Sub ? 18 : 20; if (over) C.Round(Mg - 10, y + 1, w - Mg * 2 + 20, RowH - 2, 6, T.Fg.Fade(.06f));
            if (r.Sub) IconApp(r.A, x, cy - isz / 2, isz); else Icon(r.G, r.Key, x, cy - isz / 2, isz, T.Fg);
            float tx = x + isz + 11, room = ColR(w, n, 0) - ColW(w) - tx - 8; string tag = r.Hung ? Tx("응답 없음", "Not responding") : r.Sub ? null : r.G.IsGame ? Tx("게임", "Game") : D.Fix.AppliedCount(r.Key) > 0 ? Tx("제한 중", "Limited") : null; var ts = F.Sans(13, 600); float gw = tag == null ? 0 : C.Measure(tag, ts) + 10;
            tx += C.Mid(r.Label, F.Sans(r.Sub ? 14 : 15, r.Sub ? 500 : 600), tx, cy, T.Fg.Fade(r.Sub ? .82f : 1), 0, room - gw - (r.Sub ? 0 : 44));
            if (tag != null) tx += 10 + C.Mid(tag, ts, tx + 10, cy, r.Hung ? T.HotInk : r.G.IsGame ? T.Sand : T.Fg.Fade(.55f));
            for (int m = 0; m < n; m++)
            {
                float right = ColR(w, n, m); double v = r.V[m], sh = Share(r, m); int lv = Theme.Share(sh); string num, unit = "";
                if (m == Snap.Cpu) { num = v.ToString(v < 9.95 ? "0.0" : "0"); unit = "%"; }
                else if (m == Snap.Disk) { num = v < .05 ? "0" : Txt.Mb(v); unit = "MB/s"; }
                else if (m == Change) { if (Math.Abs(v) < .03) continue; num = (v > 0 ? "+" : "−") + Txt.Num(Math.Abs(v)); unit = Txt.Unit(Math.Abs(v)); }
                else { num = Txt.Num(v); unit = Txt.Unit(v); }
                float heat = m == Snap.Disk ? (float)Math.Min(.2, v / 40 * .2) : m == Change ? 0 : lv > 0 ? .3f : (float)Math.Min(.2, sh / 15 * .2);
                if (heat >= .02f) C.Round(right - ColW(w) + 5, y + 3, ColW(w) - 7, RowH - 6, 4, (lv == 2 ? T.Hot : lv == 1 ? T.Warn : T.W[1]).Fade(heat));
                bool zero = m == Snap.Cpu ? v < .05 : m == Snap.Disk ? v < .05 : m != Change && v < .001; var ink = zero ? T.Fg.Fade(.32f) : lv == 2 ? T.HotInk : lv == 1 ? T.WarnInk : T.Fg.Fade(sel == m ? 1 : .82f);
                float uw = C.Mid(unit, F.Din(13), right - 10, cy + 1, ink.Fade(ink.A * .75f), 2); C.Mid(num, F.Din(17), right - 11 - uw, cy, ink, 2);
            }
            return tx;
        }

        // ---- 마우스를 올려 둔 동안은 줄이 자리를 바꾸지 않는다. 숫자만 바뀐다 ----

        List<string> held; int heldBy = -1; internal List<string> Order { get { return held; } }
        List<Row> Steady(List<Row> rows, int by, float y0, float y1)
        {
            rows.Sort((a, b) => { int c = b.V[by].CompareTo(a.V[by]); return c != 0 ? c : string.CompareOrdinal(a.Key, b.Key); });
            bool hold = held != null && heldBy == by && Open == null && !Asking && My >= y0 && My < y1 && Mx >= 0;
            if (hold)
            {
                var at = new Dictionary<string, int>(held.Count); for (int i = 0; i < held.Count; i++) at[held[i]] = i;
                var old = new List<Row>(); var fresh = new List<Row>(); foreach (var r in rows) (at.ContainsKey(r.Key) ? old : fresh).Add(r); // 새로 켜진 것은 아래에
                old.Sort((a, b) => at[a.Key].CompareTo(at[b.Key])); old.AddRange(fresh); rows = old;
            }
            held = new List<string>(rows.Count); heldBy = by; foreach (var r in rows) held.Add(r.Key);
            return rows;
        }
    }
}
