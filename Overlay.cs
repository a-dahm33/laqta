// شاشة التحديد: كليك = تصوير النافذة، سحب = تحديد منطقة، Esc أو كليك يمين = إلغاء

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Laqta
{
    class CaptureOverlay : Form
    {
        readonly Bitmap shot;      // الصورة الأصلية
        readonly Bitmap bright;    // نسخة سريعة الرسم
        readonly Bitmap dim;       // نسخة معتمة
        readonly List<Rectangle> windows;
        readonly Rectangle virtualScreen;
        readonly Font labelFont = new Font("Segoe UI", 10f, FontStyle.Bold);
        readonly Font hintFont = new Font("Segoe UI", 11f);
        readonly Color accent = Theme.Accent;

        Point downPoint;
        bool mouseDown, dragging;
        Rectangle hoverRect, selRect, lastDrawn;
        Rectangle hintRect;

        public Bitmap Result;

        readonly string hint;

        public CaptureOverlay(Bitmap shot, Rectangle vs, List<Rectangle> windows, bool textMode = false)
        {
            hint = textMode
                ? "نسخ النص:   اسحب على النص اللي تبيه   •   كليك: نص النافذة كاملة   •   Esc: إلغاء"
                : "كليك: تصوير النافذة   •   اسحب: تحديد منطقة   •   Esc: إلغاء";
            this.shot = shot;
            this.virtualScreen = vs;
            this.windows = windows;

            bright = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
            dim = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bright)) g.DrawImageUnscaled(shot, 0, 0);
            using (Graphics g = Graphics.FromImage(dim))
            {
                g.DrawImageUnscaled(shot, 0, 0);
                using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                    g.FillRectangle(b, 0, 0, dim.Width, dim.Height);
            }

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            Bounds = vs;
            Cursor = Cursors.Cross;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);

            Rectangle pb = Screen.PrimaryScreen.Bounds;
            pb.Offset(-vs.X, -vs.Y);
            int hw = textMode ? 720 : 520;
            hintRect = new Rectangle(pb.X + pb.Width / 2 - hw / 2, pb.Y + 20, hw, 34);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Bounds = virtualScreen;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            Native.SetForegroundWindow(Handle);
            UpdateHover(PointToClient(Cursor.Position));
            Invalidate();
        }

        Rectangle ActiveRect { get { return dragging ? selRect : hoverRect; } }

        void UpdateHover(Point p)
        {
            Rectangle found = Rectangle.Empty;
            foreach (Rectangle r in windows)
            {
                if (r.Contains(p)) { found = r; break; }
            }
            if (found.IsEmpty)
            {
                Rectangle mb = Screen.FromPoint(new Point(p.X + virtualScreen.X, p.Y + virtualScreen.Y)).Bounds;
                mb.Offset(-virtualScreen.X, -virtualScreen.Y);
                found = mb;
            }
            hoverRect = found;
        }

        void InvalidateChanged()
        {
            Rectangle now = ActiveRect;
            Rectangle area;
            if (lastDrawn.IsEmpty) area = now;
            else if (now.IsEmpty) area = lastDrawn;
            else area = Rectangle.Union(lastDrawn, now);
            area.Inflate(160, 50);
            Invalidate(area);
            lastDrawn = now;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Cancel(); return; }
            if (e.Button == MouseButtons.Left)
            {
                mouseDown = true;
                downPoint = e.Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (mouseDown && !dragging)
            {
                if (Math.Abs(e.X - downPoint.X) > 4 || Math.Abs(e.Y - downPoint.Y) > 4)
                    dragging = true;
            }
            if (dragging)
            {
                int x1 = Math.Min(downPoint.X, e.X), y1 = Math.Min(downPoint.Y, e.Y);
                int x2 = Math.Max(downPoint.X, e.X), y2 = Math.Max(downPoint.Y, e.Y);
                selRect = new Rectangle(x1, y1, x2 - x1, y2 - y1);
            }
            else if (!mouseDown)
            {
                UpdateHover(e.Location);
            }
            InvalidateChanged();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !mouseDown) return;
            mouseDown = false;
            Rectangle r = dragging ? selRect : hoverRect;
            r.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
            if (r.Width < 3 || r.Height < 3)
            {
                dragging = false;
                UpdateHover(e.Location);
                Invalidate();
                return;
            }
            Result = shot.Clone(r, PixelFormat.Format32bppArgb);
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Cancel();
        }

        void Cancel()
        {
            Result = null;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle clip = e.ClipRectangle;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(dim, clip, clip, GraphicsUnit.Pixel);

            Rectangle a = ActiveRect;
            g.CompositingMode = CompositingMode.SourceOver;
            if (a.Width > 0 && a.Height > 0)
            {
                Rectangle b = Rectangle.Intersect(a, clip);
                if (b.Width > 0 && b.Height > 0)
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.DrawImage(bright, b, b, GraphicsUnit.Pixel);
                    g.CompositingMode = CompositingMode.SourceOver;
                }
                g.PixelOffsetMode = PixelOffsetMode.Default;
                using (var pen = new Pen(accent, 2f))
                {
                    pen.Alignment = PenAlignment.Inset;
                    g.DrawRectangle(pen, a);
                }
                // زوايا العدسة على حدود التحديد
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (a.Width > 40 && a.Height > 40)
                    Theme.Viewfinder(g, new RectangleF(a.X + 1.5f, a.Y + 1.5f, a.Width - 3, a.Height - 3),
                        Math.Min(22, Math.Min(a.Width, a.Height) / 4), Theme.Accent2, 4f);

                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                string txt = a.Width + " × " + a.Height;
                SizeF sz = g.MeasureString(txt, labelFont);
                int lw = (int)sz.Width + 18, lh = (int)sz.Height + 8;
                int lx = a.X, ly = a.Y - lh - 6;
                if (ly < 0) ly = a.Y + 6;
                if (lx + lw > ClientSize.Width) lx = ClientSize.Width - lw;
                if (lx < 0) lx = 0;
                var lr = new RectangleF(lx, ly, lw, lh);
                Theme.FillRound(g, lr, lh / 2f, Theme.Alpha(Theme.Bg, 235));
                Theme.StrokeRound(g, lr, lh / 2f, Theme.Alpha(Theme.Accent, 140), 1f);
                using (var tb = new SolidBrush(Theme.Text))
                    g.DrawString(txt, labelFont, tb, lx + 9, ly + 4);
                g.SmoothingMode = SmoothingMode.None;
            }

            if (!dragging && clip.IntersectsWith(hintRect))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.FillRound(g, hintRect, hintRect.Height / 2f, Theme.Alpha(Theme.Bg, 235));
                Theme.StrokeRound(g, hintRect, hintRect.Height / 2f, Theme.Alpha(Theme.Accent, 110), 1f);
                g.SmoothingMode = SmoothingMode.None;
                using (var sf = new StringFormat(StringFormatFlags.DirectionRightToLeft))
                using (var tb = new SolidBrush(Theme.Text))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(hint, hintFont, tb, hintRect, sf);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                bright.Dispose();
                dim.Dispose();
                labelFont.Dispose();
                hintFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
