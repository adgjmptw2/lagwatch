using System;
using static LagWatch.Lang;

namespace LagWatch
{
    /// <summary>되돌릴 수 없는 일을 하기 전에 창 안에서 한 번 묻는다.</summary>
    internal sealed partial class MainView
    {
        string askT, askS; Action askOk;
        public bool Asking { get { return askOk != null; } }
        public void AskBox(string title, string text, Action ok) { askT = title; askS = text; askOk = ok; if (PageChanged != null) PageChanged(); Redraw(); }
        public void AskNo() { askOk = null; if (PageChanged != null) PageChanged(); Redraw(); }

        void PaintAsk(float w, float h)
        {
            float k = A("ask", askOk != null ? 1 : 0); if (k < .01f || askT == null) return;
            if (askOk != null) Zone(0, 0, w, h, "askdim", AskNo);
            C.Fill(0, 0, w, h, Col.Hex(0, .5f * k));
            float bw = Math.Min(540, Math.Max(400, C.Measure(askS, F.Sans(15, 500)) + 56)), bh = 158, x = w / 2 - bw / 2, y = h / 2 - bh / 2 + (1 - k) * 10;
            C.PushOpacity(k);
            C.Round(x, y, bw, bh, 10, T.Sheet); C.RoundLine(x, y, bw, bh, 10, Sep, 1); if (askOk != null) Zone(x, y, bw, bh, "askbox", null);
            C.Text(askT, F.Sans(19, 700), x + 26, y + 40, T.Fg, 0, bw - 52); C.Text(askS, F.Sans(15, 500), x + 26, y + 68, T.Fg.Fade(.75f), 0, bw - 52);
            float bx = Btn("askok", Tx("확인", "OK"), x + bw - 26, y + 98, true, () => { var f = askOk; AskNo(); if (f != null) f(); });
            Btn("askno", Tx("취소", "Cancel"), bx, y + 98, false, AskNo);
            C.PopClip(IntPtr.Zero);
        }
    }
}
