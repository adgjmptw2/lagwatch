using System;
using System.Runtime.InteropServices;
using System.Text;

namespace LagWatch
{
    /// <summary>응답하지 않는 창을 가진 프로세스. 윈도우가 적어 둔 상태만 읽고 창에는 아무것도 보내지 않는다.</summary>
    internal static class Frozen
    {
        delegate bool Each(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(Each p, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern IntPtr HungWindowFromGhostWindow(IntPtr h);
        static readonly Each each = One; static readonly StringBuilder name = new StringBuilder(16); static HashSet<int> to; static bool ghosts = true;

        public static void Find(HashSet<int> pids) { pids.Clear(); to = pids; EnumWindows(each, IntPtr.Zero); to = null; }
        static bool One(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h) || !IsHungAppWindow(h)) return true;
            // 멈춘 창은 윈도우가 허옇게 뜬 대리 창(Ghost)으로 바꿔 놓는다. 대리 창도 멈춘 것으로 나오므로 진짜 창의 주인을 찾는다
            name.Length = 0;
            if (GetClassNameW(h, name, 16) == 5 && name.ToString() == "Ghost") { if (ghosts) try { IntPtr real = HungWindowFromGhostWindow(h); if (real != IntPtr.Zero) Add(real); } catch (EntryPointNotFoundException) { ghosts = false; } }
            else Add(h);
            return true;
        }
        static void Add(IntPtr h) { uint pid; Native.GetWindowThreadProcessId(h, out pid); if (pid != 0) to.Add((int)pid); }
    }
}
