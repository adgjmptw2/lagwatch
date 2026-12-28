using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LagWatch
{
    internal static partial class Tests
    {
        // ---- 램 속도와 주사율 ----

        static void RigTest() { SmbiosTest(); PartNoTest(); RamJudge(); HzJudge(); HideTest(); LookTest(); RigUi(); RigReal(); }

        /// <summary>SMBIOS 구조 하나: 앞부분, 글들, 끝</summary>
        static byte[] Item(int type, byte[] body, params string[] text)
        {
            var l = new List<byte> { (byte)type, (byte)(body.Length + 4), 0, 0 }; l.AddRange(body); foreach (var t in text) { l.AddRange(Encoding.ASCII.GetBytes(t)); l.Add(0); }
            if (text.Length == 0) l.Add(0); l.Add(0); return l.ToArray();
        }
        static byte[] Smb(params byte[][] items)
        {
            var l = new List<byte> { 0, 3, 5, 0, 0, 0, 0, 0 }; foreach (var i in items) l.AddRange(i); var b = l.ToArray(); BitConverter.GetBytes(b.Length - 8).CopyTo(b, 4); return b;
        }
        /// <summary>램 모듈(Type 17). len 은 구조 길이: 0x5C 3.3판, 0x22 2.7판, 0x1B 2.3판</summary>
        static byte[] Dimm(string part, int now, int mb = 8192, int type = 0x1A, int form = 9, int all = 64, int data = 64, int len = 0x5C, int speed = 2400)
        {
            var b = new byte[100]; Action<int, int> w = (at, v) => { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); };
            w(8, all); w(0x0A, data); if (mb >= 32767) { w(0x0C, 0x7FFF); w(0x1C, mb); w(0x1E, mb >> 16); } else w(0x0C, mb); b[0x0E] = (byte)form; b[0x10] = 1; b[0x12] = (byte)type; w(0x15, speed); b[0x17] = 2; b[0x1A] = 3; w(0x20, now);
            var body = new byte[len - 4]; Array.Copy(b, 4, body, 0, body.Length); return Item(17, body, "DIMM 0", "Maker", part);
        }
        static byte[] Sys1(string maker, string name) { return Item(1, new byte[] { 1, 2, 0, 0 }, maker, name); }
        static byte[] Board(string maker, string name) { return Item(2, new byte[] { 1, 2, 0, 0 }, maker, name); }
        static byte[] Chassis(int t) { return Item(3, new byte[] { 0, (byte)t, 0, 0, 0 }); }
        static readonly byte[] End = Item(127, new byte[0]);

        static void SmbiosTest()
        {
            var good = Smb(Sys1("ASRock", "B550"), Board("ASRock", "B550M Pro4"), Chassis(3 | 128), Dimm("F4-3200C16-8GVKB  ", 2133), Dimm("NO DIMM", 0, 0), Dimm("F4-3200C16-8GVKB", 2133), End); var r = Rig.Parse(good);
            Ok(r != null && r.Sticks.Count == 2 && r.Desktop && r.Board && r.Maker.Contains("ASRock") && r.Model.Contains("B550M Pro4"), "SMBIOS 읽기"); var s = r.Sticks[0]; Ok(s.Form == 9 && s.Type == 0x1A && s.Mb == 8192 && s.Now == 2133 && s.Plain && s.Part == "F4-3200C16-8GVKB", "모듈 값 " + s.Part + " " + s.Mb + " " + s.Now);
            Ok(Rig.Parse(Smb(Dimm("a", 3200, 65536), End)).Sticks[0].Mb == 65536, "32GB 넘는 모듈"); Ok(Rig.Parse(Smb(Dimm("a", 3200, 0xFFFF & 0x7FFE), End)).Sticks[0].Mb == 32766, "32GB 바로 아래");
            var kb = Dimm("a", 3200); kb[0x0C] = 0; kb[0x0D] = 0xA0; Ok(Rig.Parse(Smb(kb, End)).Sticks[0].Mb == 8, "KB로 적힌 크기"); kb[0x0C] = kb[0x0D] = 0xFF; Ok(Rig.Parse(Smb(kb, End)).Sticks[0].Mb == 0, "크기 모름");
            Ok(Rig.Parse(Smb(Dimm("a", 0xFFFF), End)).Sticks[0].Now == 0, "속도 모름"); Ok(Rig.Parse(Smb(Dimm("a", 3200, all: 72), End)).Sticks[0].Plain == false && !Rig.Parse(Smb(Dimm("a", 3200, all: 0xFFFF), End)).Sticks[0].Plain && !Rig.Parse(Smb(Dimm("a", 3200, all: 64, data: 0xFFFF), End)).Sticks[0].Plain && !Rig.Parse(Smb(Dimm("a", 3200, all: 0xFFFF, data: 0xFFFF), End)).Sticks[0].Plain && !Rig.Parse(Smb(Dimm("a", 3200, all: 32, data: 64), End)).Sticks[0].Plain && !Rig.Parse(Smb(Dimm("a", 3200, all: 0), End)).Sticks[0].Plain && !Rig.Parse(Smb(Dimm("a", 3200, all: 0, data: 0), End)).Sticks[0].Plain, "ECC이거나 폭을 모름");
            Ok(Rig.Parse(Smb(Dimm("bios", 0, 16, 9, 5), Dimm("a", 3200), End)).Sticks.Count == 1, "메인보드 플래시는 램이 아님");
            // 옛 판: 없는 칸은 모르는 것. Speed(2400)로 대신하지 않는다
            r = Rig.Parse(Smb(Dimm("F4-3200C16-8GVKB", 2133, len: 0x1B), End)); Ok(r.Sticks[0].Now == 0 && r.Sticks[0].Part == "F4-3200C16-8GVKB", "2.3판"); r = Rig.Parse(Smb(Dimm("a", 2133, len: 0x15), End)); Ok(r.Sticks[0].Part == "" && r.Sticks[0].Now == 0, "2.1판"); Ok(Rig.Parse(Smb(Dimm("a", 2133, len: 0x21), End)).Sticks[0].Now == 0 && Rig.Parse(Smb(Dimm("a", 2133, len: 0x22), End)).Sticks[0].Now == 2133, "지금 속도는 2.7판부터");
            foreach (int c in new[] { 0, 1, 2, 8, 9, 10, 11, 12, 13, 14, 17, 18, 23, 24, 25, 28, 30, 31, 32, 34, 35, 36, 9 | 128, 2 | 128, 0xFF }) Ok(!Rig.Parse(Smb(Chassis(c), End)).Desktop, "노트북·일체형이거나 모름 " + c); foreach (int c in new[] { 3, 4, 5, 6, 7, 15, 16, 3 | 128, 16 | 128 }) Ok(Rig.Parse(Smb(Chassis(c), End)).Desktop, "데스크톱 " + c);
            Ok(!Rig.Parse(Smb(Dimm("a", 3200), End)).Desktop && !Rig.Parse(Smb(Chassis(3), Chassis(9), End)).Desktop && !Rig.Parse(Smb(Item(3, new byte[1]), End)).Desktop, "섀시가 없거나 엇갈리거나 칸이 없으면 모름");
            Func<string, string, bool> named = (a, b) => Rig.Parse(Smb(Sys1("ASRock", "B550"), Board(a, b), End)).Board; Ok(named("ASRock", "B550M Pro4") && !Rig.Parse(Smb(Sys1("ASRock", "B550"), End)).Board, "메인보드를 아는지"); foreach (var x in new[] { " ", "To Be Filled By O.E.M.", "To be filled by O.E.M.", "Default string", "Unknown", "Not Applicable", "O.E.M." }) Ok(!named(x, "B550M Pro4") && !named("ASRock", x), "이름이 아닌 것 " + x);
            // 메인보드 구조가 여럿일 때: 종류 칸(0x0D)이 다른 보드라고 적힌 것은 건너뛴다
            Func<int, byte[]> plug = t => { var x = new byte[11]; x[0] = 1; x[1] = 2; x[9] = (byte)t; return Item(2, x, "Dell Inc.", "H510 Riser"); }; foreach (int t in new[] { 3, 4, 5, 6, 7, 8, 9, 11, 12, 13 }) { r = Rig.Parse(Smb(plug(t), End)); Ok(!r.Board && !r.Maker.Contains("Dell") && !r.Model.Contains("H510"), "덧붙은 보드 " + t); } foreach (int t in new[] { 0, 1, 2, 10 }) Ok(Rig.Parse(Smb(plug(t), End)).Board, "메인보드로 봄 " + t);
            r = Rig.Parse(Smb(Board("ASRock", "B550M Pro4"), plug(9), Chassis(3), Dimm("F4-3200C16-8GVKB", 2133), End)); Rig.Judge(r, false); Ok(r.Low, "덧붙은 보드의 이름으로 판단하지 않음");
            // 끝 표시: 그것까지 온전해야 믿는다
            Ok(Rig.Parse(Smb(Dimm("a", 3200))) == null && Rig.Parse(Smb()) == null, "끝 표시가 없으면 버림"); foreach (var x in new[] { new byte[] { 127 }, new byte[] { 127, 4, 0, 0 }, new byte[] { 127, 4, 0, 0, 0 }, new byte[] { 127, 3, 0, 0, 0, 0 }, new byte[] { 127, 200, 0, 0, 0, 0 }, new byte[] { 127, 4, 0, 0, 1, 0 }, new byte[] { 127, 5, 0, 0, 0, 0, 0 }, new byte[] { 127, 6, 0, 0, 0, 0, 0, 0 } }) Ok(Rig.Parse(Smb(Dimm("a", 3200), x)) == null, "끝 표시가 온전하지 않음 " + BitConverter.ToString(x)); Ok(Rig.Parse(Smb(Dimm("a", 3200), new byte[] { 127, 4, 0, 0, 0, 0 })).Sticks.Count == 1 && Rig.Parse(Smb(Dimm("a", 3200), End, new byte[9])).Sticks.Count == 1, "온전한 끝 표시");
            Ok(Rig.Parse(Smb(End)).Sticks.Count == 0 && Rig.Line(Rig.Parse(Smb(End))) == null, "램 정보 없음"); Ok(Rig.Parse(Smb(Dimm("a", 3200), End, Dimm("a", 3200))).Sticks.Count == 1, "끝 표시 뒤는 보지 않음");
            // 잘린 것과 깨진 것
            Ok(Rig.Parse(null) == null && Rig.Parse(new byte[0]) == null && Rig.Parse(new byte[7]) == null, "빈 것"); 
            // 모든 자리에서 자른다. 끝 표시가 잘려 나가므로 전체 길이를 어떻게 적었든 하나도 읽히면 안 된다
            for (int n = 8; n < good.Length; n++) { var cut = new byte[n]; Array.Copy(good, cut, n); bool raw = Rig.Parse(cut) == null; BitConverter.GetBytes(n - 8).CopyTo(cut, 4); if (!raw || Rig.Parse(cut) != null) Ok(false, "잘린 표를 읽음 " + n); } Ok(Rig.Parse(good) != null, "안 자르면 읽음");
            // 구조 사이에서 끊고 끝 표시를 붙인 것은 거기까지 그대로 읽힌다
            var part = new[] { Sys1("a", "b"), Dimm("a", 3200), Dimm("a", 3200), Dimm("a", 3200), End }; for (int n = 0; n < 4; n++) { var l = new List<byte[]>(); for (int k = 0; k < n; k++) l.Add(part[k]); l.Add(End); Ok(Rig.Parse(Smb(l.ToArray())).Sticks.Count == Math.Max(0, n - 1), "구조 " + n + "개까지"); }
            var bad = (byte[])good.Clone(); bad[9] = 0; Ok(Rig.Parse(bad) == null, "길이 0"); bad = (byte[])good.Clone(); bad[9] = 255; Rig.Parse(bad); bad = (byte[])good.Clone(); bad[4] = bad[5] = bad[6] = bad[7] = 255; Ok(Rig.Parse(bad) == null, "터무니없는 전체 길이");
            bad = Dimm("a", 3200); bad[0x1A] = 200; Ok(Rig.Parse(Smb(bad, End)).Sticks[0].Part == "", "없는 글 번호"); Ok(Rig.Parse(Smb(Item(17, new byte[8]), End)) == null, "너무 짧은 모듈");
            var rnd = new Random(5); for (int i = 0; i < 4000; i++) { bad = (byte[])good.Clone(); for (int k = 0; k < 6; k++) bad[rnd.Next(4, bad.Length)] = (byte)rnd.Next(256); try { var x = Rig.Parse(bad); if (x != null) { Rig.Judge(x, false); Rig.Line(x); } } catch (Exception ex) { Ok(false, "깨진 표 " + ex.Message); break; } } Ok(true, "깨진 표에도 안 죽음");
        }

        static void PartNoTest()
        {
            var yes4 = new[] { "F4-3200C16-8GVKB 3200", "F4-3600C16D-32GTZNC 3600", "F4-2666C19S-8GNT 2666", "f4-3200c14d-16gtz  3200", "CMK16GX4M2B3200C16 3200", "CMW32GX4M2Z3600C18 3600", "CMK32GX4M2A2666C16R 2666", "CMD16GX4M2B3000C15 3000", "KF432C16BB/8 3200", "KF436C18BBK2/32 3600", "HX432C16FB3/8 3200", "HX426C16FB2/8 2666", "HX430C15PB3/16 3000", "KF3200C16D4/8GX 3200", "KHX3200C16D4/8GX 3200", "KHX2666C15D4/8G 2666", "KF4000C19D4/8GX 4000", "BL8G32C16U4B.8FE 3200", "BL16G36C16U4RL.M8FB1 3600", "BLM8G44C19U4B.M8FE1 4400", "BLS8G4D30AESBK.M8FE 3000", "BLE8G4D26AFEA.16FAD 2666", "AX4U320038G16A-SB10 3200", "AX4U320016G16A-CBK20 3200", "AX4U2666W4G16-BRZ 2666", "AX4U360038G18A-DB10 3600", "TEAMGROUP-UD4-3200 3200" };
            var yes5 = new[] { "F5-6000J3038F16G 6000", "F5-5600J3636C16GX2-FX5 5600", "F5-6400J3239G16G 6400", "CMK32GX5M2B5600C36 5600", "CMH32GX5M2B6000Z30K 6000", "CMT64GX5M2X6600C32 6600", "KF560C36-16 6000", "KF556C40BB-16 5600", "KF552C40BBK2-32 5200", "CP16G60C36U5B.M8D1 6000", "CP32G64C38U5W 6400", "AX5U6000C3016G-DCLARBK 6000", "AX5U8000C3824G-CLARBK 8000", "TEAMGROUP-UD5-6000 6000" };
            foreach (var t in yes4) { int i = t.LastIndexOf(' '); Eq(Rig.Speed(t.Substring(0, i), 0x1A).ToString(), t.Substring(i + 1), "DDR4 " + t); Ok(Rig.Speed(t.Substring(0, i), 0x22) == 0, "세대가 다르면 모름 " + t); }
            foreach (var t in yes5) { int i = t.LastIndexOf(' '); Eq(Rig.Speed(t.Substring(0, i), 0x22).ToString(), t.Substring(i + 1), "DDR5 " + t); Ok(Rig.Speed(t.Substring(0, i), 0x1A) == 0, "세대가 다르면 모름 " + t); }
            // 이 PC의 것, 일반 제품, 노트북용, 앞뒤에 더 붙은 것, 표에 없는 속도, 잘린 것, 두 가지로 읽히는 두 자리
            foreach (var t in new[] { null, "", " ", "HKED4081CAA2F2HB1", "M378A1K43EB2-CWE", "CT8G4DFRA32A.C8FE", "CT16G48C40U5.M8A1", "HMA81GU6DJR8N-XN", "8ATF1G64AZ-3G2E1", "KVR32N22S8/8", "KF432S20IB/8", "HX432S20IB2/8", "BL8G32C16S4B.8FE", "BLS8G4S240FSD", "AX4S320038G22-", "AD4U320038G22-SGN", "TEAMGROUP-SD4-3200", "TEAMGROUP-UD4-3200X", "X-TEAMGROUP-UD4-3200", "UD4-3200", "CMSX16GX4M2A3200C22", "CMV8GX4M1A2666C18", "CM4X8GF3200C22K2", "3200 C16 Series", "PSD48G320081", "F4-3200", "F4-3200C1", "F4-3250C16-8GVKB", "F4-9999C16-8GVKB", "AF4-3200C16-8GVKB", "F4-32000C16", "F5-6000J3038F16G", "CMK16GX4M2B3200", "CMK16GX4M2B320", "KF434C16BB/8", "KHX2666C16/8G", "KHX1600C10D3/8G", "BLS8G4D240FSB", "BLM8G51C19U4B", "DDR4 3200", "XMP-3200" }) Ok(Rig.Speed(t, 0x1A) == 0, "모르는 부품 번호 " + t);
            foreach (var t in new[] { "CP16G56C46U5.M8B2", "CP16G4DFRA32A", "F5-6400R3239G16G", "F5-6000S3038F16G", "KF556S40IB-16", "CT16G56C46U5", "CMK32GX5M2B9999C40", "KF599C40-16", "TEAMGROUP-UD5-6050", "AX5S5600C4616G-", "F4-3200C16-8GVKB" }) Ok(Rig.Speed(t, 0x22) == 0, "모르는 DDR5 부품 번호 " + t);
            foreach (int g in new[] { 0, 0x18, 0x1E, 0x23 }) Ok(Rig.Speed("F4-3200C16-8GVKB", g) == 0, "다른 종류 " + g);
        }

        static Rig.Ram Rams(string part, int now, int n = 2, int type = 0x1A, string maker = "ASRock", string board = "B550M Pro4", int chassis = 3, bool battery = false, int form = 9, int all = 64)
        {
            var l = new List<byte[]> { Sys1(maker, "To Be Filled By O.E.M."), Board(maker, board), Chassis(chassis) }; for (int i = 0; i < n; i++) l.Add(Dimm(part, now, type: type, form: form, all: all)); l.Add(End); var r = Rig.Parse(Smb(l.ToArray())); Rig.Judge(r, battery); return r;
        }
        static void RamJudge()
        {
            const string g4 = "F4-3200C16-8GVKB", g5 = "F5-6000J3038F16G"; var r = Rams(g4, 2133); Ok(r.Low && r.Now == 2133 && r.Rated == 3200, "2133으로 도는 3200"); Eq(r.Sig, "2133/3200", "숨길 때 쓰는 값"); Eq(Rig.Line(r), "DDR4 2133MT/s, 8GB×2", "램 줄");
            Ok(Rams(g4, 2133, 1).Low && Rams(g4, 2666).Low && Rams(g4, 2400).Low && Rams(g5, 4800, type: 0x22).Low && Rams("F5-5600J3636C16G", 4800, type: 0x22).Low, "느린 것");
            Ok(!Rams(g4, 3200).Low && !Rams(g4, 3600).Low && !Rams(g4, 2933).Low && !Rams("F4-3600C16-8GTZNC", 3200).Low && !Rams("F5-5200J4040A16G", 4800, type: 0x22).Low, "제 속도이거나 차이가 작음"); Ok(Rams("F4-3000C15-8GVKB", 2608).Low && !Rams("F4-3000C15-8GVKB", 2609).Low, "15%부터");
            // 절반으로 적는 펌웨어
            foreach (var p in new[] { "F4-3200C16-8GVKB 1600", "F4-3600C16-8GTZNC 1800", "F4-4266C19-8GTZ 2133", "F4-4400C19-8GTZ 2200", "F4-4400C19-8GTZ 2133", "F4-4800C19-8GTZ 2133", "F4-4266C19-8GTZ 2200", "F5-8000J3848H16G 3600", "F5-6000J3038F16G 3000", "F5-7200J3445G16G 3600", "F5-8000J3848H16G 4000" }) { int i = p.IndexOf(' '); r = Rams(p.Substring(0, i), int.Parse(p.Substring(i + 1)), type: p[1] == '5' ? 0x22 : 0x1A); Ok(!r.Low && r.Now == 0, "절반 " + p); Ok(!Rig.Line(r).Contains("MT/s"), "모르는 속도는 안 적음 " + Rig.Line(r)); }
            Ok(Rams("F4-4000C18-8GTZ", 2133).Low && Rams("F4-5000C19-8GTZ", 2133).Low && Rams("F4-4400C19-8GTZ", 2666).Low, "절반일 수 없는 것"); Ok(!Rams(g4, 0).Low, "지금 속도를 모름"); Eq(Rig.Line(Rams(g4, 0)), "DDR4 8GB×2", "속도 없이");
            Ok(!Rams(g4, 2133, 3).Low && !Rams(g4, 2133, 4).Low && !Rams(g5, 4800, 4, 0x22).Low, "셋 넘게 꽂음"); Ok(!Rams("HKED4081CAA2F2HB1", 2133).Low, "제품 속도를 모름"); Ok(!Rams(g4, 2133, form: 0x0D).Low && !Rams(g4, 2133, form: 2).Low && !Rams(g4, 2133, all: 72).Low, "DIMM이 아니거나 ECC"); Ok(!Rams(g4, 2133, battery: true).Low && !Rams(g4, 2133, chassis: 9).Low && !Rams(g4, 2133, chassis: 13).Low, "배터리, 노트북, 일체형");
            foreach (var m in new[] { "Dell Inc.", "HP", "Hewlett-Packard", "LENOVO", "Alienware", "SAMSUNG ELECTRONICS CO., LTD.", "LG Electronics", "Acer", "FUJITSU CLIENT COMPUTING LIMITED", "Microsoft Corporation", "VMware, Inc.", "QEMU", "Parallels Software International Inc." }) Ok(!Rams(g4, 2133, maker: m).Low, "완제품·가상 머신 " + m);
            foreach (var m in new[] { "Micro-Star International Co., Ltd.", "ASUSTeK COMPUTER INC.", "Gigabyte Technology Co., Ltd.", "HPX Boards", "BIOSTAR Group", "MACER" }) Ok(Rams(g4, 2133, maker: m).Low, "조립 PC " + m);
            foreach (var x in new[] { " ", "To Be Filled By O.E.M." }) Ok(!Rams(g4, 2133, maker: x).Low && !Rams(g4, 2133, board: x).Low, "메인보드를 모름 " + x); foreach (int c in new[] { 0, 1, 2 }) Ok(!Rams(g4, 2133, chassis: c).Low, "섀시를 모름 " + c);
            foreach (var b in new[] { "VirtualBox", "Virtual Machine", "Standard PC (KVM)", "H110M-K", "PRIME B460M-A", "B365M DS3H", "H310M-E R2.0", "MAG H410M PRO", "H510M H", "B360-F GAMING" }) Ok(!Rams(g4, 2133, board: b).Low, "못 켜는 보드 " + b); foreach (var b in new[] { "B550M Pro4", "Z390-A PRO", "H610M-H2/M.2", "PRIME B660M-A", "B450 TOMAHAWK", "X570" }) Ok(Rams(g4, 2133, board: b).Low, "켤 수 있는 보드 " + b);
            foreach (var b in new[] { "H610M-H2/M.2", "PRIME H810M-A" }) { Ok(Rams(g4, 2133, board: b).Low && Rams(g4, 2666, board: b).Low && Rams("F4-3600C16-8GTZNC", 2400, board: b).Low, "정해진 속도보다도 낮음 " + b); Ok(!Rams("F4-3600C16-8GTZNC", 2933, board: b).Low && !Rams("F4-4000C18-8GTZ", 3200, board: b).Low, "더 못 올림 " + b); Ok(!Rams(g5, 4800, type: 0x22, board: b).Low && !Rams("F5-8000J3848H16G", 4800, type: 0x22, board: b).Low, "DDR5는 말하지 않음 " + b); }
            Ok(Rams("F4-3600C16-8GTZNC", 2933).Low && Rams("F4-4000C18-8GTZ", 3200).Low, "다른 보드는 그대로");
            // 서로 다른 것
            Func<byte[], byte[], Rig.Ram> two = (a, b) => { var x = Rig.Parse(Smb(Board("ASRock", "B550M Pro4"), Chassis(3), a, b, End)); Rig.Judge(x, false); return x; }; Ok(two(Dimm(g4, 2133), Dimm(g4, 2133)).Low, "같은 것 둘"); Ok(!two(Dimm(g4, 2133), Dimm("F4-3600C16-8GTZNC", 2133)).Low && !two(Dimm(g4, 2133), Dimm(g4, 2133, 16384)).Low && !two(Dimm(g4, 2133), Dimm(g4, 2400)).Low && !two(Dimm(g4, 2133), Dimm(g4, 2133, type: 0x22)).Low && !two(Dimm(g4, 2133), Dimm(g4, 2133, form: 0x0D)).Low, "섞어 꽂음");
            r = two(Dimm(g4, 2133), Dimm("x", 2133, 16384)); Eq(Rig.Line(r), "DDR4 2133MT/s, 24GB (2개)", "섞인 용량"); Eq(Rig.Line(two(Dimm(g4, 2133), Dimm(g4, 2400))), "DDR4 8GB×2", "속도가 서로 다르면 안 적음"); Eq(Rig.Line(two(Dimm("a", 0, type: 2), Dimm("a", 0, type: 2))), "8GB×2", "종류를 모름"); Eq(Rig.Line(two(Dimm("a", 6400, 2048, 0x23, 0x10), Dimm("a", 6400, 2048, 0x23, 0x10))), "LPDDR5 6400MT/s, 2GB×2", "온보드"); Ok(Rig.Line((Rig.Ram)null) == null, "못 읽음");
            r = Rams("HKED4081CAA2F2HB1", 3200); Ok(!r.Low && r.Rated == 0, "이 PC와 같은 모양"); Eq(Rig.Line(r), "DDR4 3200MT/s, 8GB×2", "이 PC와 같은 줄");
        }

        static Rig.Screen Hz(int now, int max, bool battery = false, bool remote = false, bool dynamic = false, bool far = false, int others = 0, bool known = true) { var s = new Rig.Screen { Name = "x", Now = new Rig.Mode { W = 1920, H = 1080, Bits = 32, Hz = now }, Max = max, Battery = battery, Remote = remote, Dynamic = dynamic, Far = far, Others = others, Known = known }; Rig.Judge(s); return s; }
        static void HzJudge()
        {
            foreach (var p in new[] { new[] { 60, 144 }, new[] { 59, 144 }, new[] { 60, 100 }, new[] { 60, 120 }, new[] { 75, 144 }, new[] { 120, 240 }, new[] { 144, 240 }, new[] { 100, 130 } }) Ok(Hz(p[0], p[1]).Low, "낮게 맞춰짐 " + p[0] + "/" + p[1]);
            foreach (var p in new[] { new[] { 60, 60 }, new[] { 59, 60 }, new[] { 60, 75 }, new[] { 60, 99 }, new[] { 120, 144 }, new[] { 143, 144 }, new[] { 239, 240 }, new[] { 144, 165 }, new[] { 200, 240 }, new[] { 100, 129 }, new[] { 144, 60 }, new[] { 0, 144 }, new[] { 1, 144 }, new[] { 60, 0 } }) Ok(!Hz(p[0], p[1]).Low, "말하지 않음 " + p[0] + "/" + p[1]);
            Ok(!Hz(60, 144, battery: true).Low && !Hz(60, 144, remote: true).Low && !Hz(60, 144, dynamic: true).Low && !Hz(60, 144, far: true).Low, "배터리, 원격, 동적, 무선·가상"); Ok(!Hz(60, 144, known: false).Low, "연결 상태를 모르면 말하지 않음"); Eq(Rig.Line(Hz(60, 144, known: false, others: 1)), "1920×1080 60Hz · 외 1대", "모르면 최대를 안 적음"); Ok(Hz(60, 144, known: false).Gap && Hz(60, 144, dynamic: true).Gap && !Hz(60, 60).Gap && !Hz(60, 144, battery: true).Gap, "연결 상태를 다시 볼 것");
            var ghost = new Rig.Screen { Name = "없는 모니터", Now = new Rig.Mode { W = 1920, H = 1080, Bits = 32, Hz = 60 } }; Rig.Scan(ghost, Hz(60, 144)); Ok(ghost.Max == 144 && ghost.Gap && !ghost.Known && !ghost.Low, "연결에서 못 찾은 모니터");
            Ok(!Hz(60, 0).Gap && !Hz(60, 0).Low, "최대를 모르면 말하지 않음"); Eq(Rig.Line(Hz(60, 0)), "1920×1080 60Hz", "최대를 모르면 안 적음");
            // 연결 72바이트: 연결 방식 36, 쓸 수 있는지 60, 깃발 68
            unsafe
            {
                byte* v = stackalloc byte[72]; for (int k = 0; k < 72; k++) v[k] = 0; IntPtr at = (IntPtr)v; Func<int, int, int, Rig.Screen> link = (way, there, fl) => { byte* a = (byte*)at; *(int*)(a + 36) = way; *(int*)(a + 60) = there; *(int*)(a + 68) = fl; var x = Hz(60, 144, known: false); Rig.Link(x, a); Rig.Judge(x); return x; };
                Ok(link(5, 1, 9).Low && link(10, 1, 1).Low && link(-1, 1, 1).Low, "HDMI, DP, 기타"); Ok(!link(5, 0, 9).Known && !link(5, 0, 9).Low && !link(15, 0, 0x11).Far, "모니터가 빠진 길은 모르는 것"); foreach (int way in new[] { 15, 16, 17 }) Ok(link(way, 1, 1).Known && link(way, 1, 1).Far && !link(way, 1, 1).Low, "무선·가상 " + way); Ok(link(5, 1, 0x11).Dynamic && !link(5, 1, 0x11).Low && !link(5, 1, 8).Dynamic, "동적 새로 고침");
            }
            Eq(Rig.Page(19045), "ms-settings:display-advanced", "윈도우 10 설정"); Eq(Rig.Page(22000), "ms-settings:advanceddisplay", "윈도우 11 설정"); Eq(Rig.Page(26300), "ms-settings:advanceddisplay", "윈도우 11 설정");
            // 드라이버가 채웠다고 한 칸: 색 0x40000, 너비 0x80000, 높이 0x100000, 주사율 0x400000. 방향과 깃발 칸은 없어도 된다
            unsafe { byte* v = stackalloc byte[220]; for (int k = 0; k < 220; k++) v[k] = 0; *(int*)(v + 168) = 32; *(int*)(v + 172) = 1920; *(int*)(v + 176) = 1080; *(int*)(v + 184) = 144; foreach (int fl in new[] { 0x207C00A0, 0x007C0080, 0x5C0000 }) { *(int*)(v + 72) = fl; var x = Rig.From(v); Ok(x.Hz == 144 && x.W == 1920 && x.H == 1080 && x.Bits == 32, "채운 칸 " + fl.ToString("x")); } foreach (int fl in new[] { 0, 0x1C0000, 0x4C0000, 0x540000, 0x580000, 0x207800A0 & ~0x400000 }) { *(int*)(v + 72) = fl; Ok(Rig.From(v).Hz == 0, "덜 채운 칸 " + fl.ToString("x")); } }
            var now = new Rig.Mode { W = 1920, H = 1080, Bits = 32, Hz = 60 }; Func<int, int, int, int, int, int, Rig.Mode> md = (w, h, bits, turn, fl, hz) => new Rig.Mode { W = w, H = h, Bits = bits, Turn = turn, Flags = fl, Hz = hz };
            var all = new List<Rig.Mode> { now, md(1280, 720, 32, 0, 0, 240), md(1920, 1200, 32, 0, 0, 200), md(1920, 1080, 16, 0, 0, 180), md(1920, 1080, 32, 1, 0, 170), md(1920, 1080, 32, 0, 2, 165), md(1920, 1080, 32, 0, 0, 75), md(1920, 1080, 32, 0, 0, 144), md(1920, 1080, 32, 0, 0, 120) };
            Ok(Rig.Best(now, all) == 144, "해상도·색·방향이 같고 비월주사가 아닌 것만"); Ok(Rig.Best(now, new List<Rig.Mode>()) == 0 && Rig.Best(now, all.GetRange(1, 5)) == 0, "목록이 비거나 지금 해상도가 없으면 모름"); Ok(Rig.Best(now, new List<Rig.Mode> { md(1920, 1080, 32, 0, 0, 50) }) == 60, "지금 값보다 낮은 것만 있으면 지금 값"); now.Hz = 1; Ok(Rig.Best(now, all) == 0, "기본값은 모르는 것");
            Eq(Rig.Line(Hz(60, 60)), "1920×1080 60Hz", "모니터 줄"); Eq(Rig.Line(Hz(60, 144, others: 1)), "1920×1080 60Hz (최대 144Hz) · 외 1대", "최대와 다른 모니터"); Eq(Rig.Line(Hz(143, 144)), "1920×1080 143Hz", "표기 차이"); Eq(Rig.Line(Hz(60, 144, dynamic: true)), "1920×1080 60Hz (동적)", "동적"); Eq(Rig.Line(Hz(60, 144, far: true)), "1920×1080 60Hz", "무선·가상"); Eq(Rig.Line(Hz(1, 0)), "1920×1080", "모르면 해상도만"); Ok(Rig.Line(Hz(60, 144, remote: true)) == null && Rig.Line((Rig.Screen)null) == null, "원격이면 뺌");
            var a = Hz(60, 144); Eq(a.Sig, "1920x1080@60/144", "숨길 때 쓰는 값"); Ok(a.Same(Hz(60, 0)) && !a.Same(null) && !a.Same(Hz(144, 144)) && !a.Same(Hz(60, 144, battery: true)) && !a.Same(Hz(60, 144, others: 1)), "다시 훑을 때"); var swap = Hz(60, 144); swap.Id = "MONITOR\\ABC1234"; Ok(!a.Same(swap) && !swap.Same(a), "다른 모니터로 바꿔 꽂음");
        }

        static void HideTest()
        {
            string f = Path.Combine(Tmp, "hide.txt"); var s = new Settings(f); Ok(s.HideRam == "" && s.HideHz == "", "처음에는 없음"); s.Hide("ram:2133/3200"); s.Hide("hz:1920x1080@60/144"); s.Hide("else:1"); s.Save(); string t = File.ReadAllText(f); Ok(t.Contains("\nhide=ram:2133/3200\n") && t.Contains("\nhide=hz:1920x1080@60/144\n") && !t.Contains("else"), "저장 모양");
            s = new Settings(f); Ok(s.HideRam == "2133/3200" && s.HideHz == "1920x1080@60/144", "다시 읽기"); s.Hide("hz:2560x1440@60/165"); s.Save(); t = File.ReadAllText(f); Ok(t.IndexOf("hide=hz:") == t.LastIndexOf("hide=hz:") && new Settings(f).HideHz == "2560x1440@60/165", "같은 종류는 하나만"); s.Hide("hz:"); s.Hide("ram:"); s.Save(); Ok(!File.ReadAllText(f).Contains("hide="), "다시 알리면 지움");
            // 누르는 대로: 숨기면 빠지고, 값이 바뀌거나 다시 알리기를 누르면 나온다
            var set = new Settings(f); var m = new Monitor(set, new EventLog(null)); m.Step(); var d = new Doctor(m, null) { Ram = Rams("F4-3200C16-8GVKB", 2133), Screen = Hz(60, 144) }; Func<string, bool> has = k => d.Find(m.Now).Exists(c => c.Key == k);
            Ok(has("*xmp") && has("*hz"), "둘 다 알림"); var l = d.Find(m.Now); var hz = l.Find(c => c.Key == "*hz"); Ok(hz.Level == 1 && hz.Acts.Count == 2 && hz.Acts[0].Id == "display" && hz.Acts[0].Main && !hz.Acts[1].Main, "주사율 단추"); var ram = l.Find(c => c.Key == "*xmp"); Ok(ram.Acts.Count == 1 && !ram.Acts[0].Main, "램은 숨기기만, 작은 창에는 단추 없음");
            string say = d.Do(hz.Acts[1].Id); Ok(say.Length > 0 && !Doctor.Failed && !has("*hz") && has("*xmp") && new Settings(f).HideHz == "1920x1080@60/144", "주사율 숨김 " + say); d.Do(ram.Acts[0].Id); Ok(!has("*xmp") && new Settings(f).HideRam == "2133/3200", "램 숨김"); d.Screen = Hz(60, 165); Ok(has("*hz"), "최대가 달라지면 다시"); d.Screen = Hz(60, 144); Ok(!has("*hz"), "같은 값이면 그대로"); d.Do("show:hz"); d.Do("show:ram"); Ok(has("*hz") && has("*xmp") && new Settings(f).HideHz == "", "다시 알리기");
            // 게임 중에는 주사율을 말하지 않는다(게임 전에 본 값)
            m.Game = new Proc(); var play = d.Find(m.Now); m.Game = null; Ok(!play.Exists(c => c.Key == "*hz") && play.Exists(c => c.Key == "*xmp") && has("*hz"), "게임 중에는 주사율만 뺌");
            // 다른 손볼 것보다 뒤에
            string key = null, label = null; foreach (var g in Snap.Take(m).Groups) if (g.Key != "win" && g.Key != "lagwatch" && !g.IsGame) { key = g.Key; label = g.Label; break; }
            d.Growing = new List<Growth> { new Growth { Key = key, Label = label, First = 100, Last = 200, Hours = 3 } }; d.Background = new List<Bg> { new Bg { Key = "none", Label = "none", Avg = 9, Max = 10 } }; l = d.Find(m.Now); int i0 = l.FindIndex(c => c.Key == "*hz"), i1 = l.FindIndex(c => c.Key == "*xmp"); Ok(i0 >= 0 && i1 == i0 + 1, "주사율 다음 램"); for (int i = 0; i < l.Count; i++) if (l[i].Level >= 1 && l[i].Key[0] != '*') Ok(i < i0, "손볼 것이 먼저 " + l[i].Title);
            d.Dispose(); File.Delete(f);
        }

        /// <summary>언제 다시 보나: 게임 중에는 안 보고, 평소 60초, 알림을 보고 있으면 3초, 윈도우가 알려 주면 바로</summary>
        static void LookTest()
        {
            bool full = false; int asked = 0; var m = new Monitor(new Settings(null), new EventLog(null)); m.Step(); m.Visible = false; var d = new Doctor(m, null) { Full = () => { asked++; return full; } }; Func<bool> told = () => { var l = new List<Cause>(); d.AddRig(l); return l.Exists(c => c.Key == "*hz"); };
            if (Rig.Peek() == null) { d.LookRig(0, 0); Ok(d.Screen == null && !told(), "모니터를 못 읽으면 말하지 않음"); Console.WriteLine("  주 모니터를 못 읽어 다시 보기 시험을 건너뜀"); d.Dispose(); return; }
            d.LookRig(0, 9); Ok(d.Screen == null, "게임 중에 켜면 안 봄"); d.LookRig(1, 0); var real = d.Screen; Ok(real != null && real.Name != "x", "게임이 끝나면 봄"); if (real == null) { d.Dispose(); return; }
            var old = Hz(60, 144); d.Screen = old; d.LookRig(60, 0); Ok(d.Screen == old, "60초가 안 됨"); d.LookRig(62, 0); Ok(d.Screen != old && d.Screen.Sig == real.Sig, "60초가 지남");
            d.Screen = old; m.Visible = true; d.LookRig(64, 0); Ok(d.Screen == old, "3초가 안 됨"); d.LookRig(65, 0); Ok(d.Screen != old, "알림을 보는 중이면 3초"); m.Visible = false;
            d.Screen = old; d.LookRig(66, 9); Ok(d.Screen == old, "게임 중에는 안 봄"); d.LookRig(67, 0); Ok(d.Screen != old, "게임이 끝나면 60초를 기다리지 않음"); d.Screen = old; d.LookRig(68, 0); Ok(d.Screen == old, "그 뒤로는 다시 60초");
            d.ScreenMoved = 1; d.LookRig(69, 9); d.LookRig(70, 9); Ok(d.Screen == old && d.ScreenMoved == 1, "게임 중에 온 알림은 남겨 둠"); d.LookRig(71, 0); Ok(d.Screen != old && d.ScreenMoved == 0, "볼 수 있게 되면 바로 보고 지움");
            // 등록 안 된 전체 화면 게임: 볼 때가 아니어도 알림을 가리고, 끝나면 바로 다시 본다
            d.Screen = old; d.LookRig(72, 0); Ok(told() && d.Screen == old, "평소에는 알림"); full = true; d.LookRig(73, 0); Ok(!told() && d.Screen == old, "전체 화면이면 가림"); d.ScreenMoved = 1; d.LookRig(74, 0); Ok(!told() && d.Screen == old && d.ScreenMoved == 1, "그동안은 안 보고 알림은 남겨 둠"); full = false; d.LookRig(75, 0); Ok(d.Screen != old && d.ScreenMoved == 0, "끝나면 바로 봄"); d.Screen = old; Ok(told(), "끝나면 다시 알림");
            full = true; d.LookRig(76, 0); Ok(!told(), "다시 가림"); full = false; d.LookRig(77, 0); Ok(d.Screen != old, "윈도우 알림이 없어도 끝나면 바로 봄");
            d.Screen = Hz(60, 60); asked = 0; d.LookRig(78, 0); d.LookRig(79, 0); Ok(asked == 0, "가릴 것도 볼 때도 아니면 묻지 않음"); d.Screen = old; m.Set.Hide("hz:" + old.Sig); d.LookRig(80, 0); Ok(asked == 0, "숨긴 알림이면 묻지 않음"); m.Set.Hide("hz:"); d.LookRig(81, 0); Ok(asked == 1 && d.Screen == old, "알림이 있으면 물어봄");
            // 모드는 그대로인데 연결 상태만 달라진 것: 최대는 다시 훑지 않고(가짜 999가 남음) 상태만 다시 읽는다
            Func<int, bool, Rig.Screen> copy = (max, far) => { var x = Rig.Peek(); x.Max = max; x.Known = true; x.Far = far; Rig.Judge(x); return x; };
            if (real.Known && real.Now.Hz > 1 && !real.Battery && !real.Remote)
            {
                var was = copy(999, !real.Far); d.Screen = was; d.LookRig(200, 0); var got = d.Screen; Ok(got != was && got.Max == 999 && got.Known && got.Far == real.Far && got.Dynamic == real.Dynamic && got.Low == (!real.Far && !real.Dynamic), "연결 상태만 다시 읽음");
                was = copy(999, false); d.Screen = was; d.ScreenMoved = 1; d.LookRig(201, 0); Ok(d.Screen.Max == real.Max, "알림이 오면 모드까지 다시 훑음");
                was = copy(999, false); was.Id = "MONITOR\\ABC1234"; d.Screen = was; d.LookRig(262, 0); Ok(d.Screen.Max == real.Max && d.Screen.Id == real.Id, "모니터를 바꿔 꽂으면 알림이 없어도 다시 훑음"); was = copy(0, false); d.Screen = was; d.LookRig(323, 0); Ok(d.Screen != was && d.Screen.Max == real.Max, "최대를 못 읽었으면 다시 훑음");
            }
            var same = copy(real.Now.Hz, false); d.Screen = same; d.LookRig(400, 0); if (real.Now.Hz > 1) Ok(d.Screen == same, "알릴 것이 없으면 아무것도 다시 안 읽음"); if (Rig.ReadRam() != null) { for (int i = 0; i < 100 && d.Ram == null; i++) System.Threading.Thread.Sleep(20); Ok(d.Ram != null, "램은 뒤에서 읽음"); } d.Dispose();
        }

        /// <summary>요약 탭: 알림, "이 PC" 두 줄, 자리가 모자랄 때, 다시 알리기. 새 글은 모두 글꼴에 있는 글자로</summary>
        static void RigUi()
        {
            var m = new Monitor(new Settings(null), new EventLog(null)); m.Step(); var d = new Doctor(m, null) { Ram = Rams("F4-3200C16-8GVKB", 2133), Screen = Hz(60, 144) }; m.Set.Hide("hz:1920x1080@60/144");
            Func<MainView, int, string> find = (v, h) => { string all = ""; for (int y = 60; y < h; y += 6) { v.MouseMove(1010, y); if (v.Hover != null && !all.Contains(v.Hover)) all += v.Hover + " "; } v.MouseLeave(); return all; };
            using (var v = new MainView(d) { Still = true })
            {
                v.Refresh(); v.Go(MainView.Sum); d.Causes = new List<Cause>(); v.Draw(1080, 720, 1); Ok(find(v, 720).Contains("rig-hz") && !find(v, 720).Contains("rig-ram"), "숨긴 것에만 다시 알리기 " + find(v, 720));
                m.Set.Hide("ram:2133/3200"); v.Draw(1080, 720, 1); Ok(find(v, 720).Contains("rig-ram"), "둘 다"); v.Draw(1080, 280, 1); Ok(!find(v, 280).Contains("rig-"), "자리가 모자라면 통째로 없음"); v.Draw(1080, 312, 1); Ok(find(v, 312).Contains("rig-ram") && find(v, 312).Contains("rig-hz"), "딱 맞으면 둘 다");
                for (int i = 0; i < 6; i++) d.Causes.Add(new Cause { Key = "k" + i, Level = 1, Title = "시험", Why = "시험" }); for (int i = 0; i < 3; i++) d.Fix.Rules.Add(new Rule { Key = "k" + i, Label = "시험", Cores = 2 }); v.Draw(1080, 720, 1); Ok(!find(v, 720).Contains("rig-"), "목록이 가득 차면 없음"); d.Fix.Rules.Clear();
                d.Ram = null; d.Screen = null; d.Causes = new List<Cause>(); v.Draw(1080, 720, 1); Ok(!find(v, 720).Contains("rig-"), "못 읽으면 없음");
            }
            // 제목의 개수, 작은 창의 단추, 요약 탭의 숨기기
            m.Set.Hide("hz:"); m.Set.Hide("ram:"); var both = new List<Cause> { Rig.Tell(Hz(60, 144)), Rig.Tell(Rams("F4-3200C16-8GVKB", 2133)) }; Eq(MainView.Head(both), "손볼 것 2개", "제목"); Eq(MainView.Head(both.GetRange(0, 1)), "손볼 것 1개", "하나만"); d.Causes = both;
            using (var p = new PanelView(d) { Still = true }) { p.Refresh(); p.Draw(500, 808, 1); string all = ""; for (int x = 60; x < 450; x += 10) for (int y = 0; y < 808; y += 6) { p.MouseMove(x, y); if (p.Hover != null && !all.Contains(p.Hover + " ")) all += p.Hover + " "; if (p.Hover == "qb0" && !p.Clickable(x, y)) all += "못 누름 "; } Ok(all.Contains("qb0 ") && !all.Contains("qb1 ") && !all.Contains("못 누름"), "작은 창은 주사율에만 단추 " + all); }
            using (var v = new MainView(d) { Still = true })
            {
                d.Screen = Hz(60, 144); v.Refresh(); v.Go(MainView.Sum); v.Draw(960, 640, 1); float bx = 960, by = 0; for (int x = 500; x < 930; x += 4) for (int y = 130; y < 270; y += 4) { v.MouseMove(x, y); if (v.Hover == "sa0-0" && x < bx) { bx = x; by = y; } } Ok(bx < 900, "설정 단추 " + bx);
                foreach (var big in new[] { Hz(60, 144), new Rig.Screen { Now = new Rig.Mode { W = 3840, H = 2160, Hz = 60 }, Max = 240 }, new Rig.Screen { Now = new Rig.Mode { W = 5120, H = 1440, Hz = 120 }, Max = 240 } }) { float wide = v.C.Measure(Rig.Tell(big).Why, LagWatch.F.Sans(14, 500)); Ok(74 + wide <= bx - 12, "가장 좁은 창에서도 안 잘림 " + wide + " / " + (bx - 86)); }
                float hx = 0, hy = 0; for (int x = 500; x < 930; x += 4) { v.MouseMove(x, by); if (v.Hover == "sa0-1") { hx = x; hy = by; } } Ok(hx > 0 && v.Click(hx, hy), "숨기기를 누름"); for (int i = 0; i < 200 && m.Set.HideHz == ""; i++) System.Threading.Thread.Sleep(20); Eq(m.Set.HideHz, "1920x1080@60/144", "누르면 숨김"); System.Threading.Thread.Sleep(100);
            }
            D2.Shutdown();
            var enc = Encoding.GetEncoding(51949, new EncoderExceptionFallback(), new DecoderExceptionFallback()); Func<string, bool> fits = s => { try { enc.GetBytes(s); return true; } catch (EncoderFallbackException) { return false; } }; Ok(!fits("뷁") && fits("램"), "글자표 확인");
            var texts = new List<string> { "이 PC", "모니터", "다시 알리기", "설정을 열지 못함", "숨김 (설정이 바뀌면 다시 알림)" }; // 화면에 바로 적는 것
            foreach (var c in new[] { Rig.Tell(Rams("F4-3200C16-8GVKB", 2133)), Rig.Tell(Hz(60, 144)) }) { texts.AddRange(new[] { c.Title, c.Short, c.Why, c.ShortWhy }); foreach (var a in c.Acts) { texts.Add(a.Label); texts.Add(a.Short); } }
            texts.Add(Rig.Line(Rams("F4-3200C16-8GVKB", 2133))); texts.Add(Rig.Line(Hz(60, 144, others: 1))); texts.Add(Rig.Line(Hz(60, 144, dynamic: true))); var mix = Rig.Parse(Smb(Dimm("a", 0), Dimm("a", 0, 16384), End)); texts.Add(Rig.Line(mix)); foreach (var t in texts) Ok(fits(t), "글꼴에 있는 글자 " + t); d.Dispose();
        }

        /// <summary>이 PC에서 실제로 읽기. 값은 PC마다 달라 말이 되는지만 본다</summary>
        static void RigReal()
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); var r = Rig.ReadRam(); double t0 = w.Elapsed.TotalMilliseconds;
            if (r == null || r.Sticks.Count == 0) { Ok(Rig.Line(r) == null && (r == null || !r.Low), "램을 못 읽으면 말하지 않음"); Console.WriteLine("  펌웨어 표에서 램을 못 읽어 건너뜀"); }
            else { Ok(Rig.Line(r) != null, "실제 램"); foreach (var s in r.Sticks) Console.WriteLine("  램 {0}MB 종류 {1:x} 모양 {2:x} 지금 {3} ECC 아님 {4} [{5}] 제품 {6}", s.Mb, s.Type, s.Form, s.Now, s.Plain, s.Part, r.Rated); Console.WriteLine("  {0}, 메인보드를 앎 {1}, 데스크톱 {2}, 램 알림 {3}, {4:F1}ms", Rig.Line(r), r.Board, r.Desktop, r.Low, t0); }
            w.Restart(); var c = Rig.Peek(); double t1 = w.Elapsed.TotalMilliseconds; if (c == null) { Console.WriteLine("  주 모니터를 못 읽어 건너뜀"); return; }
            w.Restart(); Rig.Scan(c); double t2 = w.Elapsed.TotalMilliseconds; Ok(c.Now.W > 0 && c.Now.H > 0 && c.Same(Rig.Peek()), "실제 모니터 " + c.Sig);
            var md = Rig.Modes(c.Name); int here = 0; foreach (var x in md) if (x.W == c.Now.W && x.H == c.Now.H && x.Bits == c.Now.Bits && x.Turn == c.Now.Turn && (x.Flags & 2) == 0 && x.Hz > 1) here++;
            if (here == 0 || c.Now.Hz <= 1) { Ok(c.Max == 0 && !c.Low, "모드를 못 읽으면 말하지 않음"); Console.WriteLine("  지금 해상도의 모드를 못 읽음 ({0}개 가운데 {1}개, 지금 {2}Hz)", md.Count, here, c.Now.Hz); } else Ok(c.Max >= c.Now.Hz, "지금 해상도의 최대 " + c.Sig);
            if (!c.Known) { Ok(!c.Low, "연결 상태를 모르면 말하지 않음"); Console.WriteLine("  연결 상태를 못 읽음"); }
            w.Restart(); for (int i = 0; i < 50; i++) Rig.Scan(new Rig.Screen { Name = c.Name, Now = c.Now }, c); double t4 = w.Elapsed.TotalMilliseconds / 50; w.Restart(); for (int i = 0; i < 50; i++) Rig.Peek(); double t3 = w.Elapsed.TotalMilliseconds / 50; Ok(t3 < 10, "가볍게 보기 " + t3);
            Console.WriteLine("  {0} {1} [{2}]: {3}, 주사율 알림 {4}, 동적 {5}, 무선·가상 {6}, 모드 {7}개(지금 해상도 {8}개)", c.Name, c.Sig, c.Id, Rig.Line(c), c.Low, c.Dynamic, c.Far, md.Count, here); Console.WriteLine("  지금 모드 {0:F2}ms(되풀이 {1:F2}ms), 연결 상태만 {2:F2}ms, 모두 훑기 {3:F1}ms", t1, t3, t4, t2);
        }
    }
}
