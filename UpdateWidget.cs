// زر "تحديث جديد" اللي يطلع أعلى الواجهة لما تنزل نسخة أحدث

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Laqta
{
    class UpdatePill : Widget
    {
        public string NewVersion;
        public bool Busy;
        public Action Pressed;
        float hover;
        int tick;

        public override bool Interactive { get { return !Busy; } }

        public override void Click(MouseButtons button, PointF p)
        {
            if (button == MouseButtons.Left && !Busy && Pressed != null) Pressed();
        }

        public override bool Animate()
        {
            float t = Hover ? 1f : 0f;
            hover += (t - hover) * 0.3f;
            if (Busy && Visible) { tick++; return true; }   // الدائرة تدور وقت التحديث
            return Math.Abs(t - hover) > 0.01f;
        }

        public override void Paint(Graphics g)
        {
            RectangleF r = Bounds;
            // توهج خفيف حول الزر
            Theme.FillRound(g, RectangleF.Inflate(r, 3, 3), r.Height / 2f + 3, Theme.Alpha(Theme.Accent, Busy ? 20 : 45 + (int)(35 * hover)));

            Color a = Theme.Mix(Theme.Accent, Color.White, hover * 0.15f);
            Color b = Theme.Mix(Theme.Accent2, Color.White, hover * 0.15f);
            using (var path = Theme.Round(r, r.Height / 2f))
            using (var br = new LinearGradientBrush(r, a, b, 0f))
                g.FillPath(br, path);

            string label = Busy ? "جاري التحديث..." : "تحديث جديد  " + NewVersion;
            var tr = new RectangleF(r.X + 12, r.Y, r.Width - 40, r.Height);
            Theme.Draw(g, label, Theme.F(12.5f, true), Theme.OnAccent, tr, StringAlignment.Center);

            // سهم تحميل على اليمين، أو دائرة تدور وقت التحديث
            float cx = r.Right - 20, cy = r.Y + r.Height / 2f;
            using (var pen = new Pen(Theme.OnAccent, 1.8f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                if (Busy)
                    g.DrawArc(pen, cx - 6, cy - 6, 12, 12, (tick * 12) % 360, 270);
                else
                {
                    g.DrawLine(pen, cx, cy - 6, cx, cy + 3);
                    g.DrawLines(pen, new[] { new PointF(cx - 4, cy - 1), new PointF(cx, cy + 3), new PointF(cx + 4, cy - 1) });
                    g.DrawLine(pen, cx - 5, cy + 6.5f, cx + 5, cy + 6.5f);
                }
            }
        }
    }
}
