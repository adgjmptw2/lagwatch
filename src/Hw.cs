using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace LagWatch
{
    /// <summary>GPU와 디스크 전체 사용률. 윈도우가 세어 둔 누적값의 차이만 본다. 프로세스는 열지 않는다.</summary>
    internal sealed unsafe class Hw
    {
        public bool HasGpu, HasDisk;
        public float Gpu;                       // 가장 바쁜 GPU 엔진(%)
        public double VramUsed, VramTotal;      // 그래픽 카드 자체 메모리(바이트)
        public float Disk;                      // 가장 바쁜 디스크가 일한 시간(%)
        public string DiskName = "";            // 그 디스크의 드라이브 문자
        public double ReadBps, WriteBps;        // 모든 디스크

        // 재는 데 몇 ms 걸리고 그동안 화면이 읽을 수 있다. 다 잰 뒤 Show 로 한꺼번에 내놓는다
        struct Val { public bool HasGpu, HasDisk; public float Gpu, Disk; public double VramUsed, VramTotal, ReadBps, WriteBps; public string DiskName; }
        Val n = new Val { DiskName = "" };
        public void Show() { HasGpu = n.HasGpu; HasDisk = n.HasDisk; Gpu = n.Gpu; Disk = n.Disk; VramUsed = n.VramUsed; VramTotal = n.VramTotal; ReadBps = n.ReadBps; WriteBps = n.WriteBps; DiskName = n.DiskName; }
        public void Sample(double now, bool gap) { Measure(now, gap); Show(); }

        double last = -1, gpuRead = -100;
        public void Measure(double now, bool gap)
        {
            double dt = last < 0 ? 0 : now - last; bool fresh = dt <= 0 || gap; last = now; if (now - gpuRead < 1.8 && !fresh) { ReadDisks(now, dt, fresh); return; } gpuRead = now; // GPU는 묻는 값이 비싸서 2초에 한 번
            try { ReadGpu(now, dt, fresh); } catch (EntryPointNotFoundException) { gpuAt = double.MaxValue; n.HasGpu = false; }
            ReadDisks(now, dt, fresh);
        }
        static float Ema(float prev, double v, double dt) { return (float)(prev + (v - prev) * (1 - Math.Exp(-dt / .7))); }

        // ---- GPU: 엔진마다 일한 시간 ----

        [StructLayout(LayoutKind.Sequential)] struct ADAPTER { public uint Handle, Low; public int High; public uint Sources; public int Precise; }
        [StructLayout(LayoutKind.Sequential)] struct ENUM2 { public uint Count; public ADAPTER* List; }
        [StructLayout(LayoutKind.Sequential)] struct INFO { public uint Handle; public int Type; public void* Data; public uint Size; }
        [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref ENUM2 e);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint h);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref INFO i);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryStatistics(byte* q);

        // D3DKMT_QUERYSTATISTICS x64: 종류 0, LUID 4, 프로세스 16, 결과 24, 묻는 번호 800. 뒤가 길어져도 되게 넉넉히 잡는다
        const int QResult = 24, QIndex = 800, QSize = 2048, OfAdapter = 0, OfSegment = 3, OfNode = 5;
        sealed class Card { public uint Low; public int High; public long[] Ran; public double[] At; public bool[] Live; public float[] Load; public uint[] Mem; public double Total; public float Busy; public int Turn; public bool Ok; }
        readonly List<Card> cards = new List<Card>(); Card pick; double gpuAt = -1; int gpuFail, had;

        static bool Ask(byte* q, Card c, int what, uint index)
        {
            for (int i = 0; i < QSize / 8; i++) ((long*)q)[i] = 0;
            *(int*)q = what; *(uint*)(q + 4) = c.Low; *(int*)(q + 8) = c.High; *(uint*)(q + QIndex) = index;
            return D3DKMTQueryStatistics(q) >= 0;
        }

        void FindCards()
        {
            cards.Clear(); pick = null; ADAPTER* a = stackalloc ADAPTER[32]; var e = new ENUM2 { Count = 32, List = a }; if (D3DKMTEnumAdapters2(ref e) < 0) return;
            byte* q = stackalloc byte[QSize];
            for (int i = 0; i < e.Count && i < 32; i++)
            {
                uint kind = 0; var inf = new INFO { Handle = a[i].Handle, Type = 15, Data = &kind, Size = 4 }; bool soft = D3DKMTQueryAdapterInfo(ref inf) < 0 || (kind & 4) != 0 || (kind & 1) == 0; // 15 = 어댑터 종류, 4 = 소프트웨어, 1 = 그릴 수 있음
                D3DKMTCloseAdapter(ref a[i].Handle); if (soft) continue;
                var c = new Card { Low = a[i].Low, High = a[i].High }; if (!Ask(q, c, OfAdapter, 0)) continue;
                uint segs = *(uint*)(q + QResult), nodes = *(uint*)(q + QResult + 4); if (nodes == 0 || nodes > 256 || segs > 64) continue;
                bool any = false; c.Ran = new long[nodes]; c.At = new double[nodes]; c.Live = new bool[nodes]; c.Load = new float[nodes]; for (uint k = 0; k < nodes; k++) { any |= Ask(q, c, OfNode, k); c.At[k] = -1; c.Live[k] = true; } if (!any) continue; // 가상 화면 장치는 엔진을 안 알려 준다
                var own = new List<uint>(); for (uint k = 0; k < segs; k++) if (Ask(q, c, OfSegment, k) && *(uint*)(q + QResult + 40) == 0) { own.Add(k); c.Total += *(ulong*)(q + QResult); } // Aperture 0 = 카드 자체 메모리
                c.Mem = own.ToArray(); cards.Add(c);
            }
        }

        void ReadGpu(double now, double dt, bool fresh)
        {
            if (gpuAt < 0 || cards.Count == 0 && now - gpuAt >= 60 || cards.Count < had && now - gpuAt >= 300 || gpuFail >= 5) { gpuAt = now; gpuFail = 0; FindCards(); had = Math.Max(had, cards.Count); }
            // 엔진 하나를 묻는 데 0.2ms쯤 걸린다. 바쁜 엔진은 매번, 한가한 엔진은 한 번에 하나씩 돌아가며 본다. 가장 바쁜 것만 보여 주므로 이걸로 충분하다.
            // 누적값은 드라이버에 따라 음수에서 시작하기도 해서 차이만 쓴다.
            bool lost = false; byte* q = stackalloc byte[QSize];
            foreach (var c in cards)
            {
                int all = c.Ran.Length, turn = c.Turn = (c.Turn + 1) % all; float most = 0; c.Ok = false;
                for (int i = 0; i < all; i++)
                {
                    if (fresh) { c.Load[i] = 0; c.At[i] = -1; }
                    if (!c.Live[i] && i != turn && i != 0) continue; // 0번은 보통 3D 엔진
                    if (!Ask(q, c, OfNode, (uint)i)) { c.At[i] = -1; c.Load[i] = 0; c.Live[i] = false; continue; }
                    c.Ok = true; long ran = *(long*)(q + QResult), d = ran - c.Ran[i]; double span = now - c.At[i]; bool first = c.At[i] < 0 || fresh || span <= 0; c.Ran[i] = ran; c.At[i] = now;
                    if (first) continue; double pct = d < 0 ? 0 : Math.Min(100, d / 1e5 / span); c.Load[i] = Ema(c.Load[i], pct, Math.Min(span, 5)); c.Live[i] = pct >= 2 || c.Load[i] >= 2;
                    most = Math.Max(most, c.Load[i]);
                }
                c.Busy = most; lost |= !c.Ok;
            }
            if (lost) gpuFail++; else gpuFail = 0; // 드라이버가 다시 켜졌거나 카드가 빠짐 → 다시 찾는다
            var was = pick; if (pick != null && !pick.Ok) pick = null;
            if (pick == null) foreach (var c in cards) if (c.Ok && (pick == null || c.Total > pick.Total)) pick = c; // 여러 개면 자체 메모리가 큰 쪽(내장 그래픽 말고)
            foreach (var c in cards) if (c.Ok && c.Busy > pick.Busy + 10) pick = c;                                  // 다른 쪽이 뚜렷이 바쁘면 그쪽
            n.HasGpu = pick != null; if (pick == null) { n.Gpu = 0; n.VramUsed = n.VramTotal = 0; return; }
            n.Gpu = pick.Busy; n.VramTotal = pick.Total; if (!fresh && pick == was && n.VramUsed > 0 && pick.Turn % 3 != 0) return; // 메모리는 천천히 바뀐다
            double used = 0; foreach (uint k in pick.Mem) if (Ask(q, pick, OfSegment, k)) used += *(ulong*)(q + QResult + 16); n.VramUsed = used;
        }

        // ---- 디스크: 쉰 시간을 뺀 나머지 ----

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);
        [DllImport("kernel32.dll")] static extern bool DeviceIoControl(IntPtr h, uint code, void* a, int an, void* b, int bn, out int got, IntPtr o);
        [DllImport("kernel32.dll")] static extern uint GetLogicalDrives();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetDriveTypeW(string root);
        const uint Performance = 0x70020, DeviceNumber = 0x2D1080;

        sealed class Drive { public string Path, Letters = ""; public long Read, Written, Idle, At; public float Busy; }
        readonly List<Drive> drives = new List<Drive>(); double diskAt = -100;

        /// <summary>열어 두면 외장 디스크를 못 뽑을 수 있어 볼 때만 연다. 권한 0 이라 디스크를 깨우거나 읽지 않는다.</summary>
        static bool Query(string path, uint code, byte* b, int n)
        {
            IntPtr h = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == (IntPtr)(-1)) return false; int got;
            try { return DeviceIoControl(h, code, null, 0, b, n, out got, IntPtr.Zero); } finally { Native.CloseHandle(h); }
        }

        void FindDrives()
        {
            byte* b = stackalloc byte[128]; var old = new List<Drive>(drives); drives.Clear(); var by = new Dictionary<int, Drive>();
            for (int i = 0; i < 16; i++)
            {
                string p = @"\\.\PhysicalDrive" + i; if (!Query(p, Performance, b, 128)) continue;
                var d = old.Find(x => x.Path == p) ?? new Drive { Path = p }; d.Letters = ""; drives.Add(d); by[i] = d;
            }
            uint have = GetLogicalDrives();
            for (int i = 0; i < 26; i++)
            {
                if ((have >> i & 1) == 0) continue; string l = (char)('A' + i) + ":"; uint t = GetDriveTypeW(l + "\\"); if (t != 2 && t != 3) continue;
                Drive d; if (Query(@"\\.\" + l, DeviceNumber, b, 12) && by.TryGetValue(*(int*)(b + 4), out d)) d.Letters += (d.Letters.Length > 0 ? " " : "") + l;
            }
        }

        void ReadDisks(double now, double dt, bool fresh)
        {
            if (now - diskAt >= 60) { diskAt = now; FindDrives(); }
            // DISK_PERFORMANCE: 읽은 양 0, 쓴 양 8, 쉰 시간 32, 잰 때 56
            byte* b = stackalloc byte[128]; double rd = 0, wr = 0; Drive top = null;
            foreach (var d in drives)
            {
                if (fresh) d.Busy = 0; if (!Query(d.Path, Performance, b, 128)) { d.At = 0; d.Busy = 0; continue; }
                long r = *(long*)b, w = *(long*)(b + 8), idle = *(long*)(b + 32), at = *(long*)(b + 56), span = at - d.At;
                if (!fresh && d.At != 0 && span > 0)
                {
                    d.Busy = Ema(d.Busy, Math.Max(0, Math.Min(100, 100 - (idle - d.Idle) * 100.0 / span)), dt);
                    if (r >= d.Read) rd += (r - d.Read) * 1e7 / span; if (w >= d.Written) wr += (w - d.Written) * 1e7 / span;
                }
                d.Read = r; d.Written = w; d.Idle = idle; d.At = at; if (top == null || d.Busy > top.Busy) top = d;
            }
            n.HasDisk = top != null; if (top == null) { n.Disk = 0; n.DiskName = ""; n.ReadBps = n.WriteBps = 0; return; }
            n.Disk = top.Busy; n.DiskName = top.Letters; if (fresh) { n.ReadBps = n.WriteBps = 0; return; }
            double k = 1 - Math.Exp(-dt / .7); n.ReadBps += (rd - n.ReadBps) * k; n.WriteBps += (wr - n.WriteBps) * k;
        }
    }

    /// <summary>최근 2분. 큰 창의 작은 그래프에 쓴다. 표본 간격이 달라도 되게 시각을 같이 적는다.</summary>
    internal sealed class Recent
    {
        public const int N = 128, Kinds = 5; public const double Span = 120;
        readonly float[][] v = new float[Kinds][]; readonly double[] at = new double[N]; int pos, count;
        public Recent() { for (int i = 0; i < Kinds; i++) v[i] = new float[N]; }
        public void Add(double now, float a, float b, float c, float d, float e) { at[pos] = now; v[0][pos] = a; v[1][pos] = b; v[2][pos] = c; v[3][pos] = d; v[4][pos] = e; pos = (pos + 1) % N; if (count < N) count++; }
        /// <summary>오래된 것부터. x 는 0(2분 전)~1(지금), 값은 %</summary>
        public int Copy(int kind, double now, float[] x, float[] y)
        {
            int n = 0; for (int i = count - 1; i >= 0; i--) { int k = (pos - 1 - i + N * 2) % N; double ago = now - at[k]; if (ago > Span) continue; x[n] = (float)(1 - ago / Span); y[n++] = v[kind][k]; }
            return n;
        }
    }
}
