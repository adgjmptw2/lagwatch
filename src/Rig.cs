using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using static LagWatch.Lang;

namespace LagWatch
{
    /// <summary>램 속도와 주사율이 부품이 낼 수 있는 만큼인지. 읽기만 하고 아무 설정도 바꾸지 않는다. 확실하지 않으면 말하지 않는다.</summary>
    internal static unsafe class Rig
    {
        // ---- 램: 펌웨어가 적어 둔 표(SMBIOS) ----

        /// <summary>꽂힌 모듈 하나. 모르는 값은 0</summary>
        internal struct Stick { public int Form, Type, Mb, Now; public bool Plain; public string Part; } // Plain = ECC가 아닌 것이 확실함
        internal sealed class Ram
        {
            public readonly List<Stick> Sticks = new List<Stick>();
            public string Maker = "", Model = ""; public bool Board, Desktop; // 본체와 메인보드의 제조사·이름, 메인보드를 아는지, 데스크톱인지(모르면 아님)
            public int Now, Rated; public bool Low;                            // 지금 속도, 제품 속도(MT/s, 모르면 0), 제품보다 느린지
            public string Sig { get { return Now + "/" + Rated; } }
        }
        const int Ddr3 = 0x18, Ddr4 = 0x1A, Lp4 = 0x1E, Ddr5 = 0x22, Lp5 = 0x23, Dimm = 9;

        /// <summary>표의 p 자리 구조에서 at 부터 n 바이트. 옛 판이라 그 칸이 없으면 0</summary>
        static int U(byte[] b, int p, int at, int n) { int v = 0; if (at + n <= b[p + 1]) for (int i = n - 1; i >= 0; i--) v = v << 8 | b[p + at + i]; return v; }
        /// <summary>구조 뒤에 붙은 글 가운데 n번째(1부터)</summary>
        static string Str(byte[] b, int from, int to, int n)
        {
            for (int i = from; n > 0 && i < to; n--) { int e = i; while (e < to && b[e] != 0) e++; if (n == 1) { var c = new char[e - i]; for (int k = 0; k < c.Length; k++) c[k] = (char)b[i + k]; return new string(c).Trim(); } i = e + 1; }
            return "";
        }

        /// <summary>GetSystemFirmwareTable('RSMB')가 준 것. 잘렸거나 깨졌거나 끝 표시(127)까지 온전하지 않으면 모듈 수를 믿을 수 없어 null</summary>
        public static Ram Parse(byte[] b)
        {
            if (b == null || b.Length < 8 || BitConverter.ToUInt32(b, 4) > b.Length - 8) return null;
            var r = new Ram(); bool desk = false, other = false; int end = 8 + BitConverter.ToInt32(b, 4), next;
            for (int p = 8; ; p = next)
            {
                if (p + 4 > end || b[p + 1] < 4 || p + b[p + 1] > end) return null;
                int s = p + b[p + 1], q = s; while (q + 1 < end && (b[q] != 0 || b[q + 1] != 0)) q++; if (q + 1 >= end) return null; next = q + 2;
                if (b[p] == 127) { r.Desktop = desk && !other; return b[p + 1] == 4 ? r : null; }
                int kind = b[p] == 2 ? U(b, p, 0x0D, 1) : 0; // 메인보드 구조는 여럿일 수 있다. 0 안 적힘, 1 모름, 2 기타, 10 메인보드, 나머지는 덧붙은 보드
                if (b[p] == 1 || b[p] == 2 && (kind <= 2 || kind == 10)) { string mk = Str(b, s, q, U(b, p, 4, 1)), md = Str(b, s, q, U(b, p, 5, 1)); r.Maker += " " + mk; r.Model += " " + md; r.Board |= b[p] == 2 && Named(mk) && Named(md); }
                else if (b[p] == 3) { int c = U(b, p, 5, 1) & 127; if (c >= 3 && c <= 7 || c == 15 || c == 16) desk = true; else other = true; } // 데스크톱, 낮은 것, 납작한 것, 미니 타워, 타워, 작은 것, 손잡이 달린 것. 맨 위 비트는 잠금장치
                else if (b[p] == 17)
                {
                    if (b[p + 1] < 0x15) return null; int size = U(b, p, 0x0C, 2), type = U(b, p, 0x12, 1), all = U(b, p, 8, 2), data = U(b, p, 0x0A, 2);
                    if (size == 0 || type >= 8 && type <= 12) continue; // 빈 자리, 메인보드의 ROM·플래시
                    int now = U(b, p, 0x20, 2);
                    r.Sticks.Add(new Stick { Form = U(b, p, 0x0E, 1), Type = type, Mb = size == 0xFFFF ? 0 : size == 0x7FFF ? U(b, p, 0x1C, 4) & 0x7FFFFFFF : (size & 0x8000) != 0 ? (size & 0x7FFF) / 1024 : size, Now = now == 0xFFFF ? 0 : now, Plain = all > 0 && all < 0xFFFF && all == data, Part = Str(b, s, q, U(b, p, 0x1A, 1)) });
                }
            }
        }

        // 부품 번호의 모양: s 속도, 9 숫자 하나, + 숫자 여럿, @ 글자 하나, ~ 나머지(숫자로 시작하지 않음). 처음부터 끝까지 맞아야 한다
        // 차례로 G.Skill, Corsair, Kingston, Crucial Ballistix·Pro OC, ADATA XPG, TeamGroup
        static readonly string[] Shape4 = { "F4-ssssC99~", "CM@+GX4M9@ssssC99~", "KF4ssC99~", "HX4ssC99~", "KFssssC99D4~", "KHXssssC99D4~", "BL+GssC99U4~", "BLM+GssC99U4~", "BL@+G4Dss~", "AX4Ussss+G99~", "AX4Ussss@+G99~", "TEAMGROUP-UD4-ssss" };
        static readonly string[] Shape5 = { "F5-ssssJ9999@+G~", "CM@+GX5M9@ssssC99~", "CM@+GX5M9@ssssZ99~", "KF5ssC99~", "CP+GssC99U5@~", "AX5UssssC+G~", "TEAMGROUP-UD5-ssss" };
        static readonly int[] Rate4 = { 2133, 2400, 2666, 2800, 2933, 3000, 3200, 3333, 3400, 3466, 3600, 3733, 3800, 3866, 4000, 4133, 4266, 4400, 4600, 4800, 5000, 5066, 5100, 5133, 5333 };
        static readonly int[] Rate5 = { 4800, 5200, 5600, 6000, 6200, 6400, 6600, 6800, 7000, 7200, 7400, 7600, 7800, 8000, 8200, 8400 };

        static bool Digit(string s, int i) { return i < s.Length && s[i] >= '0' && s[i] <= '9'; }
        /// <summary>모양에 맞으면 속도 자리의 숫자, 아니면 null</summary>
        static string Fit(string shape, string s)
        {
            int i = 0; string v = "";
            foreach (char c in shape)
            {
                if (c == '~') return Digit(s, i) ? null : v;
                if (i >= s.Length || (c == 's' || c == '9' || c == '+' ? !Digit(s, i) : c == '@' ? s[i] < 'A' || s[i] > 'Z' : s[i] != c)) return null;
                if (c == 's') v += s[i]; i++; if (c == '+') while (Digit(s, i)) i++;
            }
            return i == s.Length ? v : null;
        }
        /// <summary>부품 번호에 적힌 제품 속도(MT/s). 모르면 0. 두 자리(32)는 표에 맞는 것이 하나일 때만 읽는다</summary>
        public static int Speed(string part, int type)
        {
            if (string.IsNullOrEmpty(part) || type != Ddr4 && type != Ddr5) return 0; string s = part.Trim().ToUpperInvariant(); if (s.StartsWith("CMV", StringComparison.Ordinal)) return 0; // Corsair 일반 제품은 XMP가 없다
            foreach (var shape in type == Ddr4 ? Shape4 : Shape5)
            {
                string v = Fit(shape, s); if (v == null) continue; int hit = 0, n = 0;
                foreach (int k in type == Ddr4 ? Rate4 : Rate5) if (k.ToString().StartsWith(v, StringComparison.Ordinal)) { hit = k; n++; }
                return n == 1 ? hit : 0;
            }
            return 0;
        }

        /// <summary>글자와 숫자만 남기고 낱말마다 띄운다. "HP"가 다른 낱말 안에서 걸리지 않게</summary>
        static string Words(string s) { var c = (" " + s + " ").ToUpperInvariant().ToCharArray(); for (int i = 0; i < c.Length; i++) if ((c[i] < 'A' || c[i] > 'Z') && (c[i] < '0' || c[i] > '9')) c[i] = ' '; return new string(c); }
        static bool Any(string s, string[] list) { foreach (var x in list) if (s.IndexOf(x, StringComparison.Ordinal) >= 0) return true; return false; }
        /// <summary>제조사가 실제로 적어 둔 이름인지. 비었거나 "To Be Filled By O.E.M." 같은 것은 모르는 것</summary>
        static bool Named(string s) { string w = Words(s); return w.Trim().Length > 0 && !Any(w, Blank); }
        static readonly string[] Blank = { "TO BE FILLED", " O E M ", "DEFAULT STRING", "NOT APPLICABLE", " UNKNOWN " };
        static readonly string[] Virtual = { "VMWARE", "VIRTUAL", "QEMU", "PARALLELS", "HYPER V", " KVM ", " XEN " };
        static readonly string[] Brand = { " DELL ", " ALIENWARE ", " HP ", " HEWLETT PACKARD ", " LENOVO ", " SAMSUNG ", " LG ELECTRONICS ", " ACER ", " FUJITSU ", " MICROSOFT " }; // 완제품은 XMP 설정이 없는 것이 많다
        static readonly string[] Locked = { "H110", "B150", "H170", "B250", "H270", "H310", "B360", "B365", "H370", "H410", "B460", "H470", "H510" };          // 램 속도를 못 올리는 인텔 칩셋
        static readonly string[] Capped = { "H610", "H810" }; // 정해진 속도(DDR4 3200, DDR5 4800~5600)까지만 되는 칩셋

        /// <summary>이보다 낮게 적힌 속도는 절반(클럭)으로 적은 것일 수 있어 모르는 것으로 본다</summary>
        static int Floor(int type) { return type == Ddr3 ? 1000 : type == Ddr4 ? 2100 : type == Ddr5 ? 3600 : type == Lp4 ? 2400 : type == Lp5 ? 4400 : int.MaxValue; }
        /// <summary>두 배로 하면 제품 속도에 가까운지. 펌웨어가 절반으로 적은 것일 수 있다(4400 제품이 4266으로 돌면 2133, 4266 제품이 4400으로 돌면 2200)</summary>
        static bool Half(int now, int rated) { return now * 2 * 100 <= rated * 105 && rated * 100 < now * 2 * 115; }
        /// <summary>제품에 적힌 속도보다 느린지. 하나라도 모르거나 어긋나면 아니라고 한다</summary>
        public static void Judge(Ram r, bool battery)
        {
            var l = r.Sticks; r.Now = r.Rated = 0; r.Low = false; if (l.Count == 0) return; var a = l[0]; bool one = true, twin = true;
            foreach (var x in l) { one &= x.Type == a.Type && x.Now == a.Now; twin &= x.Part == a.Part && x.Mb == a.Mb && x.Form == Dimm && x.Plain; }
            if (one && twin && a.Mb > 0) r.Rated = Speed(a.Part, a.Type);
            if (one && a.Now >= Floor(a.Type) && !Half(a.Now, r.Rated)) r.Now = a.Now;
            string maker = Words(r.Maker), model = Words(r.Model); if (Any(model, Capped) && (a.Type == Ddr5 || a.Now >= 2933)) return;
            r.Low = r.Now > 0 && r.Rated * 100 >= r.Now * 115 && l.Count <= 2 && !battery && r.Board && r.Desktop && !Any(maker, Brand) && !Any(maker + model, Virtual) && !Any(model, Locked); // 셋 넘게 꽂으면 제품 속도로 못 도는 일이 흔하다
        }

        /// <summary>"DDR4 3200MT/s, 8GB×2". 아는 것만 적는다</summary>
        public static string Line(Ram r)
        {
            if (r == null || r.Sticks.Count == 0) return null; int t = r.Sticks[0].Type, n = r.Sticks.Count, mb = r.Sticks[0].Mb; long sum = 0; bool same = true, known = true;
            foreach (var x in r.Sticks) { if (x.Type != t) t = 0; same &= x.Mb == mb; known &= x.Mb > 0; sum += x.Mb; }
            string s = t == Ddr3 ? "DDR3" : t == Ddr4 ? "DDR4" : t == Lp4 ? "LPDDR4" : t == Ddr5 ? "DDR5" : t == Lp5 ? "LPDDR5" : ""; if (r.Now > 0) s += " " + r.Now + "MT/s";
            if (known) s += (s.Length > 0 ? r.Now > 0 ? ", " : " " : "") + (same ? Size(mb) + "×" + n : Size(sum) + Tx(" ({0}개)", " ({0} sticks)", n));
            return s.Length > 0 ? s : null;
        }
        static string Size(long mb) { return mb % 1024 == 0 ? mb / 1024 + "GB" : mb + "MB"; }

        public static Cause Tell(Ram r)
        {
            var c = new Cause { Key = "*xmp", Level = 1, Title = Tx("램이 {0}MT/s로 작동 중 (제품 {1}MT/s)", "RAM running at {0}MT/s (rated {1}MT/s)", r.Now, r.Rated), Short = Tx("램 {0}MT/s (제품 {1})", "RAM {0}MT/s (rated {1})", r.Now, r.Rated) };
            c.Why = Tx("메인보드 설정에서 XMP나 EXPO를 켜면 빨라질 수 있음", "Enabling XMP or EXPO in BIOS may improve speed"); c.ShortWhy = Tx("BIOS에서 XMP/EXPO 확인", "Check XMP/EXPO in BIOS");
            c.Acts.Add(new Act(Tx("숨기기", "Hide"), "hide:ram:" + r.Sig)); return c;
        }

        [DllImport("kernel32.dll")] static extern uint GetSystemFirmwareTable(uint kind, uint id, byte* b, uint n);
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(byte* s);
        const uint Rsmb = 0x52534D42;
        public static Ram ReadRam()
        {
            uint n = GetSystemFirmwareTable(Rsmb, 0, null, 0); if (n < 8) return null; var b = new byte[n]; fixed (byte* p = b) if (GetSystemFirmwareTable(Rsmb, 0, p, n) != n) return null;
            var r = Parse(b); byte* w = stackalloc byte[12]; if (r != null) Judge(r, !GetSystemPowerStatus(w) || w[1] != 128); return r; // 128 = 배터리 없음
        }

        // ---- 주사율: 주 모니터 ----

        internal struct Mode { public int W, H, Bits, Turn, Flags, Hz; }
        internal sealed class Screen
        {
            public string Name = "", Id = ""; public Mode Now; public int Others; // 연결된 모니터가 무엇인지, 다른 모니터 수
            public bool Battery, Remote;                                       // 배터리로 쓰는 중, 원격 데스크톱
            public bool Known, Dynamic, Far; public int Max;                   // 연결 상태를 읽었는지, 동적 새로 고침, 무선·가상 화면, 같은 해상도에서 최대
            public bool Gap, Low;                                              // 최대보다 많이 낮은지, 그중 알릴 만한지(연결 상태까지 확실함)
            public string Sig { get { return Now.W + "x" + Now.H + "@" + Now.Hz + "/" + Max; } }
            /// <summary>다시 훑지 않아도 되는지</summary>
            public bool Same(Screen o) { return o != null && Name == o.Name && Id == o.Id && Now.Equals(o.Now) && Others == o.Others && Battery == o.Battery && Remote == o.Remote; }
        }

        /// <summary>해상도·색·방향이 지금과 같고 비월주사가 아닌 것 가운데 가장 높은 주사율. 하나도 없으면 0(모름). 지금 값이 0이나 1이면 '기본값'이라는 뜻이라 모르는 것</summary>
        public static int Best(Mode now, List<Mode> all)
        {
            if (now.Hz <= 1) return 0; int best = 0;
            foreach (var m in all) if (m.W == now.W && m.H == now.H && m.Bits == now.Bits && m.Turn == now.Turn && (m.Flags & 2) == 0 && m.Hz > best) best = m.Hz;
            return best > 1 ? Math.Max(best, now.Hz) : 0;
        }
        /// <summary>60과 75, 120과 144처럼 일부러 고르거나 차이가 작은 것은 말하지 않는다</summary>
        public static void Judge(Screen s) { int now = s.Now.Hz; s.Gap = now > 1 && s.Max >= 100 && s.Max * 100 >= now * 130 && s.Max - now >= 30 && !s.Battery && !s.Remote; s.Low = s.Gap && s.Known && !s.Dynamic && !s.Far; }

        /// <summary>"1920×1080 60Hz (최대 144Hz) · 외 1대"</summary>
        public static string Line(Screen s)
        {
            if (s == null || s.Remote || s.Now.W <= 0) return null; int hz = s.Now.Hz; string t = s.Now.W + "×" + s.Now.H;
            if (hz > 1) t += " " + hz + "Hz" + (s.Dynamic ? Tx(" (동적)", " (dynamic)") : s.Known && !s.Far && s.Max - hz >= 5 ? Tx(" (최대 {0}Hz)", " (max {0}Hz)", s.Max) : "");
            return t + (s.Others > 0 ? Tx(" · 외 {0}대", " · +{0} more", s.Others) : "");
        }

        public static Cause Tell(Screen s)
        {
            var c = new Cause { Key = "*hz", Level = 1, Title = Tx("모니터가 {0}Hz로 설정됨 (최대 {1}Hz)", "Monitor set to {0}Hz (max {1}Hz)", s.Now.Hz, s.Max), Short = Tx("주사율 {0}Hz (최대 {1}Hz)", "Refresh rate {0}Hz (max {1}Hz)", s.Now.Hz, s.Max) };
            c.Why = Tx("{0}×{1}에서 {2}Hz까지 지원, 디스플레이 설정의 \"새로 고침 빈도\"에서 바꿀 수 있음", "{2}Hz available at {0}×{1}, change \"Refresh rate\" in display settings", s.Now.W, s.Now.H, s.Max); c.ShortWhy = Tx("디스플레이 설정에서 변경 가능", "Change in display settings");
            c.Acts.Add(new Act(Tx("디스플레이 설정 열기", "Display settings"), "display", true, Tx("설정 열기", "Settings"))); c.Acts.Add(new Act(Tx("숨기기", "Hide"), "hide:hz:" + s.Sig)); return c;
        }
        /// <summary>주사율을 고르는 설정 화면. 윈도우 11에서 display-advanced 는 한 단계 앞에서 멈춘다</summary>
        public static string Page(int build) { return build >= 22000 ? "ms-settings:advanceddisplay" : "ms-settings:display-advanced"; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string dev, uint i, byte* d, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsExW(string dev, uint i, byte* m, uint f);
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint paths, out uint modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint paths, byte* p, ref uint modes, byte* m, IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(byte* q);
        const int DeviceSize = 840, ModeSize = 220; const uint Current = 0xFFFFFFFF;

        // DEVMODEW: 크기 68, 채운 칸 72, 방향 84, 색 168, 너비 172, 높이 176, 깃발 180(2 = 비월주사), 주사율 184. 깃발 0 = 모니터가 못 내는 모드는 뺀다
        static bool Read(string dev, uint i, byte* m, out Mode r)
        {
            for (int k = 0; k < ModeSize; k++) m[k] = 0; *(short*)(m + 68) = ModeSize; bool ok = EnumDisplaySettingsExW(dev, i, m, 0);
            r = From(m); return ok;
        }
        /// <summary>드라이버가 색·너비·높이·주사율을 다 채웠다고 한 것만 주사율을 믿는다. 아니면 0(모름)</summary>
        public static Mode From(byte* m) { return new Mode { Turn = *(int*)(m + 84), Bits = *(int*)(m + 168), W = *(int*)(m + 172), H = *(int*)(m + 176), Flags = *(int*)(m + 180), Hz = (*(int*)(m + 72) & 0x5C0000) == 0x5C0000 ? *(int*)(m + 184) : 0 }; }

        /// <summary>지금 모드만. 가볍다. 주 모니터가 없으면 null</summary>
        public static Screen Peek()
        {
            var s = new Screen(); byte* d = stackalloc byte[DeviceSize], m = stackalloc byte[ModeSize]; bool found = false;
            for (uint i = 0; i < 64; i++)
            {
                for (int k = 0; k < DeviceSize; k++) d[k] = 0; *(int*)d = DeviceSize; if (!EnumDisplayDevicesW(null, i, d, 0)) break;
                int fl = *(int*)(d + 324); if ((fl & 1) == 0 || (fl & 8) != 0) continue; // 1 = 바탕 화면에 붙음, 4 = 주 모니터, 8 = 복제용 가짜 장치
                if ((fl & 4) != 0) { s.Name = new string((char*)(d + 4)); found = true; } else s.Others++;
            }
            if (!found || !Read(s.Name, Current, m, out s.Now)) return null;
            for (int k = 0; k < DeviceSize; k++) d[k] = 0; *(int*)d = DeviceSize; if (EnumDisplayDevicesW(s.Name, 0, d, 0)) s.Id = new string((char*)(d + 328)); // 같은 모드의 다른 모니터로 바꿔 꽂은 것을 알아본다
            byte* w = stackalloc byte[12]; s.Battery = !GetSystemPowerStatus(w) || w[0] != 1; s.Remote = Win.GetSystemMetrics(0x1000) != 0; return s; // 1 = 전원에 꽂힘
        }
        /// <summary>낼 수 있는 모드 모두. 십몇 ms 걸린다</summary>
        public static List<Mode> Modes(string dev) { var all = new List<Mode>(); byte* m = stackalloc byte[ModeSize]; Mode x; for (uint i = 0; i < 20000 && Read(dev, i, m, out x); i++) all.Add(x); return all; }
        /// <summary>최대 주사율과 연결 상태를 채운다. 모드가 old 와 같으면 최대는 그대로 쓰고 연결 상태만 다시 읽는다</summary>
        public static Screen Scan(Screen s, Screen old = null) { s.Max = old != null ? old.Max : Best(s.Now, Modes(s.Name)); Path(s); Judge(s); return s; }

        /// <summary>주 모니터로 가는 길 하나. 모니터를 막 뺀 길(60이 0)은 아직 켜져 있다고 나와도 믿지 않는다</summary>
        public static void Link(Screen s, byte* a)
        {
            if (*(int*)(a + 60) == 0) return; uint way = *(uint*)(a + 36);
            s.Known = true; s.Far |= way >= 15 && way <= 17; s.Dynamic |= (*(uint*)(a + 68) & 0x10) != 0; // 15 무선, 16·17 가상
        }
        // DISPLAYCONFIG_PATH_INFO 72바이트: 보내는 쪽 어댑터 0·번호 8, 받는 쪽 연결 방식 36·쓸 수 있는지 60, 깃발 68. 이름 묻기: 종류 0, 크기 4, 어댑터 8, 번호 16, 이름 20
        static void Path(Screen s)
        {
            uint f = Monitor.Build >= 22000 ? 0x42u : 2, n, k; byte* q = stackalloc byte[84]; // 2 = 켜진 것만, 0x40 = 동적 새로 고침까지(윈도우 11부터 있다)
            for (int t = 0; t < 3; t++)
            {
                if (GetDisplayConfigBufferSizes(f, out n, out k) != 0) return; var pb = new byte[n * 72 + 1]; var mb = new byte[k * 64 + 1];
                fixed (byte* p = pb, m = mb)
                {
                    int e = QueryDisplayConfig(f, ref n, p, ref k, m, IntPtr.Zero); if (e == 122) continue; if (e != 0) return; // 122 = 그 사이에 늘어남
                    for (byte* a = p; a < p + n * 72; a += 72)
                    {
                        for (int i = 0; i < 84; i++) q[i] = 0; *(int*)q = 1; *(int*)(q + 4) = 84; *(long*)(q + 8) = *(long*)a; *(int*)(q + 16) = *(int*)(a + 8);
                        if (DisplayConfigGetDeviceInfo(q) == 0 && new string((char*)(q + 20)) == s.Name) Link(s, a);
                    }
                }
                return;
            }
        }
    }
}
