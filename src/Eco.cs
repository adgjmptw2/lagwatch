using System;
using System.Runtime.InteropServices;

namespace LagWatch
{
    /// <summary>윈도우의 효율 모드(EcoQoS). 켜면 전기를 덜 쓰는 코어와 낮은 클럭에서 돌아 게임 몫을 덜 뺏는다. 1709 이상.</summary>
    internal static class Eco
    {
        [StructLayout(LayoutKind.Sequential)] internal struct State { public uint Ver, Control, On; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessInformation(IntPtr h, int cls, ref State s, int n);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessInformation(IntPtr h, int cls, ref State s, int n);
        const int Throttling = 4; const uint Speed = 1, IgnoreTimer = 4;

        /// <summary>지금 값. Chrome처럼 스스로 켜고 끄는 프로그램이 있어 되돌릴 때 이 값으로 돌려놓는다.</summary>
        public static bool Get(IntPtr h, out State s) { s = new State { Ver = 1 }; try { return GetProcessInformation(h, Throttling, ref s, 12); } catch (EntryPointNotFoundException) { return false; } }
        public static bool Put(IntPtr h, State s) { s.Ver = 1; try { return SetProcessInformation(h, Throttling, ref s, 12); } catch (EntryPointNotFoundException) { return false; } }
        public static State With(State s, bool on) { s.Control |= Speed; s.On = on ? s.On | Speed : s.On & ~Speed; return s; }

        static int mine = -1;
        /// <summary>렉 감시 자신. 창이 없을 때만 켠다.</summary>
        public static void Self(bool on)
        {
            if (mine == (on ? 1 : 0)) return; IntPtr h = Native.GetCurrentProcess();
            bool ok = on ? Put(h, new State { Control = Speed | IgnoreTimer, On = Speed | IgnoreTimer }) || Put(h, new State { Control = Speed, On = Speed }) : Put(h, new State()); // 윈도우 10은 뒤의 것만 안다
            mine = ok ? on ? 1 : 0 : -1;
        }
    }
}
