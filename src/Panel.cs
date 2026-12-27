using System;
using System.Collections.Generic;
using static LagWatch.Lang;

namespace LagWatch
{
    internal abstract partial class Surface
    {
        protected const float MeterH = 27;
        /// <summary>창 둘레의 그림자. 본체에 가려지는 안쪽은 칠하지 않는다.</summary>
        protected void Shadow(float x, float y, float w, float h, float rad, int n, float step, float down, float a)
        {
            float far = step * n + down + 4;
            for (int part = 0; part < 4; part++)
            {
                if (part == 0) C.Clip(x - far, y - far, w + far * 2, far + rad); else if (part == 1) C.Clip(x - far, y + h - rad, w + far * 2, far + rad); else C.Clip(part == 2 ? x - far : x + w - rad, y + rad, far + rad, h - rad * 2);
                for (int i = 0; i < n; i++) { float g = 2 + i * step; C.Round(x - g, y - g + down, w + g * 2, h + g * 2 - 4, rad + g, Col.Hex(0, a)); }
                C.Unclip();
            }
        }
        protected List<int> Kinds() { var l = new List<int> { Snap.Cpu, Snap.Ram, Snap.Vm }; if (S.HasGpu) l.Add(Snap.Gpu); if (S.HasDisk) l.Add(Snap.Disk); return l; }
        /// <summary>한 줄: 이름, 막대, 사용률, 자세한 값. 작은 창들이 같이 쓴다.</summary>
        protected void Meter(int m, float x, float cy, float r, string note = null)
        {
            double p = m == Snap.Cpu ? S.CpuPct : m == Snap.Gpu ? S.GpuPct : m == Snap.Disk ? S.DiskPct : S.Used(m) / Math.Max(1, S.Cap(m)) * 100;
            float bl = x + 78, br = r - 142, bw = br - bl; C.Mid(Txt.Title(m), F.Sans(14, 500), x, cy, T.ADim, 0, 74);
            C.Round(bl, cy - 4, bw, 8, 2, T.AWell); float fw = A("mt" + m, (float)Math.Min(1, p / 100) * bw); if (fw > .5f) C.Round(bl, cy - 4, fw, 8, Math.Min(2, fw / 2), T.LvFill(p, T.W[1]));
            if (m == Snap.Ram) RamBar = new R4(bl + C.Ox, cy - 4 + C.Oy, bw, 8);
            C.Mid(p.ToString("0") + "%", F.Din(16), r - 98, cy, T.LvInk(p, T.AFg), 2);
            C.Mid(note ?? (m == Snap.Cpu ? Tx("코어 {0}개", "{0} cores", S.Phys) : m == Snap.Gpu ? "VRAM " + S.VramGb.ToString("0.0") + "GB" : m == Snap.Disk ? Txt.Mb(S.ReadMb + S.WriteMb) + "MB/s" : Txt.Of(S, m)), F.Sans(13, 500), r, cy, T.ADim, 2, 94);
        }
        /// <summary>코어마다 가는 기둥. 올린 코어의 번호(없으면 -1)</summary>
        protected int Cores_(float x, float y, float w, float h)
        {
            int n = Math.Max(1, S.Phys), hit = -1; float gap = n > 16 ? 2 : 4, cw = (w - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                float cx = x + i * (cw + gap); string id = "cap" + i; bool ov = Over(id); if (ov) hit = i; C.Round(cx, y, cw, h, 2, ov ? T.ABtn : T.AWell);
                double v = Math.Min(100, S.Core[i]); float bh = Soft(id, (float)(v / 100 * h), 4); if (bh > .5f) C.Round(cx, y + h - bh, cw, bh, Math.Min(2, bh / 2), T.LvFill(v, T.W[1])); Zone(cx, y, cw + gap, h, id, null);
            }
            return hit;
        }
    }

    /// <summary>트레이를 누르면 나오는 작은 창</summary>
    internal sealed class PanelView : Surface
    {
        public const float Wd = 412, Pad = 44;      // Pad = 그림자가 들어갈 자리
        public int Tab;                             // 0 요약, 1 CPU, 2 램, 3 가상메모리, 4 디스크
        public string Open;
        public int Sub;                             // 1 게임, 2 임시 파일
        int lastSub;
        public float Height = 600, MaxH = 900;
        public Action OpenMain; public Action<string> OpenIn;
        string sure; double sureAt; string toast; double toastAt; volatile string toastNext;
        string lastOpen;

        public PanelView(Doctor d) : base(d) { }

        Cause Bad { get { foreach (var c in D.Causes) if (c.Level == 2) return c; return null; } }
        Cause Done { get { foreach (var c in D.Causes) if (c.Level == -1) return c; return null; } }

        public void Run(string id)
        {
            if (id.StartsWith("open:")) { Open = id.Substring(5); Redraw(); return; }
            if (id == "page:clean") { GoSub(2); return; }
            if (id == "page:round") { if (OpenIn != null) OpenIn("round"); return; }
            if (id.StartsWith("page:")) { if (OpenIn != null) OpenIn(id.Substring(5)); return; }
            if ((id.StartsWith("restart:") || id.StartsWith("end:") || id.StartsWith("after:")) && !(sure == id && Environment.TickCount / 1000.0 - sureAt < 4)) { sure = id; sureAt = Environment.TickCount / 1000.0; Redraw(); return; }
            sure = null;
            Fire(id, PressId, PressR, r => toastNext = r);
        }
        protected override Col FxInk { get { return T.AFg; } }
        protected override Col FxChip { get { return T.AFill; } }
        protected override Col FxChipInk { get { return T.AOn; } }
        string Sure(string id, string label) { return sure == id && Environment.TickCount / 1000.0 - sureAt < 4 ? (En ? "Click again" : id == "tempdel" ? "한 번 더 누르면 삭제" : id == "trimall" ? "한 번 더" : id.StartsWith("end:") ? "한 번 더 누르면 종료" : id.StartsWith("restart:") ? "한 번 더 누르면 재시작" : id.StartsWith("after:") ? "한 번 더 누르면 예약" : "한 번 더 누르면 실행") : label; }

        protected override void Paint(float w, float h)
        {
            if (toastNext != null) { if (toastNext.Length > 0) { toast = toastNext; toastAt = Environment.TickCount / 1000.0; } toastNext = null; }
            C.Clear(new Col(0, 0, 0, 0));
            C.Move(0, 0); RamBar = TempBox = new R4();
            float H = Math.Min(MaxH, A("H", Wanted())); Height = H;
            float top = h - Pad - H;
            Shadow(Pad, top, Wd, H, 12, 12, 3, 12, .024f);
            C.Move(Pad, top);
            var mask = C.ClipRound(0, 0, Wd, H, 12);
            C.Fill(0, 0, Wd, H, T.ABg);
            Zone(0, 0, Wd, H, "panel", null);
            float k = A("pg", Open != null || Sub != 0 ? 1 : 0); if (Sub != 0) lastSub = Sub; else if (Open != null) lastSub = 0;
            if (k < .996f) { C.Move(Pad - Wd * .26f * k, top); if (k > .01f) C.PushOpacity(1 - k); Front(H); if (k > .01f) C.PopClip(IntPtr.Zero); }
            if (k > .004f) { C.Move(Pad + Wd * (1 - k), top); C.Fill(0, 0, Wd, H, T.ABg); if (lastSub == 1) GameSub(H); else if (lastSub == 2) CleanSub(H); else Detail(H); }
            C.Move(Pad, top);
            if (toast != null && !ToastBox(toast, Environment.TickCount / 1000.0 - toastAt, 4, Wd / 2, H - 32, 38, F.Sans(14.5f, 700), T.AFill, T.AOn, LastOk)) toast = null;
            PaintFx(Wd, H);
            C.PopClip(mask); C.RoundLine(0, 0, Wd, H, 12, T.AFg.Fade(T.Dark ? .12f : .1f), 1);
            C.Move(0, 0);
        }

        List<Cause> Listed() { var l = new List<Cause>(); foreach (var c in D.Causes) if (c.Level >= 0 && c.Level < 2 && l.Count < 3) l.Add(c); return l; }

        float Wanted()
        {
            if (Sub == 1) return GameH(); if (Sub == 2) return CleanH();
            if (Open != null) { Grp g; return S.ByKey.TryGetValue(Open, out g) && (Fixer.CanTune(g) || Fixer.CanRestart(g)) ? 448 : 396; }
            bool btn = Bad != null || (Done != null && Done.Acts.Count > 0);
            return 70 + (btn ? 50 : 0) + 48 + Kinds().Count * MeterH + 12 + 40 + (Tab == 0 ? Math.Max(1, Math.Min(3, Listed().Count)) * RowA : 4 * RowB) + 8 + 60;
        }
        const float RowA = 54, RowB = 42;

        void Front(float H)
        {
            var bad = Bad; var done = bad == null ? Done : null; float y = 18, x = 20, r = Wd - 20;
            string h1 = bad != null ? bad.Title : done != null ? done.Short : Tx("문제 없음", "No issues"); var hs = F.Sans(19, 700);
            if (bad != null && C.Measure(h1, hs) > r - x - 44) h1 = bad.Short;
            C.Text(h1, hs, x, y + 18, bad != null ? T.HotInk : T.AFg, 0, r - x - 44);
            string sub = bad != null ? bad.ShortWhy : done != null && !string.IsNullOrEmpty(done.ShortWhy) ? done.ShortWhy : Line();
            C.Text(sub, F.Sans(14, 500), x, y + 38, T.ADim, 0, r - x - 44);
            if (Over("ex")) C.Round(r - 32, y, 32, 32, 6, T.ABtn); float cx = r - 16, cy = y + 16; var ei = Over("ex") ? T.AFg : T.ADim; // 크게 보기
            C.Line(cx + 2, cy - 2, cx + 5.5f, cy - 5.5f, ei, 1.5f); C.Line(cx + 1.5f, cy - 6, cx + 6.5f, cy - 6, ei, 1.5f); C.Line(cx + 6, cy - 6.5f, cx + 6, cy - 1.5f, ei, 1.5f); C.Line(cx - 2, cy + 2, cx - 5.5f, cy + 5.5f, ei, 1.5f); C.Line(cx - 1.5f, cy + 6, cx - 6.5f, cy + 6, ei, 1.5f); C.Line(cx - 6, cy + 6.5f, cx - 6, cy + 1.5f, ei, 1.5f);
            Zone(r - 32, y, 32, 32, "ex", () => { if (OpenMain != null) OpenMain(); });
            y = 70;
            Cause act = bad ?? (done != null && done.Acts.Count > 0 ? done : null);
            if (act != null)
            {
                Act a = act.Acts.Find(z => !z.Id.StartsWith("open:")) ?? (act.Acts.Count > 0 ? act.Acts[0] : null);
                if (a != null) { string op = a.Id; Pill("big", Sure(op, Pre(act, a)), x, y - 2, r - x, 40, 7, bad != null ? T.AFill : T.ABtn, bad != null ? T.AOn : T.AFg, F.Sans(15.5f, 700), () => Run(op)); }
                y += 50;
            }
            int hc = Cores_(x, y, r - x, 36); y += 48;
            foreach (int m in Kinds()) { Meter(m, x, y + MeterH / 2, r, m == Snap.Cpu && hc >= 0 ? Tx("{0}번 코어 {1}%", "Core {0} {1}%", hc + 1, S.Core[hc].ToString("0")) : null); y += MeterH; }
            y += 12;
            string[] t = { Tx("요약", "Summary"), "CPU", Txt.Title(Snap.Ram), Txt.Title(Snap.Vm), Txt.Title(Snap.Disk) }; var ts = F.Sans(14, 600); float sum = 0; foreach (var z in t) sum += C.Measure(z, ts); float pad = (r - x - sum) / t.Length, sx = x;
            C.Round(x, y, r - x, 32, 7, T.AWell);
            for (int i = 0; i < t.Length; i++)
            {
                int n = i; string id = "seg" + i; float sw = C.Measure(t[i], ts) + pad; if (Tab == i) C.Round(A("seg~x", sx) + 2, y + 2, A("seg~w", sw) - 4, 28, 5, T.Dark ? T.AWell.To(T.AFg, .2f) : Col.Hex(0xffffff));
                sx += sw;
            }
            sx = x; for (int i = 0; i < t.Length; i++) { int n = i; string id = "seg" + i; float sw = C.Measure(t[i], ts) + pad; C.Mid(t[i], ts, sx + sw / 2, y + 16, Tab == i || Over(id) ? T.AFg : T.ADim, 1); Zone(sx, y, sw, 32, id, () => { Tab = n; Redraw(); }); sx += sw; }
            y += 40;
            C.Clip(0, y - 2, Wd, Math.Max(1, H - y - 60)); floor = H - 62;
            if (Tab == 0) Rows0(x, y, r); else Rows(Tab - 1, x, y, r, 4);
            C.Unclip();
            // 바로 하기
            string[] an = { busyTrim ? Tx("청소 중", "Cleaning") : Tx("램 청소", "Clean RAM"), Tx("임시 파일", "Temp files"), Tx("게임", "Games") }; float aw = (r - x - 16) / 3, ay = H - 52; C.Fill(0, ay - 9, Wd, 1, T.AWell);
            for (int i = 0; i < 3; i++) { int n = i; Pill("qa" + i, an[i], x + i * (aw + 8), ay, aw, 36, 7, i == 0 ? T.AFill : T.ABtn, i == 0 ? T.AOn : T.AFg, F.Sans(14.5f, 700), () => { if (n == 0) Trim("trim"); else GoSub(n == 1 ? 2 : 1); }); }
        }
        bool busyTrim;
        void Trim(string op) { if (busyTrim) return; busyTrim = true; Redraw(); Fire(op, PressId, PressR, r => { busyTrim = false; toastNext = r; }); }
        void Job(Func<string> f) { System.Threading.ThreadPool.QueueUserWorkItem(o => { string t = null; try { t = f(); } catch (Exception ex) { t = ex.Message; } if (!string.IsNullOrEmpty(t)) toastNext = t; Redraw(); }); }
        void GoSub(int n) { Sub = n; Open = null; if (n == 1) D.Boost.Look(0); if (n == 2 && !D.Temp.Busy) Job(() => { D.Temp.Scan(); return null; }); Redraw(); }

        float Back(string title, Action ex)
        {
            const float x = 20, r = Wd - 20, y = 14; Arrow(x, y); C.Mid(title, F.Sans(18, 700), x + 38, y + 17, T.AFg);
            if (ex != null) { C.Mid(Tx("크게 보기", "Full view"), F.Sans(14, 600), r, y + 17, T.ADim.To(T.AFg, Over("big2") ? 1 : 0), 2); Zone(r - 80, y, 80, 34, "big2", ex); }
            return 64;
        }
        void Arrow(float x, float y)
        {
            if (Over("bk")) C.Round(x - 6, y + 1, 32, 32, 6, T.ABtn); var c = Over("bk") ? T.AFg : T.ADim; C.Line(x + 13, y + 11, x + 7, y + 17, c, 1.8f); C.Line(x + 7, y + 17, x + 13, y + 23, c, 1.8f); Zone(x - 6, y + 1, 32, 32, "bk", () => { Open = null; Sub = 0; Redraw(); });
        }

        // ---- 게임 ----

        float GameH() { float y = 64; foreach (var g in D.Boost.Games) if (g.Installed) y += 28 + g.Knobs.Count * 42 + 8; return y + 2 * 40 + 14 + 38 + 18; }
        void GameSub(float H)
        {
            D.Boost.Look(3000); float x = 20, r = Wd - 20, y = Back(Tx("게임", "Games"), () => { if (OpenIn != null) OpenIn("game"); });
            foreach (var g in D.Boost.Games)
            {
                if (!g.Installed) continue; var l = D.Rounds.Of(g.Exe, 5); C.Mid(g.Label, F.Sans(15.5f, 700), x, y + 12, T.AFg);
                if (l.Count > 0) { var m = Rounds.Mean(l); C.Mid(Tx("{0}fps, 끊김 10분당 {1}", "{0}fps, {1} stutters/10 min", m.Fps.ToString("0"), m.Per10.ToString("0.0")), F.Sans(13.5f, 500), r, y + 12, T.ADim, 2); } y += 28;
                for (int i = 0; i < g.Knobs.Count; i++)
                {
                    var k = g.Knobs[i]; float ox = PickA("pk" + g.Exe + i, k, r, y + 5); C.Mid(k.Label, F.Sans(14, 500), x, y + 21, T.ADim, 0, ox - x - 8); y += 42;
                }
                y += 8;
            }
            Switch("sbg", Tx("게임 중 다른 프로그램 코어 {0}개만", "Other apps get {0} cores in game", Fixer.BgCores(S.Phys)), M.Set.Bg, x, r, y, () => { M.Set.Bg = !M.Set.Bg; M.Set.Save(); Job(() => { D.Fix.Tick(); return null; }); }); y += 40;
            Switch("stg", Tx("게임 시작할 때 램 청소", "Clean RAM at game start"), M.Set.AutoTrimGame, x, r, y, () => { M.Set.AutoTrimGame = !M.Set.AutoTrimGame; M.Set.Save(); }); y += 40 + 14;
            float bw = (r - x - 8) / 2; var st = F.Sans(14.5f, 700); Pill("gno", Sure("gno", Tx("되돌리기", "Revert")), x, y, bw, 38, 7, T.ABtn, T.AFg, st, () => { if (Twice("gno")) Job(() => D.ApplyGame(false)); }); Pill("gyes", Sure("gyes", Tx("권장 설정 적용", "Apply recommended")), x + bw + 8, y, bw, 38, 7, T.AFill, T.AOn, st, () => { if (Twice("gyes")) Job(() => D.ApplyGame(true)); });
        }
        /// <summary>두 번 눌러야 하는 것. 첫 번째면 false</summary>
        bool Twice(string id) { if (Sure(id, "") == "") { sure = id; sureAt = Environment.TickCount / 1000.0; Redraw(); return false; } sure = null; return true; }
        float PickA(string id, Knob k, float r, float y)
        {
            var st = F.Sans(14, 600); float tot = 0; var ws = new float[k.Options.Length]; for (int i = 0; i < ws.Length; i++) { ws[i] = C.Measure(k.Options[i], st) + 22; tot += ws[i]; }
            float x = r - tot, x0 = x; C.Round(x, y, tot, 32, 7, T.AWell); var ck = k as ClientKnob; int sel = ck != null && ck.Pending >= 0 ? ck.Pending : k.Now;
            for (int i = 0; i < ws.Length; i++)
            {
                string zid = id + "-" + i; int v = i; bool on = i == sel; if (on) C.Round(x + 2, y + 2, ws[i] - 4, 28, 5, T.Dark ? T.AWell.To(T.AFg, .2f) : Col.Hex(0xffffff)); C.Mid(k.Options[i], st, x + ws[i] / 2, y + 16, on || Over(zid) ? T.AFg : T.ADim, 1);
                if (k.Now >= 0 && k is BootKnob && ((BootKnob)k).NoOrg && v == 0 && k.Now != 0) Zone(x, y, ws[i], 32, zid, () => { if (OpenIn != null) OpenIn("game"); }); // Steam 검사가 필요한 것은 큰 창에서 물어보고
                else if (k.Now >= 0) Zone(x, y, ws[i], 32, zid, () => Job(() => D.Boost.Set(k, v) ?? (k is PrioKnob ? Tx("다음에 켤 때부터 적용", "Applies next launch") : k.Note.Length > 0 ? k.Note : null))); x += ws[i];
            }
            return x0;
        }
        void Switch(string id, string text, bool on, float x, float r, float y, Action flip)
        {
            float k = A("sw" + id, on ? 1 : 0); if (Over(id)) C.Round(x - 8, y + 1, r - x + 16, 38, 6, T.ARow); C.Mid(text, F.Sans(14.5f, 500), x, y + 20, T.AFg, 0, r - x - 48);
            C.Round(r - 36, y + 10, 36, 20, 10, T.ABg.To(T.AFg, .24f).To(T.W[2], k)); C.Circle(r - 26 + 16 * k, y + 20, 7, Col.Hex(0xffffff)); Zone(x - 8, y, r - x + 16, 40, id, () => { flip(); Redraw(); });
        }

        // ---- 임시 파일 ----

        float CleanH() { return 64 + 34 + 48 + D.Temp.Cats.Count * 40 + 12 + 38 + 18; }
        void CleanSub(float H)
        {
            float x = 20, r = Wd - 20, y = Back(Tx("청소", "Clean"), () => { if (OpenIn != null) OpenIn("clean"); });
            Meter(Snap.Ram, x, y + 10, r); y += 34; float bw = (r - x - 8) / 2; var st = F.Sans(14.5f, 700);
            Pill("cr1", busyTrim ? Tx("청소 중", "Cleaning") : Tx("램 청소", "Clean RAM"), x, y, S.Game == null && Cleaner.Elevated ? bw : r - x, 36, 7, T.AFill, T.AOn, st, () => Trim("trim")); if (S.Game == null && Cleaner.Elevated) Pill("cr2", Sure("trimall", Tx("캐시 전체 청소", "Clear cache")), x + bw + 8, y, bw, 36, 7, T.ABtn, T.AFg, st, () => { if (Sure("trimall", "") == "") { sure = "trimall"; sureAt = Environment.TickCount / 1000.0; Redraw(); } else { sure = null; Trim("trimall"); } }); y += 48;
            TempBox = new R4(x + C.Ox, y + C.Oy, r - x, D.Temp.Cats.Count * 40); foreach (var c in D.Temp.Cats) { var cc = c; Switch("ct" + c.Key, c.Label, c.On, x, r, y, () => { sure = null; cc.On = !cc.On; M.Set.TempOff.Remove(cc.Key); M.Set.TempOn.Remove(cc.Key); (cc.On ? M.Set.TempOn : M.Set.TempOff).Add(cc.Key); M.Set.Save(); }); C.Mid(D.Temp.Scanned ? Txt.Gb(c.Deletable / 1073741824.0) : Tx("확인 중", "Checking"), F.Sans(14, 500), r - 50, y + 20, T.ADim, 2); y += 40; }
            y += 12; long n = D.Temp.Scanned ? D.Temp.Total(true) : 0; string lab = D.Temp.Busy ? Tx("확인 중", "Checking") : n == 0 ? Tx("지울 것 없음", "Nothing to delete") : Sure("tempdel", Tx("임시 파일 {0} 삭제", "Delete {0} of temp files", Txt.Gb(n / 1073741824.0)));
            Pill("cd", lab, x, y, r - x, 38, 7, n > 0 ? T.AFill : T.ABtn, n > 0 ? T.AOn : T.ADim, st, () =>
            {
                if (n == 0 || D.Temp.Busy) return; if (Sure("tempdel", "") == "") { sure = "tempdel"; sureAt = Environment.TickCount / 1000.0; Redraw(); return; }
                sure = null; var from = PressR; BusyOn(PressId); Job(() => { var t = D.Temp.Delete(); D.LastTemp = t; D.LastTempAt = DateTime.Now; LastOk = true; Finish(new Outcome { Op = "tempdel", From = from, Gain = t.Bytes / 1073741824.0 }); D.Temp.Scan(); return Tx("{0} 삭제, {1}개", "Deleted {0}, {1} {2}", Txt.Gb(t.Bytes / 1073741824.0), t.Files, Pl(t.Files, "file", "files")) + (t.Failed > 0 ? Tx(" (못 지움 {0}개)", " ({0} skipped)", t.Failed) : ""); });
            });
        }
        /// <summary>단추에 무엇을 하는지 프로그램 이름까지</summary>
        string Pre(Cause c, Act a)
        {
            Grp g; if (!(a.Id.StartsWith("restart:") || a.Id.StartsWith("once:")) || !S.ByKey.TryGetValue(c.Key, out g) || a.Label.StartsWith(g.Label)) return a.Label;
            return g.Label + " " + a.Label;
        }
        string Line()
        {
            if (S.Game == null) return Tx("실행 중인 게임 없음", "No game running");
            string s = Tx("{0} {1}째", "{0} · {1}", S.Game.Label, Fmt.Dur(S.GameSec));
            if (D.FramesOk && D.Fps > 1) s += ", " + D.Fps.ToString("0") + "fps, " + (D.Hitch1m == 0 ? Tx("끊김 없음", "no stutters") : Tx("끊김 {0}번", "{0} {1}", D.Hitch1m, Pl(D.Hitch1m, "stutter", "stutters")));
            return s;
        }

        float floor; // 목록이 보이는 데까지. 가려진 줄은 안 눌린다
        void Row(float x, float y, float w, float h, string id, Action click) { h = Math.Min(h, floor - y); if (h > 0) Zone(x, y, w, h, id, click); }
        void Rows0(float x, float y, float r)
        {
            var l = Listed();
            if (l.Count == 0) { C.Mid(Bad != null ? Tx("다른 항목 없음", "Nothing else") : Tx("손볼 것 없음", "Nothing to fix"), F.Sans(14.5f, 500), x, y + 24, T.ADim); return; }
            for (int i = 0; i < l.Count; i++)
            {
                var c = l[i]; float ry = y + A("q" + c.Key, i * RowA); string id = "q" + i, bid = "qb" + i; Grp g; S.ByKey.TryGetValue(c.Key, out g); string key = c.Key;
                if (Over(id)) C.Round(x - 8, ry + 1, r - x + 16, RowA - 2, 6, T.ARow);
                Row(x - 8, ry, r - x + 16, RowA, id, g == null ? (Action)null : () => { Open = key; Redraw(); });
                Icon(g, c.Key, x, ry + 14, 26, T.AFg);
                float rx = r; var a = c.Acts.Find(z => z.Main);
                if (a != null) { string op = a.Id; string lab = Sure(op, a.Short); var st = F.Sans(14, 700); float bw = C.Measure(lab, st) + 24; rx -= bw; if (ry + 43 <= floor) Pill(bid, lab, rx, ry + 11, bw, 32, 6, T.ABtn, T.AFg, st, () => Run(op)); rx -= 10; }
                C.Text(c.Short, F.Sans(15, 600), x + 37, ry + 24, T.AFg, 0, rx - x - 39); C.Text(c.ShortWhy, F.Sans(13.5f, 500), x + 37, ry + 42, T.ADim, 0, rx - x - 39);
            }
        }

        void Rows(int m, float x, float y, float r, int n)
        {
            var l = new List<Grp>(); double cap = m == Snap.Disk ? 0 : S.Cap(m); if (m == Snap.Disk) { foreach (var g in S.Groups) cap += S.Val(g, m); cap = Math.Max(1, cap); }
            foreach (var g in S.Groups) if (S.Val(g, m) / cap > .004) l.Add(g);
            l.Sort((a, b) => S.Val(b, m).CompareTo(S.Val(a, m))); if (l.Count > n) l.RemoveRange(n, l.Count - n);
            if (l.Count == 0) { C.Mid(Tx("쓰는 프로그램 없음", "No activity"), F.Sans(14.5f, 500), x, y + 24, T.ADim); return; }
            for (int i = 0; i < l.Count; i++)
            {
                var g = l[i]; float ry = y + A("p" + m + g.Key, i * RowB); string id = "p" + i; string key = g.Key; double v = S.Val(g, m); bool hot = Bad != null && Bad.Key == g.Key && Bad.Metric == m;
                if (Over(id)) C.Round(x - 8, ry + 1, r - x + 16, RowB - 2, 6, T.ARow);
                Row(x - 8, ry, r - x + 16, RowB, id, () => { Open = key; Redraw(); });
                Icon(g, g.Key, x, ry + 9, 24, T.AFg);
                string num = m == Snap.Cpu ? v.ToString(v < 9.95 ? "0.0" : "0") + "%" : Txt.Val(m, v); float nw = C.Mid(num, F.Din(16), r, ry + 17, T.AFg, 2), bw = r - x - 35;
                C.Mid(g.Label, F.Sans(15, 600), x + 35, ry + 16, T.AFg, 0, bw - nw - 12); C.Round(x + 35, ry + 30, bw, 3, 1.5f, T.AWell); C.Round(x + 35, ry + 30, Math.Max(3, A("pb" + m + g.Key, (float)Math.Min(1, v / cap) * bw)), 3, 1.5f, hot ? T.Hot : T.W[1]);
            }
        }

        readonly float[] sv = new float[181]; P2[] pts = new P2[181];
        void Detail(float H)
        {
            string key = Open ?? lastOpen; if (key == null) return; lastOpen = key;
            Grp g; if (!S.ByKey.TryGetValue(key, out g)) { if (Open != null) { Open = null; Redraw(); } return; }
            float x = 20, r = Wd - 20, y = 14;
            Arrow(x, y); Icon(g, g.Key, x + 36, y + 3, 28, T.AFg); C.Mid(g.Label, F.Sans(18, 700), x + 74, y + 17, T.AFg, 0, r - x - 74 - (g.Hung ? 76 : 0)); if (g.Hung) C.Mid(Tx("응답 없음", "Not responding"), F.Sans(13.5f, 600), r, y + 17, T.HotInk, 2); y = 60;
            bool hot = Bad != null && Bad.Key == g.Key && Bad.Metric == Snap.Vm;
            for (int m = 0; m < 4; m++)
            {
                double v = S.Val(g, m); C.Fill(x, y, r - x, 1, T.AWell); C.Mid(Txt.Title(m), F.Sans(14, 500), x, y + 16, T.ADim);
                C.Mid(m == Snap.Cpu ? v.ToString(v < 9.95 ? "0.0" : "0") + "%" : Txt.Val(m, v), F.Din(16), r, y + 16, hot && m == Snap.Vm ? T.HotInk : T.AFg, 2); y += 31;
            }
            C.Fill(x, y, r - x, 1, T.AWell); y += 16;
            int minute = S.Epoch / 60 - 1; lock (M.Sync) Series.Commit(g, minute - 180, minute, sv); Series.Bridge(sv, 181, 3); float mx = 1, first = -1; foreach (float v in sv) { if (v > mx) mx = v; if (first < 0 && v > 0) first = v; }
            double cur = g.Commit / 1048576.0; C.Mid(Tx("가상메모리 3시간", "Commit, 3h"), F.Sans(14, 600), x, y + 4, T.AFg);
            C.Mid(first < 0 || Math.Abs(cur - first) < 30 ? Tx("변화 없음", "No change") : Fmt.Delta(cur - first), F.Sans(14, 600), r, y + 4, hot ? T.HotInk : T.ADim, 2); y += 20;
            const float gh = 72; float gw = r - x; int a0 = 0; while (a0 < 181 && sv[a0] < 0) a0++; int n = 181 - a0;
            if (n > 3) { for (int i = 0; i < n; i++) pts[i] = new P2(x + (a0 + i) / 180f * gw, y + gh - Math.Max(0, sv[a0 + i]) / (mx * 1.12f) * gh); var c = hot ? T.Hot : T.W[1]; C.Area(pts, n, null, y + gh, c.Fade(.2f)); C.Path(pts, n, c, 1.6f, true); }
            C.Fill(x, y + gh, gw, 1, T.AFg.Fade(.2f)); y += gh + 13; C.Mid(History.Local((minute - 180) * 60.0).ToString("HH:mm"), F.Sans(13, 500), x, y, T.ADim); C.Mid(Tx("지금", "Now"), F.Sans(13, 500), r, y, T.ADim, 2);
            float by = H - 18; const float bh = 38; var st = F.Sans(14.5f, 700);
            bool tune = Fixer.CanTune(g), re = Fixer.CanRestart(g), end = Fixer.CanEnd(g); string kk = key;
            if (re || end)
            {
                by -= bh; float bw = re && end ? (r - x - 8) / 2 : r - x, bx = x;
                if (end) { Pill("de", Sure("end:" + kk, Tx("종료", "Close")), bx, by, bw, bh, 7, T.ABtn, T.AFg, st, () => Run("end:" + kk)); bx += bw + 8; }
                if (re) { bool game = S.Game != null, bk = D.Booked(kk); string op = game ? (bk ? "unbook:" : "after:") + kk : "restart:" + kk; Pill("dr", Sure(op, game ? (bk ? Tx("예약 취소", "Cancel restart") : Tx("게임 후 재시작", "Restart after game")) : Tx("재시작", "Restart")), bx, by, bw, bh, 7, T.AFill, T.AOn, st, () => Run(op)); }
                by -= 8;
            }
            if (tune)
            {
                var rule = D.Fix.Find(kk); bool on = rule != null && rule.Any; by -= bh;
                Pill("dl", on ? Tx("제한 해제 ({0})", "Remove limit ({0})", rule.Text(S.Phys)) : Tx("게임할 때 코어 2개로 제한", "Limit to 2 cores in game"), x, by, r - x, bh, 7, T.ABtn, T.AFg, st, () => Run((on ? "undo:" : "always:") + kk));
            }
            else if (!re && !end) C.Mid(MainView.WhyNot(g), F.Sans(14, 500), x, by - 10, T.ADim, 0, r - x);
        }

    }

    /// <summary>트레이 아이콘에 마우스를 올리면 뜨는 것. 작은 창에서 결론, 코어, 메모리만.</summary>
    internal sealed class MiniView : Surface
    {
        public const float Wd = 340, Ht = 252, Pad = 30;
        public MiniView(Doctor d) : base(d) { }
        protected override void Paint(float w, float h)
        {
            C.Clear(new Col(0, 0, 0, 0)); var kinds = Kinds(); float less = (5 - kinds.Count) * MeterH, H = Ht - less; // 그래픽 카드가 없으면 그만큼 짧게
            C.Move(Pad, Pad + less);
            Shadow(0, 0, Wd, H, 10, 9, 2.5f, 7, .028f);
            C.Round(0, 0, Wd, H, 10, T.ABg); C.RoundLine(0, 0, Wd, H, 10, T.AFg.Fade(T.Dark ? .12f : .1f), 1);
            Cause bad = null, done = null; foreach (var c in D.Causes) { if (c.Level == 2 && bad == null) bad = c; if (c.Level == -1 && done == null) done = c; }
            float x = 16, r = Wd - 16;
            C.Text(bad != null ? bad.Short : done != null ? done.Short : Tx("문제 없음", "No issues"), F.Sans(16.5f, 700), x, 31, bad != null ? T.HotInk : T.AFg, 0, r - x);
            string sub = bad != null ? bad.ShortWhy : done != null && !string.IsNullOrEmpty(done.ShortWhy) ? done.ShortWhy : S.Game == null ? Tx("실행 중인 게임 없음", "No game running") : Tx("{0} {1}째", "{0} · {1}", S.Game.Label, Fmt.Dur(S.GameSec)) + (D.FramesOk && D.Fps > 1 ? ", " + D.Fps.ToString("0") + "fps" : "");
            C.Text(sub, F.Sans(13.5f, 500), x, 50, T.ADim, 0, r - x);
            Cores_(x, 66, r - x, 30); float y = 105; foreach (int m in kinds) { Meter(m, x, y + MeterH / 2, r); y += MeterH; }
            var fm = C.ClipRound(0, 0, Wd, H, 10); if (IsBusy("tray")) { double t = BusyFor; Rocket(Wd / 2 + (float)Math.Sin(t * 57) * .9f, H - 8, 30, .34f + .1f * (float)Math.Sin(t * 31), t, T.AFg, T.AHot, T.W[1]); Animating = true; }
            PaintFx(Wd, H); C.PopClip(fm);
            C.Move(0, 0);
        }
        protected override Col FxInk { get { return T.AFg; } }
        protected override Col FxChip { get { return T.AFill; } }
        protected override Col FxChipInk { get { return T.AOn; } }
    }
}
