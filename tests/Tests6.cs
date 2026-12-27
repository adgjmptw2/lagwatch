using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace LagWatch
{
    internal static partial class Tests
    {
        // ---- 1.8: 효율 모드, GPU·디스크, 응답 없음, 표 ----

        static bool EcoOn(Process p) { Eco.State s; return Eco.Get(p.Handle, out s) && (s.Control & 1) != 0 && (s.On & 1) != 0; }

        /// <summary>효율 모드를 걸고, 풀고, 갑자기 꺼진 뒤 되돌린다</summary>
        static void EcoReal()
        {
            var r = Fixer.Parse(Fixer.Format(new Rule { Key = "a", Label = "b", Eco = true, Always = true })); Ok(r.Eco && r.Always && r.Any && r.Cores == 0, "효율 모드 저장");
            r = Fixer.Parse(Fixer.Format(new Rule { Key = "a", Label = "b", Eco = true })); Ok(r.Eco && !r.Always, "게임할 때만 효율 모드"); r = Fixer.Parse("k|l|1|2|1"); Ok(r.Always && !r.Eco && r.Cores == 2, "1.7이 적은 규칙"); Ok(!new Rule { Key = "a" }.Any, "아무것도 없음");
            if (!Alone("효율 모드")) return;
            string state = Path.Combine(Tmp, "eco.tsv");
            using (var p = Go("lwchild", 60))
            {
                Eco.State was; if (!Eco.Get(p.Handle, out was)) { Console.WriteLine("  이 윈도우는 효율 모드가 없어 건너뜀"); p.Kill(); return; }
                var m = new Monitor(new Settings(null), new EventLog(null)); Thread.Sleep(300); m.Step(); Thread.Sleep(150); m.Step(); uint pr0 = Pri(p); ulong full = Aff(p); var f = new Fixer(m, state);
                Ok(!EcoOn(p), "처음에는 꺼짐"); f.Set(new Rule { Key = "lwchild", Label = "시험", Eco = true, Always = true }); Ok(EcoOn(p) && Pri(p) == pr0 && Aff(p) == full && f.AppliedCount("lwchild") == 1, "효율 모드만 걸림");
                f.Remove("lwchild"); Eco.State now; Eco.Get(p.Handle, out now); Ok(now.Control == was.Control && now.On == was.On, "원래 값으로 " + now.Control + "," + now.On);
                f.Set(new Rule { Key = "lwchild", Label = "시험", Cores = 2, Prio = 1, Eco = true, Always = true }); Ok(EcoOn(p) && Pri(p) == 0x4000, "같이 걸림"); f.Set(new Rule { Key = "lwchild", Label = "시험", Cores = 2, Prio = 1, Always = true }); Ok(!EcoOn(p) && Pri(p) == 0x4000, "효율 모드만 풀기");
                f.Set(new Rule { Key = "lwchild", Label = "시험", Eco = true, Always = true }); var m2 = new Monitor(new Settings(null), new EventLog(null)); m2.Step(); new Fixer(m2, state); Ok(!EcoOn(p) && !File.Exists(state), "갑자기 꺼진 뒤 되돌림");
                // 스스로 켜 둔 프로그램은 풀어도 켜진 채로
                f.Remove("lwchild"); Eco.Put(p.Handle, Eco.With(was, true)); f.Set(new Rule { Key = "lwchild", Label = "시험", Cores = 2, Eco = true, Always = true }); f.Remove("lwchild"); Ok(EcoOn(p) && Aff(p) == full, "스스로 켜 둔 것은 그대로");
                p.Kill(); p.WaitForExit(2000);
            }
        }

        [DllImport("kernel32.dll")] static extern bool SetPriorityClass(IntPtr h, uint c);
        [DllImport("kernel32.dll")] static extern bool SetProcessAffinityMask(IntPtr h, ulong m);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr a, string n);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr j, int c, long[] d, int n);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);

        /// <summary>제한을 풀면 정확히 처음 값으로. 반만 걸린 것, 물려받은 것, 이번 게임만, 끝내는 중, 바뀐 번호</summary>
        static void LimitsBack()
        {
            if (!Alone("제한 되돌리기")) return;
            string state = Path.Combine(Tmp, "back.tsv"); var set = new Settings(null); set.Games.Add("lwgame"); var m = new Monitor(set, new EventLog(null)); Action step = () => { Thread.Sleep(250); m.Step(); Thread.Sleep(120); m.Step(); }; var f = new Fixer(m, state);
            Func<int, int, bool, Rule> rule = (cores, prio, always) => new Rule { Key = "lwchild", Label = "시험", Cores = cores, Prio = prio, Always = always };
            using (var p = Go("lwchild", 60))
            {
                step(); ulong full = Aff(p), two = Fixer.Mask(m.CoreOf, m.Phys, 2); SetPriorityClass(p.Handle, 0x4000); SetProcessAffinityMask(p.Handle, two);
                f.Set(rule(2, 1, true)); Ok(f.AppliedCount("lwchild") == 1, "이미 낮은 것에도 걸림"); f.Remove("lwchild"); Ok(Pri(p) == 0x4000 && Aff(p) == two && !File.Exists(state), "스스로 정해 둔 우선순위·코어는 그대로 " + Pri(p).ToString("x") + " " + Aff(p).ToString("x"));
                SetPriorityClass(p.Handle, 0x20); SetProcessAffinityMask(p.Handle, full);
                // 이번 게임만 → 늘 걸던 규칙이 살아 있어야 한다
                f.Set(new Rule { Key = "lwchild", Label = "시험", Eco = true, Always = true }); var once = rule(2, 1, false); once.Once = true; f.Set(once); Ok(f.Find("lwchild").Once && set.Rules.Count == 1 && Fixer.Parse(set.Rules[0]).Eco, "이번 게임만 걸어도 저장된 규칙은 그대로");
                f.Remove("lwchild"); var back = f.Find("lwchild"); Ok(back != null && back.Eco && back.Always && EcoOn(p), "되돌리면 원래 규칙으로"); f.Set(once);
                using (var gm = Go("lwgame", 60)) { step(); f.Tick(); Ok(Pri(p) == 0x4000 && Aff(p) == two, "게임 중에는 이번 게임 규칙"); gm.Kill(); gm.WaitForExit(); }
                step(); f.Tick(); back = f.Find("lwchild"); Ok(back != null && back.Eco && !back.Once && EcoOn(p) && Pri(p) == 0x20 && Aff(p) == full, "게임이 끝나면 원래 규칙으로"); f.Remove("lwchild"); Ok(!EcoOn(p) && f.Find("lwchild") == null, "다 풀림");
                // 적을 수 없으면 걸지도 않고, 스스로 바꾼 값도 안 건드린다
                Directory.CreateDirectory(state); File.WriteAllText(Path.Combine(state, "x"), ""); SetPriorityClass(p.Handle, 0x80); f.Set(rule(2, 1, true)); Ok(Pri(p) == 0x80 && Aff(p) == full && f.AppliedCount("lwchild") == 0, "적을 수 없으면 안 걸림 " + Pri(p).ToString("x")); f.Remove("lwchild"); Directory.Delete(state, true); SetPriorityClass(p.Handle, 0x20); Ok(Pri(p) == 0x20, "그대로");
                // 번호가 다른 프로그램으로 바뀐 기록은 건드리지 않는다
                SetPriorityClass(p.Handle, 0x4000); File.WriteAllText(state, p.Id + "\t12345\t" + 0x40 + "\t1\tlwchild\t\nx\ty\n"); new Fixer(new Monitor(new Settings(null), new EventLog(null)), state); Ok(Pri(p) == 0x4000 && Aff(p) == full && !File.Exists(state), "켜진 때가 다르면 되돌리지 않음"); SetPriorityClass(p.Handle, 0x20);
                p.Kill(); p.WaitForExit(2000);
            }
            using (var p = Go("lwchild", 60))
            {
                // 코어를 못 바꾸는 작업 묶음 안(윈도우는 됐다고 답하고 안 바꾼다): 풀면 둘 다 처음 값이어야 한다
                IntPtr j = CreateJobObjectW(IntPtr.Zero, null); var lim = new long[8]; lim[2] = 0x10; lim[6] = 3; Ok(SetInformationJobObject(j, 2, lim, 64) && AssignProcessToJobObject(j, p.Handle), "작업 묶음"); step(); ulong was = Aff(p);
                f.Set(rule(1, 1, true)); Ok(was == 3 && Aff(p) == was, "묶음이 코어를 정함"); f.Remove("lwchild"); Ok(Pri(p) == 0x20 && Aff(p) == was && f.AppliedCount("lwchild") == 0 && !File.Exists(state), "묶음 안에서도 처음 값으로 " + Pri(p).ToString("x") + " " + Aff(p).ToString("x")); p.Kill(); p.WaitForExit(2000); Native.CloseHandle(j);
            }
            using (var p = Process.Start(new ProcessStartInfo(Child("lwchild"), "--nest 60") { UseShellExecute = false, CreateNoWindow = true }))
            {
                // 걸린 부모가 나중에 켠 자식(1.5초 뒤): 물려받은 값이 아니라 부모의 처음 값으로
                step(); f.Set(rule(2, 1, true)); Ok(Pri(p) == 0x4000, "부모에 걸림"); Thread.Sleep(2200); step(); int kid = 0; lock (m.Sync) foreach (var q in m.Procs.Values) if (q.ParentPid == p.Id && q.Name.StartsWith("lwchild")) kid = q.Pid;
                using (var k = Process.GetProcessById(kid)) { Ok(Pri(k) == 0x4000, "물려받음"); f.Tick(); Ok(f.AppliedCount("lwchild") == 2, "자식도 적어 둠 " + f.AppliedCount("lwchild")); f.Remove("lwchild"); Ok(Pri(k) == 0x20 && Aff(k) == Aff(p) && Pri(p) == 0x20, "자식도 처음 값으로 " + Pri(k).ToString("x")); k.Kill(); k.WaitForExit(2000); }
                // 끝내는 중에 늦게 온 것은 걸지 않는다
                step(); f.Set(rule(2, 1, true)); Ok(Pri(p) == 0x4000, "다시 걸림"); f.RestoreAll(true); Ok(Pri(p) == 0x20 && !File.Exists(state), "끝낼 때 되돌림"); f.Set(rule(1, 2, true)); f.Tick(); Ok(Pri(p) == 0x20 && f.AppliedCount("lwchild") == 0, "끝낸 뒤에는 안 걸림"); p.Kill(); p.WaitForExit(2000);
            }
        }

        /// <summary>여러 곳에서 한꺼번에 규칙을 바꿔도 멈추거나 잃지 않는다</summary>
        static void RulesRace()
        {
            string file = Path.Combine(Tmp, "race.txt"), state = Path.Combine(Tmp, "race.tsv"); var set = new Settings(file); var m = new Monitor(set, new EventLog(null)); m.Step(); var f = new Fixer(m, state); int bad = 0; var ts = new List<Thread>();
            for (int t = 0; t < 4; t++) { int n = t; var th = new Thread(() => { try { for (int i = 0; i < 60; i++) { string k = "none" + n + "-" + i % 5; f.Set(new Rule { Key = k, Label = k, Prio = 1, Always = true }); f.Find(k); if (i % 3 == 0) f.Remove(k); f.Tick(); if (n == 0) set.Save(); } f.Set(new Rule { Key = "last" + n, Label = "l", Eco = true, Always = true }); } catch (Exception ex) { Interlocked.Increment(ref bad); Console.WriteLine("  " + ex.Message); } }); th.Start(); ts.Add(th); }
            foreach (var th in ts) Ok(th.Join(30000), "멈추지 않음"); var again = new Settings(file); int last = 0; foreach (var r in again.Rules) if (r.StartsWith("last")) last++; Ok(bad == 0 && last == 4 && again.Rules.Count == f.Rules.Count, "저장된 규칙 " + again.Rules.Count + "/" + f.Rules.Count + ", 오류 " + bad); File.Delete(file);
        }

        static void RecentTest()
        {
            var r = new Recent(); float[] x = new float[Recent.N], y = new float[Recent.N]; Ok(r.Copy(0, 0, x, y) == 0, "아직 없음");
            for (int i = 0; i < 300; i++) r.Add(i, i % 100, 1, 2, 3, 4);
            int n = r.Copy(0, 299, x, y); Ok(n == 121 && y[n - 1] == 299 % 100 && Math.Abs(x[n - 1] - 1) < .001 && Math.Abs(x[0]) < .001 && y[0] == 179 % 100, "최근 2분만 " + n);
            for (int i = 1; i < n; i++) if (x[i] <= x[i - 1]) { Ok(false, "시간 순서"); break; }
            for (int k = 1; k < Recent.Kinds; k++) { r.Copy(k, 299, x, y); Ok(y[0] == k, "종류 " + k); }
            Ok(r.Copy(0, 1000, x, y) == 0, "오래된 것은 뺌"); r = new Recent(); for (int i = 0; i < 40; i++) r.Add(i * 5, i, 0, 0, 0, 0); Ok(r.Copy(0, 195, x, y) == 25, "5초마다 잰 것");
        }

        static void HwTest()
        {
            var h = new Hw(); h.Sample(1, false); Ok(h.Gpu == 0 && h.Disk == 0 && h.ReadBps == 0, "첫 값은 비교할 것이 없음"); for (int i = 0; i < 4; i++) { Thread.Sleep(200); h.Sample(1 + (i + 1) * .2, false); }
            Ok(h.HasDisk && h.Disk >= 0 && h.Disk <= 100 && h.ReadBps >= 0 && h.WriteBps >= 0, "디스크 " + h.Disk + " [" + h.DiskName + "]"); Ok(h.Gpu >= 0 && h.Gpu <= 100 && h.VramUsed >= 0 && h.VramUsed <= h.VramTotal, "GPU " + h.Gpu + " " + h.VramUsed + "/" + h.VramTotal);
            h.Sample(9999, true); Ok(h.Gpu == 0 && h.Disk == 0 && h.ReadBps == 0 && h.WriteBps == 0, "절전 뒤에는 옛 값을 버림"); float d0 = h.Disk; Thread.Sleep(60); h.Measure(9999.5, false); Ok(h.Disk == d0, "내놓기 전에는 안 바뀜"); h.Show();
            var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) h.Sample(10000 + i, false); double ms = w.Elapsed.TotalMilliseconds / 20; Ok(ms < 12, "GPU·디스크 한 번 " + ms.ToString("0.0") + "ms"); Console.WriteLine("  GPU·디스크 한 번 {0:F2}ms", ms);
        }

        /// <summary>직접 쓴 만큼 이 프로세스의 디스크로 잡힌다</summary>
        static void DiskTest()
        {
            var m = new Monitor(new Settings(null), new EventLog(null)); int me = Process.GetCurrentProcess().Id; m.Step(); long a = m.Procs[me].Io; string f = Path.Combine(Tmp, "io.bin"); var b = new byte[1 << 20]; new Random(3).NextBytes(b);
            using (var s = new FileStream(f, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) for (int i = 0; i < 24; i++) s.Write(b, 0, b.Length);
            Thread.Sleep(300); m.Step(); double mb = (m.Procs[me].Io - a) / 1048576.0; Ok(mb > 23 && mb < 60, "24MB 쓴 것 " + mb.ToString("0.0")); Ok(m.Procs[me].Disk > 0, "초당 " + m.Procs[me].Disk); File.Delete(f);
            double sum = 0; foreach (var q in m.Procs.Values) { if (q.Disk < 0) Ok(false, "음수"); sum += q.Disk; } double all = 0; foreach (var g in Snap.Take(m).Groups) all += g.Disk; Ok(Math.Abs(all - sum) < 1 + sum * .001, "묶음 합 = 프로세스 합");
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDesktopW(string n, string d, IntPtr m, int f, uint a, IntPtr s);
        [DllImport("user32.dll")] static extern bool SetThreadDesktop(IntPtr h);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr p, IntPtr menu, IntPtr inst, IntPtr l);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool PeekMessageW(byte[] m, IntPtr h, uint a, uint b, uint r);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(byte[] m);
        static void Pump(int n, Action<int> each) { var b = new byte[64]; for (int i = 0; i < n; i++) { while (PeekMessageW(b, IntPtr.Zero, 0, 0, 1)) DispatchMessageW(b); Thread.Sleep(10); if (each != null) each(i); } }

        /// <summary>숨은 데스크톱에 멈춘 창을 만들어 찾는다. 화면에는 아무것도 안 뜬다.</summary>
        static void HungTest()
        {
            IntPtr desk = CreateDesktopW("lagwatch-hung" + Process.GetCurrentProcess().Id, null, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); if (desk == IntPtr.Zero) { Console.WriteLine("  데스크톱을 못 만들어 건너뜀"); return; }
            int me = Process.GetCurrentProcess().Id; bool stop = false, live = false, dead = false, back = false; var ready = new ManualResetEvent(false); var woke = new ManualResetEvent(false);
            var owner = new Thread(() => { SetThreadDesktop(desk); var h = CreateWindowExW(0, "STATIC", "x", 0x10CF0000, 0, 0, 200, 100, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); Pump(20, null); ready.Set(); while (!stop) Thread.Sleep(50); Pump(60, i => { if (i == 10) woke.Set(); }); DestroyWindow(h); });
            var look = new Thread(() => { SetThreadDesktop(desk); ready.WaitOne(3000); var s = new HashSet<int>(); Frozen.Find(s); live = !s.Contains(me); for (int i = 0; i < 40 && !dead; i++) { Thread.Sleep(250); Frozen.Find(s); dead = s.Contains(me); } stop = true; woke.WaitOne(3000); Frozen.Find(s); back = !s.Contains(me); });
            owner.Start(); look.Start(); look.Join(); owner.Join(); CloseDesktop(desk); Ok(live, "답하는 창"); Ok(dead, "멈춘 창을 찾음"); Ok(back, "다시 답하면 빠짐");
            // 멈춘 프로그램은 요약에 나오고 끄기만 권한다
            var m = Live(); var d = new Doctor(m, null); string key = null; foreach (var g in Snap.Take(m).Groups) if (!g.IsGame && Fixer.CanEnd(g)) { key = g.Key; g.Apps[0].Hung = true; break; }
            if (key != null) { var c = d.Find(m.Now).Find(z => z.Key == key && z.Acts.Exists(q => q.Id == "end:" + key)); Ok(c != null && c.Level == 1, "응답 없음 항목"); }
            d.Dispose();
        }

        /// <summary>올려 둔 동안은 줄이 그대로, 떼면 다시 많이 쓰는 순서로. 탭은 보이는 것만 센다.</summary>
        static void TableTest()
        {
            var m = Live(); var d = new Doctor(m, null);
            foreach (int page in new[] { MainView.Prog, MainView.Now })
                using (var v = new MainView(d) { Still = true })
                {
                    v.Refresh(); v.Go(page); v.sort = v.By = Snap.Vm; v.Draw(1080, 720, 1); var a = new List<string>(v.Order); Ok(a.Count > 4, "줄 " + a.Count); if (a.Count < 5) continue;
                    v.MouseMove(300, 400); v.Draw(1080, 720, 1); App ap; lock (m.Sync) { Grp g; v.S.ByKey.TryGetValue(a[3], out g); ap = g.Apps[0]; ap.Commit += 200L << 30; }
                    v.Refresh(); v.Draw(1080, 720, 1); Ok(v.Order[3] == a[3] && v.Order[0] == a[0], "올려 둔 동안 그대로 " + page); v.MouseLeave(); v.Draw(1080, 720, 1); Ok(v.Order[0] == a[3], "떼면 다시 정렬 " + page); lock (m.Sync) ap.Commit -= 200L << 30;
                    v.MouseMove(300, 400); v.Draw(1080, 720, 1); if (page == MainView.Prog) { v.sort = Snap.Ram; v.Refresh(); v.Draw(1080, 720, 1); Ok(v.S.Val(v.S.ByKey[v.Order[0]], Snap.Ram) >= v.S.Val(v.S.ByKey[v.Order[1]], Snap.Ram), "순서를 바꾸면 바로"); }
                }
            using (var v = new MainView(d) { Still = true })
            {
                v.Refresh(); if (v.TabAt(5) == MainView.Clean) { Ok(v.TabAt(6) == -1 && v.TabAt(4) == MainView.Game, "방송 탭이 없을 때 6번은 청소"); v.Go(MainView.Clean); v.Step(1); Ok(v.Page == MainView.Now, "끝에서 처음으로"); v.Step(-1); Ok(v.Page == MainView.Clean, "처음에서 끝으로"); v.Step(-1); Ok(v.Page == MainView.Game, "안 보이는 탭은 건너뜀"); }
                foreach (int by in new[] { 0, 1, 2, 3 }) { v.Go(0); v.By = by; v.Draw(1080, 720, 1); v.Draw(960, 640, 1.5f); Ok(v.By == by, "지금 탭 순서 " + by); } foreach (int by in new[] { 0, 1, 2, 3, 4 }) { v.Go(3); v.sort = by; v.Draw(1080, 720, 1); Ok(v.Order.Count > 0, "프로그램 탭 순서 " + by); }
            }
            Eq(Txt.Mb(0.04), "0.0", "작은 값"); Eq(Txt.Mb(9.96), "10", "10부터 정수"); Eq(Txt.Mb(1234), "1,234", "천 단위"); Eq(Txt.Title(Snap.Gpu), "GPU", "GPU 이름"); D2.Shutdown(); d.Dispose();
        }
    }
}
