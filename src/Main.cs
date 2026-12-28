using System;
using System.Collections.Generic;
using static LagWatch.Lang;

namespace LagWatch
{
    /// <summary>큰 창: 지금 · 요약 · 시간별 · 프로그램 · 게임 · 청소</summary>
    internal sealed partial class MainView : Surface
    {
        public const int Now = 0, Sum = 1, Time = 2, Prog = 3, Game = 4, Stream = 5, Clean = 6;
        public static readonly string[] Tabs = { Tx("지금", "Now"), Tx("요약", "Summary"), Tx("시간별", "History"), Tx("프로그램", "Apps"), Tx("게임", "Games"), Tx("방송", "Stream"), Tx("청소", "Clean") };
        public int Page;
        public bool Cores;
        public string Open;                 // 오른쪽에 연 프로그램
        string toast; double toastAt;
        public Action Min, Max, Close, PageChanged, Small;
        public Action<string, string, Action> Confirm;

        public MainView(Doctor d) : base(d) { }

        Cause Bad { get { foreach (var c in D.Causes) if (c.Level == 2) return c; return null; } }

        public void Go(int page)
        {
            Page = page; Open = null; look = null; scroll = 0; solo = null; scrub = -1;
            if (PageChanged != null) PageChanged();
            Redraw();
        }
        public void Toast(string s) { if (string.IsNullOrEmpty(s)) return; toast = s; toastAt = Environment.TickCount / 1000.0; Redraw(); }

        /// <summary>원인에 붙은 단추</summary>
        public void Run(string id)
        {
            if (id.StartsWith("open:")) { Open = id.Substring(5); Redraw(); return; }
            if (id == "page:round") { Go(Game); lock (D.Rounds.Items) look = D.Rounds.Items.Count > 0 ? D.Rounds.Items[D.Rounds.Items.Count - 1] : null; return; }
            if (id.StartsWith("page:")) { Go(id == "page:clean" ? Clean : id == "page:game" ? Game : id == "page:stream" ? Stream : Sum); return; }
            if (id.StartsWith("restart:") || id.StartsWith("end:") || id.StartsWith("after:"))
            {
                string key = id.Substring(id.IndexOf(':') + 1); Grp g; S.ByKey.TryGetValue(key, out g);
                if (g == null) return;
                Ask(id[0] == 'r' ? Tx("{0} 재시작", "Restart {0}", g.Label) : id[0] == 'a' ? Tx("{0} 게임 후 재시작", "Restart {0} after game", g.Label) : Tx("{0} 종료", "Close {0}", g.Label), Tx("프로세스 {0}개를 종료합니다. 저장하지 않은 내용은 사라집니다.", "This closes {0} {1}. Unsaved work will be lost.", g.Count, Pl(g.Count, "process", "processes")), () => Back(id));
                return;
            }
            Back(id);
        }
        void Ask(string title, string text, Action ok) { var id = PressId; var r = PressR; if (Confirm != null) Confirm(title, text, () => { PressId = id; PressR = r; ok(); }); else ok(); } // 움직임은 처음 누른 단추에서
        void Back(string id)
        {
            Fire(id, PressId, PressR, r => toastNext = r);
        }
        volatile string toastNext;

        // 화면 공통 자리: 좌우 여백, 탭 줄, 맨 아래 줄
        public const float Mg = 32, Top = 46, Foot = 30;

        protected override void Paint(float w, float h)
        {
            if (toastNext != null) { Toast(toastNext); toastNext = null; }
            var bad = Bad; RamBar = TempBox = new R4();
            C.Clear(T.Bg);
            switch (Page)
            {
                case Now: PaintNow(w, h, bad); break;
                case Sum: PaintSum(w, h, bad); break;
                case Time: PaintTime(w, h); break;
                case Prog: PaintProg(w, h); break;
                case Game: PaintGame(w, h); break;
                case Stream: PaintStream(w, h); break;
                default: PaintClean(w, h); break;
            }
            Head(w);
            PaintSheet(w, h);
            PaintAsk(w, h);
            PaintToast(w, h);
            PaintFx(w, h);
            Caption(w);
        }

        bool Shown(int i) { return i != Stream || Page == Stream || StreamTab; } // 방송은 OBS를 쓰는 PC에서만
        /// <summary>보이는 탭 중 n번째(0부터). 없으면 -1</summary>
        public int TabAt(int n) { for (int i = 0; i < Tabs.Length; i++) if (Shown(i) && n-- == 0) return i; return -1; }
        /// <summary>다음 탭, 이전 탭. 끝에서는 처음으로</summary>
        public void Step(int by) { int i = Page; do i = (i + by + Tabs.Length) % Tabs.Length; while (!Shown(i)); Go(i); }

        void Head(float w)
        {
            float x = Mg;
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (!Shown(i)) continue;
                string id = "tab" + i; int n = i; bool on = Page == i;
                var st = F.Sans(15.5f, on ? 700 : 600); float tw = C.Measure(Tabs[i], st);
                C.Mid(Tabs[i], st, x, Top / 2, T.Fg.Fade(on ? 1 : Over(id) ? .9f : .6f));
                if (on) C.Fill(A("tab~x", x), Top - 2, A("tab~w", tw), 2, T.Fg);
                Zone(x - 11, 0, tw + 22, Top, id, () => Go(n));
                x += tw + 26;
            }
            C.Fill(0, Top, w, 1, Sep);
        }

        void Caption(float w)
        {
            { // 작은 창으로
                bool ov = Over("capS"); float sx = w - 184; if (ov) C.Fill(sx, 0, 46, 34, T.Fg.Fade(.12f)); var sc = T.Fg.Fade(.7f);
                C.Line(sx + 17.5f, 11.5f, sx + 29.5f, 11.5f, sc, 1); C.Line(sx + 17.5f, 11.5f, sx + 17.5f, 22.5f, sc, 1); C.Line(sx + 17.5f, 22.5f, sx + 29.5f, 22.5f, sc, 1); C.Line(sx + 29.5f, 11.5f, sx + 29.5f, 22.5f, sc, 1); C.Fill(sx + 23.5f, 17, 5, 4.5f, sc);
                Zone(sx, 0, 46, 34, "capS", () => { if (Small != null) Small(); });
                if (ov) { var st = F.Sans(13.5f, 600); float tw = C.Measure(Tx("작은 창으로", "Compact view"), st) + 20; C.Round(sx + 23 - tw / 2, 40, tw, 28, 6, T.Btn); C.Mid(Tx("작은 창으로", "Compact view"), st, sx + 23, 54, T.Bfg, 1); }
            }
            float[] m = { w - 138, w - 92, w - 46 }; Action[] act = { Min, Max, Close };
            for (int i = 0; i < 3; i++)
            {
                string id = "cap" + i; bool ov = Over(id);
                if (ov) C.Fill(m[i], 0, 46, 34, i == 2 ? Col.Hex(0xe81123) : T.Fg.Fade(.12f));
                var c = ov && i == 2 ? Col.Hex(0xffffff) : T.Fg.Fade(.7f); float cx = m[i] + 23, cy = 17;
                if (i == 0) C.Line(cx - 5, cy + .5f, cx + 5, cy + .5f, c, 1);
                else if (i == 1) { C.Line(cx - 5, cy - 5, cx + 5, cy - 5, c, 1); C.Line(cx + 5, cy - 5, cx + 5, cy + 5, c, 1); C.Line(cx + 5, cy + 5, cx - 5, cy + 5, c, 1); C.Line(cx - 5, cy + 5, cx - 5, cy - 5, c, 1); }
                else { C.Line(cx - 5, cy - 5, cx + 5, cy + 5, c, 1); C.Line(cx + 5, cy - 5, cx - 5, cy + 5, c, 1); }
                int k = i; Zone(m[i], 0, 46, 34, id, () => { if (act[k] != null) act[k](); });
            }
        }

        void PaintToast(float w, float h)
        {
            if (toast == null) return;
            if (!ToastBox(toast, Environment.TickCount / 1000.0 - toastAt, 5, w / 2, h - 60, 42, F.Sans(15, 700), T.Btn, T.Bfg, LastOk)) toast = null;
        }

        /// <summary>탭 아래 첫 줄. 오른쪽에 단추가 있으면 그 폭만큼 비운다.</summary>
        float Say(float w, string h1, string sub, float right) { return Say(w, h1, sub, right, T.Fg); }
        float Say(float w, string h1, string sub, float right, Col ink)
        {
            float room = w - Mg * 2 - right, tw = C.Text(h1, F.Sans(24, 700), Mg, 84, ink, 0, room);
            if (!string.IsNullOrEmpty(sub)) C.Text(sub, F.Sans(15, 500), Mg, 108, T.Fg.Fade(.68f), 0, room);
            return tw;
        }

        /// <summary>글 폭에 맞춘 단추. x 는 오른쪽 끝이고, 그 왼쪽에 놓을 다음 단추의 오른쪽 끝을 돌려준다.</summary>
        float Btn(string id, string text, float x, float y, bool main, Action click, float h = 36)
        {
            var st = F.Sans(14.5f, 700); float bw = C.Measure(text, st) + 28;
            Pill(id, text, x - bw, y, bw, h, 7, main ? T.Btn : T.Fg.Fade(.09f), main ? T.Bfg : T.Fg, st, click);
            return x - bw - 8;
        }
        /// <summary>올린 것의 자세한 숫자</summary>
        void Tip(string t, float cx, float y, float w)
        {
            var st = F.Sans(13.5f, 600); float tw = C.Measure(t, st) + 24, px = Math.Max(8, Math.Min(w - tw - 8, cx - tw / 2)); C.Round(px, y, tw, 30, 6, T.Btn); C.Mid(t, st, px + tw / 2, y + 15, T.Bfg, 1);
        }
        /// <summary>맨 아래 줄. 작업 관리자처럼 전체 개수만</summary>
        void Status(float w, float h)
        {
            C.Fill(0, h - Foot, w, 1, Sep); var st = F.Sans(13, 500); var ink = T.Fg.Fade(.55f); float x = Mg, y = h - Foot / 2;
            foreach (var s in new[] { Tx("프로그램 ", "Apps ") + Txt.N(S.Programs), Tx("프로세스 ", "Processes ") + Txt.N(S.Processes), Tx("스레드 ", "Threads ") + Txt.N(S.Threads), Tx("핸들 ", "Handles ") + Txt.N(S.Handles) }) x += C.Mid(s, st, x, y, ink) + 22;
            if (S.Ghz > 0) C.Mid(Tx("CPU 클럭 ", "CPU clock ") + Fmt.Ghz(S.Ghz), st, w - Mg, y, ink, 2);
        }

        string GameLine()
        {
            if (S.Game == null) return Tx("실행 중인 게임 없음", "No game running");
            string s = Tx("{0} {1}째", "{0} · {1}", S.Game.Label, Fmt.Dur(S.GameSec));
            if (D.FramesOk && D.Fps > 1) s += ", " + D.Fps.ToString("0") + "fps, " + (D.Hitch1m == 0 ? Tx("끊김 없음", "no stutters") : Tx("최근 1분 끊김 {0}번", "{0} {1} in last min", D.Hitch1m, Pl(D.Hitch1m, "stutter", "stutters")));
            else if (S.Wait > 0.02) s += Tx(", CPU 대기 ", ", CPU wait ") + (S.Wait * 100).ToString("0") + "%";
            return s;
        }

        Cause Done { get { foreach (var c in D.Causes) if (c.Level == -1) return c; return null; } }

        float HeadActs(float w, Cause c)
        {
            float x = w - Mg; var list = new List<Act>(c.Acts); if (list.Count > 2) list.RemoveRange(2, list.Count - 2);
            for (int i = list.Count - 1; i >= 0; i--) { string op = list[i].Id; x = Btn("ha" + i, list[i].Label, x, 68, i == 0 && c.Level == 2, () => Run(op)); }
            return w - Mg - x;
        }

        // ---- 지금 ----

        void PaintNow(float w, float h, Cause bad)
        {
            var done = bad == null ? Done : null; float rs;
            if (bad != null) rs = HeadActs(w, bad);
            else if (done != null && done.Acts.Count > 0) rs = HeadActs(w, done);
            else rs = PaintUps(w);
            if (bad != null) Say(w, bad.Title, bad.Why, rs + 20, T.HotInk);
            else if (done != null) Say(w, done.Title, string.IsNullOrEmpty(done.Why) ? GameLine() : done.Why, rs + 20);
            else Say(w, Tx("문제 없음", "No issues"), GameLine(), rs + 20);
            PaintFlow(w, h, bad);
        }

        float PaintUps(float w)
        {
            var g = D.Growing; if (g.Count == 0) return 0;
            float x = w - Mg; int n = Math.Min(2, g.Count); var ls = F.Sans(14.5f, 600); var vs = F.Din(16);
            for (int i = n - 1; i >= 0; i--)
            {
                var q = g[i]; string t = "+" + Fmt.Mem(q.Last - q.First); float tw = C.Measure(t, vs), nw = C.Measure(q.Label, ls), bw = 18 + 7 + nw + 7 + tw;
                Grp gr; S.ByKey.TryGetValue(q.Key, out gr); string id = "up" + i; string key = q.Key;
                x -= bw; if (Over(id)) C.Round(x - 8, 88, bw + 16, 30, 6, T.Fg.Fade(.07f)); Icon(gr, q.Key, x, 94, 18, T.Fg);
                C.Mid(q.Label, ls, x + 25, 103, T.Fg); C.Mid(t, vs, x + 32 + nw, 103.5f, T.Fg.Fade(.8f));
                Zone(x - 8, 88, bw + 16, 30, id, () => { Open = key; Redraw(); });
                x -= 20;
            }
            float lw = C.Mid(Tx("3시간 가상메모리 증가", "Commit growth, 3h"), F.Sans(13.5f, 500), w - Mg, 77, T.Fg.Fade(.6f), 2);
            return Math.Max(lw, w - Mg - x);
        }

        string Culprit(int m, Cause bad) { return bad != null && (bad.Metric == m || (bad.Metric == Snap.Vm && m == Snap.Ram)) ? bad.Key : null; }
        /// <summary>사용률을 크게, 남은 양은 그 오른쪽에 작게. 큰 글의 폭을 돌려준다.</summary>
        float Usage(int m, float x, float y, float max = 9999)
        {
            var c = T.LvInk(Pct(m), T.Fg); float bw = C.Text(Txt.Pct(S, m), F.Din(42), x, y, c), lx = x + bw + 10; string t = Txt.Left(S, m) + Tx(" 남음", " free"); var st = F.Sans(15, 600);
            if (lx + C.Measure(t, st) <= max) C.Text(t, st, lx, y, T.Fg.Fade(.68f));
            return bw;
        }

        // ---- 코어 기둥 ----

        sealed class CoreMix { public string Key, Label; public Grp G; public double[] V; public double Sum; }
        List<CoreMix> mix; Kern.Report mixOf;

        List<CoreMix> Mix()
        {
            var r = D.Live; if (r == null) return null;
            if (r == mixOf) return mix;
            var map = new Dictionary<string, CoreMix>(); var per = new int[S.Phys]; for (int i = 0; i < S.Lps; i++) per[M.CoreOf[i]]++; // P코어는 스레드 둘, E코어는 하나
            lock (M.Sync)
                foreach (var kv in r.Core)
                {
                    if (kv.Key == 0) continue;
                    Proc q; string k = "win", l = Tx("윈도우", "Windows");
                    if (M.Procs.TryGetValue(kv.Key, out q) && q.App != null) Names.Group(q.App, out k, out l);
                    CoreMix c; if (!map.TryGetValue(k, out c)) { map[k] = c = new CoreMix { Key = k, Label = l, V = new double[S.Phys] }; S.ByKey.TryGetValue(k, out c.G); }
                    for (int i = 0; i < S.Lps && i < 64; i++) { double p = kv.Value[i] / r.Ms * 100 / Math.Max(1, per[M.CoreOf[i]]); c.V[M.CoreOf[i]] += p; c.Sum += kv.Value[i] / r.Ms * 100 * S.Phys / S.Lps; }
                }
            var l2 = new List<CoreMix>(map.Values); l2.Sort((x, y) => y.Sum.CompareTo(x.Sum));
            mix = l2; mixOf = r;
            return l2;
        }

        /// <summary>코어마다 기둥 하나. 색은 그 코어의 사용률로. 올리면 그 코어를 쓴 프로그램.</summary>
        void CoreTubes(float x, float w, float top, float H, float legendY)
        {
            var all = Mix(); int n = S.Phys, hc = -1; float gap = 6, cw = (w - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                float cx = x + i * (cw + gap); double v = Math.Min(100, S.Core[i]); var f = T.LvFill(v, T.W[1]); bool ov = Hover == "cc" + i;
                C.Mid(v.ToString("0") + "%", F.Din(cw > 40 ? 16 : 13), cx + cw / 2, top + 8, T.LvInk(v, T.Fg), 1); float t0 = top + 22, bhh = H - 44;
                C.Round(cx, t0, cw, bhh, 3, T.Fg.Fade(ov ? .11f : .06f)); float bh = Soft("cb" + i, (float)(v / 100 * bhh), 4); if (bh > .5f) C.Round(cx, t0 + bhh - bh, cw, bh, Math.Min(3, bh / 2), f);
                C.Mid((i + 1).ToString(), F.Sans(13, 600), cx + cw / 2, top + H - 9, T.Fg.Fade(.55f), 1);
                Zone(cx, top, cw + gap, H, "cc" + i, null); if (ov) hc = i;
            }
            C.Fill(x, legendY - 22, w, 1, Sep);
            if (all == null) { C.Mid(D.CoresOk ? Tx("측정 중", "Measuring") : Tx("프로그램별 표시는 관리자 권한 필요", "Per-app view needs administrator"), F.Sans(14.5f, 500), x, legendY, T.Fg.Fade(.65f)); return; }
            float lx = x; var ls = F.Sans(14.5f, 600); var vs = F.Din(16);
            foreach (var c in all)
            {
                double pc = c.Sum / Math.Max(1, n); if (pc < .5) break; string val = pc.ToString("0") + "%"; float iw = 18 + 7 + C.Measure(c.Label, ls) + 7 + C.Measure(val, vs); if (lx + iw > x + w) break;
                Icon(c.G, c.Key, lx, legendY - 9, 18, T.Fg); float tx = lx + 25; tx += C.Mid(c.Label, ls, tx, legendY, T.Fg) + 7; C.Mid(val, vs, tx, legendY + .5f, T.Fg.Fade(.7f)); lx += iw + 26;
            }
            if (hc < 0) return;
            var sb = new System.Text.StringBuilder(Tx("{0}번 코어", "Core {0}", hc + 1)); int k = 0;
            foreach (var c in all) { if (c.V[hc] < 1 || k >= 3) continue; sb.Append(k++ == 0 ? "  " : ", ").Append(c.Label).Append(' ').Append(c.V[hc].ToString("0")).Append('%'); }
            Tip(sb.ToString(), x + hc * (cw + gap) + cw / 2, top - 34, x + w + Mg);
        }

        // ---- 요약 ----

        public static string Head(List<Cause> cs)
        {
            int todo = 0, now = 0; foreach (var c in cs) { if (c.Level == 2) now++; else if (c.Fail || c.Level == 1 && c.Acts.Count > 0) todo++; }
            return now > 0 ? Tx("문제 {0}개", "{0} {1}", now, Pl(now, "issue", "issues")) : todo > 0 ? Tx("손볼 것 {0}개", "{0} to check", todo) : Tx("문제 없음", "No issues");
        }
        void PaintSum(float w, float h, Cause bad)
        {
            var cs = D.Causes; string h1 = Head(cs); float rs = 0;
            if (S.Game != null && D.FramesOk && D.Fps > 1)
            {
                float x = w - Mg; string[] n = { D.Hitch1m + Tx("번", ""), D.MaxMs.ToString("0") + "ms", D.Fps.ToString("0") + "fps" }, l = { Tx("최근 1분 끊김", "Stutters, 1 min"), Tx("최대 멈춤", "Max freeze"), Tx("프레임", "Frame rate") };
                for (int i = 0; i < 3; i++) { float bw = Math.Max(C.Text(l[i], F.Sans(13.5f, 500), x, 77, T.Fg.Fade(.6f), 2), C.Text(n[i], F.Sans(24, 700), x, 107, T.Fg, 2)); x -= bw + 30; rs += bw + 30; }
            }
            Say(w, h1, TodayLine(), rs + 20);

            var list = new List<Cause>(cs); if (list.Count > 6) list.RemoveRange(6, list.Count - 6);
            var rules = new List<KeyValuePair<string, string>>(); // 해 둔 것
            lock (M.Sync)
            {
                foreach (var r0 in D.Fix.Rules) rules.Add(new KeyValuePair<string, string>("undo:" + r0.Key, r0.Label + ", " + (r0.Always ? Tx("항상 ", "always: ") : r0.Once ? Tx("이번 게임만 ", "this game: ") : Tx("게임할 때 ", "in game: ")) + r0.Text(S.Phys)));
                foreach (var q in D.Fix.Queue) rules.Add(new KeyValuePair<string, string>("unbook:" + q.Key, q.Label + Tx(", 게임 후 재시작", ", restart after game")));
            }
            float y = 130, sx = Mg, r = w - Mg;
            float room = h - y - 8 - (rules.Count > 0 ? 62 + Math.Min(3, rules.Count) * 42 : 0), rh = list.Count > 0 ? Math.Max(58, Math.Min(66, room / list.Count)) : 0;
            C.Fill(sx, y, r - sx, 1, Sep);
            if (list.Count == 0) { C.Mid(Tx("손볼 것 없음", "Nothing to fix"), F.Sans(15.5f, 500), sx, y + 32, T.Fg.Fade(.6f)); y += 58; }
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i]; float cy = y + rh / 2; Grp g; S.ByKey.TryGetValue(c.Key, out g); string key = c.Key; const float isz = 28;
                if (g != null) { string rid = "si" + i; if (Over(rid)) C.Round(sx - 10, y + 3, r - sx + 20, rh - 5, 6, T.Fg.Fade(.05f)); Zone(sx - 10, y, r - sx + 20, rh, rid, () => { Open = key; Redraw(); }); }
                Icon(g, c.Key, sx, cy - isz / 2, isz, T.Fg);
                float bx = r;
                for (int k = Math.Min(1, c.Acts.Count - 1); k >= 0; k--) { var a = c.Acts[k]; if (a.Id.StartsWith("open:")) continue; string op = a.Id; bx = Btn("sa" + i + "-" + k, a.Label, bx, cy - 17, a.Main && k == 0, () => Run(op), 34); }
                float tx = sx + isz + 14, tw = bx - tx - 12;
                C.Text(c.Title, F.Sans(16, 600), tx, cy - 3, c.Level == 2 || c.Fail ? T.HotInk : T.Fg, 0, tw);
                C.Text(c.Why, F.Sans(14, 500), tx, cy + 17, T.Fg.Fade(.62f), 0, tw);
                y += rh; C.Fill(sx, y, r - sx, 1, Sep);
            }
            if (rules.Count == 0) { PaintRig(y, h, sx, r); return; }
            y += 30; C.Mid(Tx("해 둔 것", "Changes"), F.Sans(14, 600), sx, y, T.Fg.Fade(.6f)); y += 32;
            for (int i = 0; i < rules.Count && y < h - 16; i++)
            {
                string key = rules[i].Key.Substring(rules[i].Key.IndexOf(':') + 1); Grp g; S.ByKey.TryGetValue(key, out g); string op = rules[i].Key;
                Icon(g, key, sx, y - 10, 20, T.Fg); float bx = Btn("rule" + i, Tx("취소", "Remove"), r, y - 15, false, () => Back(op), 30); C.Mid(rules[i].Value, F.Sans(15, 500), sx + 30, y, T.Fg, 0, bx - sx - 44);
                y += 42;
            }
            PaintRig(y - 21, h, sx, r);
        }

        /// <summary>이 PC의 램과 모니터. 자리가 모자라면 통째로 그리지 않는다.</summary>
        void PaintRig(float y, float h, float sx, float r)
        {
            var ram = D.Ram; var hz = D.Screen; string a = Rig.Line(ram), b = Rig.Line(hz); int n = (a != null ? 1 : 0) + (b != null ? 1 : 0); if (n == 0 || y + 60 + n * 30 > h) return;
            string na = Tx("램", "RAM"), nb = Tx("모니터", "Display"); var st = F.Sans(14.5f, 500); float tx = sx + Math.Max(C.Measure(na, st), C.Measure(nb, st)) + 16;
            C.Mid(Tx("이 PC", "This PC"), F.Sans(14, 600), sx, y + 30, T.Fg.Fade(.6f)); y += 62;
            if (a != null) { RigRow("ram", na, a, ram.Low && M.Set.HideRam == ram.Sig, sx, tx, r, y); y += 30; }
            if (b != null) RigRow("hz", nb, b, hz.Low && M.Set.HideHz == hz.Sig, sx, tx, r, y);
        }
        void RigRow(string kind, string name, string text, bool hidden, float sx, float tx, float r, float y)
        {
            float bx = hidden ? Btn("rig-" + kind, Tx("다시 알리기", "Show again"), r, y - 13, false, () => Back("show:" + kind), 26) : r;
            var st = F.Sans(14.5f, 500); C.Mid(name, st, sx, y, T.Fg.Fade(.62f)); C.Mid(text, st, tx, y, T.Fg, 0, bx - tx - 12);
        }

        string TodayLine()
        {
            int n = 0; double min = 0; var t0 = DateTime.Now.Date; if (DateTime.Now.Hour < 6) t0 = t0.AddHours(-12);
            string game = null;
            lock (M.Sync) foreach (var e in M.Log.Items) if (e.Kind == Kind.Game && e.Start >= t0) { n++; min += GameMinutes(e.Text); if (game == null) { int sp = e.Text.LastIndexOf(" ·"); game = e.Text; } }
            if (S.Game != null) { n++; min += S.GameSec / 60; }
            return n == 0 ? Tx("오늘 게임 없음", "No games today") : Tx("오늘 게임 {0}판, {1}", "Today: {0} {2}, {1}", n, Fmt.Dur(min * 60), Pl(n, "match", "matches"));
        }
        /// <summary>"… 22분 · …", "… 1시간 4분 · …" 에서 분</summary>
        public static int GameMinutes(string text)
        {
            int dot = text.IndexOf(" ·"); return Sys.Minutes(dot > 0 ? text.Substring(0, dot) : text);
        }
    }
}
